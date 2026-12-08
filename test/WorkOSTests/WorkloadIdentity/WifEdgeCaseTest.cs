// @oagen-ignore-file
#nullable enable
namespace WorkOSTests
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Extensions.Time.Testing;
    using WorkOS;
    using Xunit;

    /// <summary>
    /// Behavior from the shared design that the numbered conformance cases do not pin down:
    /// the rest of the exchange's error table, per-request overrides, configuration errors
    /// and the exchange deadline.
    /// </summary>
    [Collection(WorkloadIdentityCollection.Name)]
    public class WifEdgeCaseTest : IDisposable
    {
        private const int Attempts = WorkOSOptions.DefaultMaxRetries + 1;

        private readonly EnvironmentScope environment = new EnvironmentScope();

        public WifEdgeCaseTest()
        {
            foreach (var name in Wif.EnvironmentVariables)
            {
                this.environment.Set(name, null);
            }
        }

        public void Dispose()
        {
            this.environment.Dispose();
        }

        [Fact]
        public async Task PerRequestAccessTokenWinsOverCredentialsAndIsNeverRecovered()
        {
            var token = new TokenEndpoint();
            var api = Wif.Api(_ => Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);
            using var client = Wif.Client(credentials, api);

            var request = Wif.Get();
            request.AccessToken = "user-access-token";
            await Assert.ThrowsAsync<AuthenticationException>(() => client.MakeRawAPIRequest(request));

            var sent = Assert.Single(api.Requests);
            Assert.Equal("Bearer user-access-token", sent.Headers["Authorization"]);
            Assert.False(sent.Headers.ContainsKey(Wif.EnvironmentHeader));
            Assert.Equal(0, token.ExchangeCount);
        }

        [Fact]
        public async Task PerRequestApiKeyWinsOverCredentialsAndIsNeverRecovered()
        {
            var token = new TokenEndpoint();
            var api = Wif.Api(_ => Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);
            using var client = Wif.Client(credentials, api);

            var request = Wif.Get();
            request.RequestOptions = new RequestOptions { ApiKey = "sk_test_override" };
            await Assert.ThrowsAsync<AuthenticationException>(() => client.MakeRawAPIRequest(request));

            var sent = Assert.Single(api.Requests);
            Assert.Equal("Bearer sk_test_override", sent.Headers["Authorization"]);
            Assert.False(sent.Headers.ContainsKey(Wif.EnvironmentHeader));
            Assert.Equal(0, token.ExchangeCount);
        }

        [Fact]
        public async Task CustomCredentialsAreResolvedPerAttemptAndInvalidatedByGeneration()
        {
            var custom = new SequenceCredentials();
            var api = Wif.Api(number => number == 1
                ? Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}")
                : Wif.Json(HttpStatusCode.OK, "{}"));
            using var client = Wif.Client(custom, api);

            await client.MakeRawAPIRequest(Wif.Get());

            Assert.Equal(2, api.Count);
            Assert.Equal("Bearer custom-1", api.Requests[0].Headers["Authorization"]);
            Assert.Equal("Bearer custom-2", api.Requests[1].Headers["Authorization"]);
            Assert.Equal("tenant-a", api.Requests[1].Headers["x-custom-tenant"]);
            Assert.Equal(new long[] { 1 }, custom.Invalidated);
        }

        [Fact]
        public async Task AMalformedAuthorizationFromCustomCredentialsIsNotQuotedInTheError()
        {
            // No scheme, and characters a scheme cannot have: the runtime would quote it.
            const string Secret = "abc/def==";
            var api = Wif.Api();
            using var client = Wif.Client(new FixedHeaderCredentials(Secret), api);

            var error = await Assert.ThrowsAsync<FormatException>(() => client.MakeRawAPIRequest(Wif.Get()));

            Assert.DoesNotContain(Secret, error.ToString());
            Assert.Equal(0, api.Count);
        }

        [Fact]
        public async Task The401RecoverySpendsNoTransportRetry()
        {
            // With no retries allowed at all, the one recovery still happens.
            var token = new TokenEndpoint();
            var api = Wif.Api(number => number == 1
                ? Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}")
                : Wif.Json(HttpStatusCode.OK, "{}"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);
            using var client = Wif.Client(credentials, api, maxRetries: 0);

            var response = await client.MakeRawAPIRequest(Wif.Get());

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(2, api.Count);
            Assert.Equal(2, token.ExchangeCount);
        }

        [Fact]
        public async Task The401RecoveryLeavesTheTransportRetryLimitIntact()
        {
            // One retry allowed: 401 (recovered), 503 (the one retry), 401 (returned).
            var token = new TokenEndpoint();
            var api = Wif.Api(number => number switch
            {
                1 => Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}"),
                2 => Wif.Status(HttpStatusCode.ServiceUnavailable, retryAfter: "0"),
                _ => Wif.Json(HttpStatusCode.Unauthorized, "{\"message\":\"Unauthorized\"}"),
            });
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);
            using var client = Wif.Client(credentials, api, maxRetries: 1);

            await Assert.ThrowsAsync<AuthenticationException>(() => client.MakeRawAPIRequest(Wif.Get()));

            Assert.Equal(3, api.Count);
            Assert.Equal(2, token.ExchangeCount);
        }

        [Fact]
        public async Task ATransportRetryResolvesAgainSoItNeverSendsAnExpiredToken()
        {
            var token = new TokenEndpoint();
            var clock = new FakeTimeProvider();
            var api = Wif.Api(number =>
            {
                if (number == 1)
                {
                    // The token expires while the first attempt is in flight.
                    clock.Advance(TimeSpan.FromSeconds(301));
                    return Wif.Status(HttpStatusCode.ServiceUnavailable, retryAfter: "0");
                }

                return Wif.Json(HttpStatusCode.OK, "{}");
            });
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token, clock);
            using var client = Wif.Client(credentials, api);

            await client.MakeRawAPIRequest(Wif.Get());

            Assert.Equal(2, api.Count);
            Assert.Equal(2, token.ExchangeCount);
            Assert.Equal("Bearer access-1", api.Requests[0].Headers["Authorization"]);
            Assert.Equal("Bearer access-2", api.Requests[1].Headers["Authorization"]);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AProviderThatNeverReturnsCannotOutliveTheDeadline(bool blocksItsThread)
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var unblock = new ManualResetEventSlim(false);
            var calls = 0;
            var options = new WorkloadIdentityCredentialsOptions
            {
                ClientId = Wif.ClientId,
                TokenUrl = Wif.TokenUrl,
                EnvironmentId = Wif.EnvironmentId,

                // The first call ignores its cancellation token and never produces a value.
                IdentityTokenCallback = (_, _) =>
                {
                    if (Interlocked.Increment(ref calls) > 1)
                    {
                        return Task.FromResult("assertion-1");
                    }

                    reached.SetResult(true);
                    if (blocksItsThread)
                    {
                        unblock.Wait();
                    }

                    return new TaskCompletionSource<string>().Task;
                },
            };
            var token = new TokenEndpoint();
            var clock = new FakeTimeProvider();
            using var credentials = Wif.Credentials(options, token, clock);

            try
            {
                var first = credentials.ResolveAsync(CancellationToken.None);
                var second = credentials.ResolveAsync(CancellationToken.None);
                await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));

                clock.Advance(TimeSpan.FromSeconds(31));

                var firstError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => first.WaitAsync(TimeSpan.FromSeconds(10)));
                var secondError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
                Assert.Equal("provider_failed", firstError.Code);
                Assert.Same(firstError, secondError);
                Assert.Equal(0, token.ExchangeCount);

                // Nothing is left in flight: the next call starts a new exchange.
                var snapshot = await credentials.ResolveAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
                Assert.Equal("Bearer access-1", snapshot.Headers["Authorization"]);
                Assert.Equal(1, token.ExchangeCount);
            }
            finally
            {
                // Let the deliberately blocked thread go.
                unblock.Set();
            }
        }

        [Fact]
        public async Task ServerErrorsUntilTheRetriesRunOutFailWithExchangeFailed()
        {
            var token = new TokenEndpoint((_, _, _) => Wif.Status(HttpStatusCode.ServiceUnavailable));
            var provider = new CountingProvider("assertion-1");
            using var credentials = Wif.Credentials(Wif.Options(provider), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("exchange_failed", error.Code);
            Assert.Contains("503", error.Description);
            Assert.Equal(Attempts, token.ExchangeCount);
            Assert.Equal(Attempts, provider.Count);
        }

        [Fact]
        public async Task ARetriedResponseWithAnOAuthErrorGivesItsCodeAfterTheLastAttempt()
        {
            var token = new TokenEndpoint((_, _, _) => Wif.OAuthError("temporarily_unavailable", "Try later.", HttpStatusCode.ServiceUnavailable));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            // The status is checked before the body: the 503 was retried despite its OAuth error.
            Assert.Equal(Attempts, token.ExchangeCount);
            Assert.Equal("temporarily_unavailable", error.Code);
            Assert.Equal("Try later.", error.Description);

            // The server's 503 has a hint of its own, not the general one.
            Assert.Equal(
                "The token endpoint could not reach a service it depends on. The request itself was not at fault, and each retry sent a new identity token. Try again later.",
                error.Hint);
        }

        [Fact]
        public async Task AnOAuthCodeWithNoHintOfItsOwnGetsTheGeneralHint()
        {
            var token = new TokenEndpoint((_, _, _) => Wif.OAuthError("unsupported_grant_type", "Not this grant."));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("unsupported_grant_type", error.Code);
            Assert.Equal("The token endpoint rejected the exchange.", error.Hint);
        }

        [Fact]
        public async Task ConnectionFailuresUntilTheRetriesRunOutFailWithExchangeFailed()
        {
            var token = new TokenEndpoint((_, _, _) => throw new HttpRequestException("Connection refused"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("exchange_failed", error.Code);
            Assert.IsType<HttpRequestException>(error.InnerException);
            Assert.Equal(Attempts, token.ExchangeCount);
        }

        [Fact]
        public async Task ProviderFailuresUntilTheRetriesRunOutFailWithProviderFailed()
        {
            var token = new TokenEndpoint();
            var cause = new InvalidOperationException("The token source is unavailable.");
            var provider = new CountingProvider(_ => throw cause);
            using var credentials = Wif.Credentials(Wif.Options(provider), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("provider_failed", error.Code);
            Assert.Same(cause, error.InnerException);
            Assert.Equal(Attempts, provider.Count);
            Assert.Equal(0, token.ExchangeCount);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task AnEmptyAssertionIsAProviderFailure(string assertion)
        {
            var token = new TokenEndpoint();
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider(assertion)), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("provider_failed", error.Code);
            Assert.Equal(0, token.ExchangeCount);
        }

        [Fact]
        public async Task AMissingTokenFileAndAnUnsetVariableAreProviderFailures()
        {
            var missingFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"workos-wif-missing-{Guid.NewGuid():N}.jwt");
            using var fileCredentials = Wif.Credentials(Wif.Options(IdentityTokenProvider.TokenFile(missingFile)), new TokenEndpoint());
            var fileError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => fileCredentials.ResolveAsync(CancellationToken.None));
            Assert.Equal("provider_failed", fileError.Code);

            using var envCredentials = Wif.Credentials(Wif.Options(IdentityTokenProvider.TokenEnv("WORKOS_WIF_TEST_UNSET_VARIABLE")), new TokenEndpoint());
            var envError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => envCredentials.ResolveAsync(CancellationToken.None));
            Assert.Equal("provider_failed", envError.Code);
            Assert.Contains("WORKOS_WIF_TEST_UNSET_VARIABLE", envError.InnerException!.Message);
        }

        [Fact]
        public async Task TokenEnvTrimsTheVariableAndAVariableOfOnlyWhitespaceIsAFailure()
        {
            // A variable set from a file or a command often ends in a newline.
            this.environment.Set("WORKOS_WIF_TEST_JWT", "  assertion-env\n");
            var provider = IdentityTokenProvider.TokenEnv("WORKOS_WIF_TEST_JWT");

            var context = new IdentityTokenContext(Wif.Audience);

            Assert.Equal("assertion-env", await provider.GetTokenAsync(context, CancellationToken.None));

            this.environment.Set("WORKOS_WIF_TEST_JWT", " \n");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => provider.GetTokenAsync(context, CancellationToken.None));
            Assert.Contains("WORKOS_WIF_TEST_JWT", error.Message);
        }

        [Fact]
        public async Task TheAssertionIsTrimmedBeforeItIsSentAndTheTrimmedTokenIsWhatAnErrorRedacts()
        {
            // The token endpoint repeats the token it was sent.
            var token = new TokenEndpoint((_, _, request) => Wif.OAuthError("invalid_grant", $"not {request.Form["assertion"]}"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("  SECRET-ASSERTION\n")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("SECRET-ASSERTION", Assert.Single(token.Requests).Form["assertion"]);
            Assert.Equal("not [redacted]", error.Description);
            Assert.DoesNotContain("SECRET-ASSERTION", error.ToString());
        }

        [Theory]
        [InlineData(200, "not json")]
        [InlineData(200, "[1, 2]")]
        [InlineData(200, "{\"token_type\":\"Bearer\",\"expires_in\":300}")]
        [InlineData(200, "{\"access_token\":\"\",\"expires_in\":300}")]
        [InlineData(201, "{\"access_token\":\"access-1\"}")]
        [InlineData(404, "Not Found")]
        public async Task AnUnreadableResponseIsInvalidResponseAndIsNotRetried(int status, string body)
        {
            var token = new TokenEndpoint((_, _, _) => new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) });
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal("invalid_response", error.Code);
            Assert.Equal(1, token.ExchangeCount);
        }

        [Theory]
        [InlineData("\"soon\"")]
        [InlineData("0")]
        [InlineData("-30")]
        [InlineData("null")]
        public async Task AnUnusableExpiresInIsTreatedAs300Seconds(string expiresIn)
        {
            var issued = 0;
            var token = new TokenEndpoint((_, _, _) => Wif.Json(
                HttpStatusCode.OK,
                $"{{\"access_token\":\"access-{++issued}\",\"expires_in\":{expiresIn}}}"));
            var clock = new FakeTimeProvider();
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token, clock);

            await credentials.ResolveAsync(CancellationToken.None);
            clock.Advance(TimeSpan.FromSeconds(239));
            await credentials.ResolveAsync(CancellationToken.None);
            Assert.Equal(1, token.ExchangeCount);

            clock.Advance(TimeSpan.FromSeconds(2));
            await credentials.ResolveAsync(CancellationToken.None);
            Assert.Equal(2, token.ExchangeCount);
        }

        [Fact]
        public async Task TheDescriptionIsCutTo500Characters()
        {
            var token = new TokenEndpoint((_, _, _) => Wif.OAuthError("invalid_grant", new string('x', 800)));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal(new string('x', 500), error.Description);
            Assert.EndsWith(" " + new string('x', 500), error.Message);
        }

        [Fact]
        public async Task TheAssertionIsTakenOutBeforeTheDescriptionIsCut()
        {
            // The assertion starts 10 characters before the limit. Cutting first would leave
            // its first 10 characters behind, where no replacement could find them.
            const string Assertion = "SECRET-ASSERTION-VALUE";
            var token = new TokenEndpoint((_, _, _) => Wif.OAuthError("invalid_grant", new string('x', 490) + Assertion + " was refused"));
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider(Assertion)), token);

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => credentials.ResolveAsync(CancellationToken.None));

            Assert.Equal(new string('x', 490) + "[redacted]", error.Description);
            Assert.DoesNotContain("SECRET", error.Message);
            Assert.DoesNotContain("SECRET", error.ToString());
        }

        [Theory]
        [InlineData("ClientId", null, "ClientId is required")]
        [InlineData("ClientId", "", "ClientId is required")]
        [InlineData("ClientId", "  ", "ClientId is required")]
        public void AMissingRequiredSettingNamesTheField(string field, string? value, string description)
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            typeof(WorkloadIdentityCredentialsOptions).GetProperty(field)!.SetValue(options, value);

            var error = Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(options));

            Assert.Equal("invalid_configuration", error.Code);
            Assert.Equal(description, error.Description);
            Assert.Equal("Workload identity credentials are missing a required setting.", error.Hint);
        }

        [Theory]
        [InlineData("http://example.com/oauth2/token")]
        [InlineData("http://localhost:8080/oauth2/token")]
        [InlineData("http://127.0.0.1/oauth2/token")]
        [InlineData("http://[::1]/oauth2/token")]
        [InlineData("HTTP://example.com/oauth2/token")]
        [InlineData("https:///oauth2/token")]
        [InlineData("https://")]
        [InlineData("https:oauth2/token")]
        [InlineData("auth.workos.test/oauth2/token")]
        [InlineData("//auth.workos.test/oauth2/token")]
        [InlineData("/oauth2/token")]
        [InlineData("ftp://auth.workos.test/oauth2/token")]
        [InlineData("file:///oauth2/token")]
        public void ATokenUrlThatIsNotAbsoluteHttpsIsAConfigurationError(string tokenUrl)
        {
            var provider = new CountingProvider("assertion-1");
            var options = Wif.Options(provider);
            options.TokenUrl = tokenUrl;

            var error = Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(options));

            Assert.Equal("invalid_configuration", error.Code);
            Assert.Equal("TokenUrl must be an absolute https URL", error.Description);
            Assert.Equal(0, provider.Count);
        }

        [Theory]
        [InlineData("https://wif-user@auth.workos.test/oauth2/token")]
        [InlineData("https://wif-user:s3cret-pw@auth.workos.test/oauth2/token")]
        [InlineData("https://:s3cret-pw@auth.workos.test/oauth2/token")]
        public void ATokenUrlThatCarriesAUserNameOrAPasswordIsAConfigurationError(string tokenUrl)
        {
            var provider = new CountingProvider("assertion-1");
            var options = Wif.Options(provider);
            options.TokenUrl = tokenUrl;

            var error = Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(options));

            Assert.Equal("invalid_configuration", error.Code);
            Assert.Equal("TokenUrl must not contain a user name or password", error.Description);

            // The error does not repeat what the URL carried.
            Assert.DoesNotContain("wif-user", error.ToString());
            Assert.DoesNotContain("s3cret-pw", error.ToString());
            Assert.Equal(0, provider.Count);
        }

        [Theory]
        [InlineData(" ")]
        [InlineData("  ")]
        [InlineData("\t")]
        [InlineData(" \n")]
        public void ATokenUrlOfOnlyWhitespaceIsAConfigurationErrorAndNotTheDefault(string tokenUrl)
        {
            // Only null and an empty string count as not set. A value of only whitespace is
            // a value that the caller set, such as a template that gave no URL.
            var provider = new CountingProvider("assertion-1");
            var options = Wif.Options(provider);
            options.TokenUrl = tokenUrl;

            var error = Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(options));

            Assert.Equal("invalid_configuration", error.Code);
            Assert.Equal("TokenUrl must be an absolute https URL", error.Description);
            Assert.Equal(0, provider.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task ATokenUrlThatIsNotSetIsTheDefaultTokenUrl(string? tokenUrl)
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            options.TokenUrl = tokenUrl;

            // The public constructor accepts it.
            using (new WorkloadIdentityCredentials(options))
            {
            }

            var token = new TokenEndpoint();
            var api = Wif.Api();
            using var credentials = Wif.Credentials(options, token);
            using var client = Wif.Client(credentials, api);

            await client.MakeRawAPIRequest(Wif.Get());

            Assert.Equal(Wif.DefaultTokenUrl, Assert.Single(token.Requests).Uri.ToString());
            Assert.Equal("Bearer access-1", Assert.Single(api.Requests).Headers["Authorization"]);
        }

        [Fact]
        public async Task EveryProviderCallGetsTheAudienceDerivedFromTheClientId()
        {
            // The first exchange attempt fails with a 503, so the provider is called twice.
            var token = new TokenEndpoint((endpoint, number, _) => number == 1 ? Wif.Json(HttpStatusCode.ServiceUnavailable, "{}") : endpoint.Success());
            var provider = new CountingProvider(number => $"assertion-{number}");
            using var credentials = Wif.Credentials(Wif.Options(provider), token);

            await credentials.ResolveAsync(CancellationToken.None);

            Assert.Equal(new[] { Wif.Audience, Wif.Audience }, provider.Audiences);

            // The audience names the client that the exchange names, and it is not the resource.
            var exchange = token.Requests[1];
            Assert.Equal("urn:workos:client:" + exchange.Form["client_id"], provider.Audiences[1]);
            Assert.Equal("https://api.workos.com", exchange.Form["resource"]);
            Assert.DoesNotContain("audience", exchange.Form.AllKeys);
        }

        [Fact]
        public async Task TheAudienceFollowsTheClientIdOfEachInstance()
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            options.ClientId = "client_01HXYZ";
            var provider = (CountingProvider)options.IdentityTokenProvider!;
            using var credentials = Wif.Credentials(options, new TokenEndpoint());

            await credentials.ResolveAsync(CancellationToken.None);

            Assert.Equal("urn:workos:client:client_01HXYZ", Assert.Single(provider.Audiences));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void AnIdentityTokenContextNeedsAnAudience(string? audience)
        {
            Assert.Throws<ArgumentException>(() => new IdentityTokenContext(audience!));
        }

        [Theory]
        [InlineData("HTTPS://auth.workos.test/oauth2/token")]
        [InlineData("Https://auth.workos.test/oauth2/token")]
        public async Task AnHttpsTokenUrlIsAcceptedWhateverTheCaseOfItsScheme(string tokenUrl)
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            options.TokenUrl = tokenUrl;

            // The public constructor accepts it.
            using (new WorkloadIdentityCredentials(options))
            {
            }

            var token = new TokenEndpoint();
            using var credentials = Wif.Credentials(options, token);
            using var client = Wif.Client(credentials, Wif.Api());

            await client.MakeRawAPIRequest(Wif.Get());

            Assert.Equal(Wif.TokenUrl, Assert.Single(token.Requests).Uri.ToString());
        }

        [Fact]
        public void TheTestOnlyHttpTokenUrlFlagIsNotPublicAndAllowsNothingButHttp()
        {
            // The flag is out of reach of the public API: the one public constructor takes
            // the options alone.
            var constructor = Assert.Single(typeof(WorkloadIdentityCredentials).GetConstructors());
            Assert.Equal(typeof(WorkloadIdentityCredentialsOptions), Assert.Single(constructor.GetParameters()).ParameterType);

            var http = Wif.Options(new CountingProvider("assertion-1"));
            http.TokenUrl = "http://127.0.0.1:8080/oauth2/token";
            using (new WorkloadIdentityCredentials(http, handler: null, clock: null, sleeper: null, allowHttpTokenUrl: true))
            {
            }

            foreach (var tokenUrl in new[] { "ftp://127.0.0.1/oauth2/token", "http:///oauth2/token", "/oauth2/token" })
            {
                var options = Wif.Options(new CountingProvider("assertion-1"));
                options.TokenUrl = tokenUrl;

                var error = Assert.Throws<WorkloadIdentityException>(
                    () => new WorkloadIdentityCredentials(options, handler: null, clock: null, sleeper: null, allowHttpTokenUrl: true));

                Assert.Equal("invalid_configuration", error.Code);
                Assert.Equal("TokenUrl must be an absolute https URL", error.Description);
            }
        }

        [Fact]
        public async Task AnEmptyScopeCountsAsNotSet()
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            options.Scope = string.Empty;
            var token = new TokenEndpoint();
            using var credentials = Wif.Credentials(options, token);
            using var client = Wif.Client(credentials, Wif.Api());

            await client.MakeRawAPIRequest(Wif.Get());

            Assert.DoesNotContain("scope", Assert.Single(token.Requests).Form.AllKeys);
        }

        [Fact]
        public async Task AnEmptyEnvironmentIdCountsAsNotSet()
        {
            var options = Wif.Options(new CountingProvider("assertion-1"));
            options.EnvironmentId = string.Empty;
            var api = Wif.Api();
            using var credentials = Wif.Credentials(options, new TokenEndpoint());
            using var client = Wif.Client(credentials, api);

            await client.MakeRawAPIRequest(Wif.Get());

            var sent = Assert.Single(api.Requests);
            Assert.Equal("Bearer access-1", sent.Headers["Authorization"]);
            Assert.False(sent.Headers.ContainsKey(Wif.EnvironmentHeader));
        }

        [Fact]
        public void AMissingAmbiguousOrMalformedSettingIsAConfigurationError()
        {
            var noProvider = Wif.Options(new CountingProvider("assertion-1"));
            noProvider.IdentityTokenProvider = null;
            Assert.Equal("invalid_configuration", Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(noProvider)).Code);

            var twoProviders = Wif.Options(new CountingProvider("assertion-1"));
            twoProviders.IdentityTokenCallback = (_, _) => Task.FromResult("assertion-cb");
            Assert.Equal("invalid_configuration", Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(twoProviders)).Code);

            var relativeUrl = Wif.Options(new CountingProvider("assertion-1"));
            relativeUrl.TokenUrl = "/oauth2/token";
            Assert.Equal("invalid_configuration", Assert.Throws<WorkloadIdentityException>(() => new WorkloadIdentityCredentials(relativeUrl)).Code);

            Assert.Throws<ArgumentNullException>(() => new WorkloadIdentityCredentials(null!));
        }

        [Fact]
        public async Task AnExchangeThatOutlivesItsDeadlineFailsEveryWaiterAndTheNextCallStartsAfresh()
        {
            using var reached = new SemaphoreSlim(0);
            var token = TokenEndpoint.Async(async (endpoint, number, _, exchangeToken) =>
            {
                if (number <= 3)
                {
                    // Never answers; the attempt's own limit or the exchange's deadline ends it.
                    reached.Release();
                    await Task.Delay(Timeout.InfiniteTimeSpan, exchangeToken);
                }

                return endpoint.Success();
            });
            var clock = new FakeTimeProvider();
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token, clock);

            var first = credentials.ResolveAsync(CancellationToken.None);
            var second = credentials.ResolveAsync(CancellationToken.None);

            // Two attempts stall for their own 10 seconds each. The third starts at 22
            // seconds and still waits when the deadline passes at 30.
            Assert.True(await reached.WaitAsync(TimeSpan.FromSeconds(10)));
            clock.Advance(TimeSpan.FromSeconds(11));
            Assert.True(await reached.WaitAsync(TimeSpan.FromSeconds(10)));
            clock.Advance(TimeSpan.FromSeconds(11));
            Assert.True(await reached.WaitAsync(TimeSpan.FromSeconds(10)));
            clock.Advance(TimeSpan.FromSeconds(9));

            // Not a cancellation: the callers did not cancel anything.
            var firstError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => first.WaitAsync(TimeSpan.FromSeconds(10)));
            var secondError = await Assert.ThrowsAsync<WorkloadIdentityException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Equal("exchange_failed", firstError.Code);
            Assert.Equal("The exchange did not finish within 30 seconds.", firstError.Description);
            Assert.Same(firstError, secondError);

            // The failure is not cached, and no in-flight state is left behind.
            var snapshot = await credentials.ResolveAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("Bearer access-1", snapshot.Headers["Authorization"]);
            Assert.Equal(4, token.ExchangeCount);
        }

        [Fact]
        public async Task AnAttemptThatStallsIsGivenUpAfter10SecondsSoARetryRunsInsideTheDeadline()
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = TokenEndpoint.Async(async (endpoint, number, _, exchangeToken) =>
            {
                if (number == 1)
                {
                    // Never answers; only the attempt's own limit ends it.
                    reached.SetResult(true);
                    await Task.Delay(Timeout.InfiniteTimeSpan, exchangeToken);
                }

                return endpoint.Success();
            });
            var clock = new FakeTimeProvider();
            var provider = new CountingProvider("assertion-1");
            using var credentials = Wif.Credentials(Wif.Options(provider), token, clock);

            var resolved = credentials.ResolveAsync(CancellationToken.None);
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // One millisecond before the limit, the first attempt is still the only one.
            clock.Advance(TimeSpan.FromMilliseconds(9_999));
            Assert.Equal(1, token.ExchangeCount);
            Assert.Equal(1, provider.Count);

            clock.Advance(TimeSpan.FromMilliseconds(1));
            var snapshot = await resolved.WaitAsync(TimeSpan.FromSeconds(10));

            // The retry asked the provider again and got its answer 20 seconds before the deadline.
            Assert.Equal("Bearer access-1", snapshot.Headers["Authorization"]);
            Assert.Equal(2, token.ExchangeCount);
            Assert.Equal(2, provider.Count);
        }

        [Fact]
        public async Task AStalledAttemptIsWhatTheErrorReportsWhenTheDeadlinePassesBeforeTheRetry()
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var sleeping = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = TokenEndpoint.Async(async (endpoint, _, _, exchangeToken) =>
            {
                // Never answers; only the attempt's own limit ends it.
                reached.SetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, exchangeToken);
                return endpoint.Success();
            });
            var clock = new FakeTimeProvider();
            var provider = new CountingProvider("assertion-1");

            // The backoff before the retry lasts until the exchange is stopped.
            using var credentials = new WorkloadIdentityCredentials(
                Wif.Options(provider),
                token.Handler,
                clock,
                (_, stop) =>
                {
                    sleeping.SetResult(true);
                    return Task.Delay(Timeout.InfiniteTimeSpan, stop);
                });

            var resolved = credentials.ResolveAsync(CancellationToken.None);
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
            clock.Advance(TimeSpan.FromSeconds(10));
            await sleeping.Task.WaitAsync(TimeSpan.FromSeconds(10));
            clock.Advance(TimeSpan.FromSeconds(21));

            var error = await Assert.ThrowsAsync<WorkloadIdentityException>(() => resolved.WaitAsync(TimeSpan.FromSeconds(10)));

            Assert.Equal("exchange_failed", error.Code);
            Assert.Equal("The token endpoint did not answer within 10 seconds.", error.Description);
            Assert.Equal(1, token.ExchangeCount);
            Assert.Equal(1, provider.Count);
        }

        [Fact]
        public async Task AJumpOfTheWallClockMovesNoExpiry()
        {
            var token = new TokenEndpoint();
            var clock = new JumpingWallClock();
            using var credentials = Wif.Credentials(Wif.Options(new CountingProvider("assertion-1")), token, clock);

            await credentials.ResolveAsync(CancellationToken.None);

            // The wall clock jumps forward by a day. The token is still 0 seconds old.
            clock.WallOffset = TimeSpan.FromDays(1);
            await credentials.ResolveAsync(CancellationToken.None);
            Assert.Equal(1, token.ExchangeCount);

            // The wall clock jumps back by a day. The token is still refreshed on time,
            // when less than 60 of its 300 seconds remain.
            clock.WallOffset = TimeSpan.FromDays(-1);
            clock.Advance(TimeSpan.FromSeconds(239));
            await credentials.ResolveAsync(CancellationToken.None);
            Assert.Equal(1, token.ExchangeCount);

            clock.Advance(TimeSpan.FromSeconds(2));
            await credentials.ResolveAsync(CancellationToken.None);
            Assert.Equal(2, token.ExchangeCount);
        }

        [Fact]
        public async Task ADisposalDuringAnExchangeStopsItAndSpendsNoOtherIdentityToken()
        {
            var reached = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = TokenEndpoint.Async(async (endpoint, _, _, exchangeToken) =>
            {
                // Never answers; only the disposal ends it.
                reached.TrySetResult(true);
                await Task.Delay(Timeout.InfiniteTimeSpan, exchangeToken);
                return endpoint.Success();
            });
            var provider = new CountingProvider("assertion-1");
            var sleeper = new SleepRecorder();
            var credentials = Wif.Credentials(Wif.Options(provider), token, sleeper: sleeper);

            var first = credentials.ResolveAsync(CancellationToken.None);
            var second = credentials.ResolveAsync(CancellationToken.None);
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));

            credentials.Dispose();

            // Every waiter gets the error of a call made after Dispose.
            await Assert.ThrowsAsync<ObjectDisposedException>(() => first.WaitAsync(TimeSpan.FromSeconds(10)));
            await Assert.ThrowsAsync<ObjectDisposedException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
            await Assert.ThrowsAsync<ObjectDisposedException>(() => credentials.ResolveAsync(CancellationToken.None));

            // No retry: the provider was not asked for one more single-use token.
            Assert.Equal(1, provider.Count);
            Assert.Equal(1, token.ExchangeCount);
            Assert.Empty(sleeper.Delays);

            // A second Dispose does nothing.
            credentials.Dispose();
        }

        [Fact]
        public void TheCredentialsContractDoesNotShadowSystemNetICredentials()
        {
            // This file imports System.Net and WorkOS, as a caller that sets proxy credentials
            // does. If the SDK declared a type named ICredentials, the unqualified name below
            // would be ambiguous (CS0104) and this file, like that caller's, would not compile.
            ICredentials proxyCredentials = CredentialCache.DefaultCredentials;
            IWorkOSCredentials credentials = new FixedHeaderCredentials("Bearer fixed");

            Assert.NotNull(proxyCredentials);
            Assert.NotNull(credentials);
        }

        /// <summary>
        /// A clock whose wall time can jump. Its timestamp and its timers do not jump, as
        /// with a real clock when the system time is set.
        /// </summary>
        private sealed class JumpingWallClock : FakeTimeProvider
        {
            internal TimeSpan WallOffset { get; set; }

            public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + this.WallOffset;

            // The fake clock takes its timestamp from GetUtcNow. This one takes it from the
            // time before the jump, as a real monotonic clock does.
            public override long GetTimestamp() => base.GetUtcNow().Ticks;
        }

        /// <summary>A caller's own credentials that return one fixed Authorization value.</summary>
        private sealed class FixedHeaderCredentials : IWorkOSCredentials
        {
            private readonly string authorization;

            internal FixedHeaderCredentials(string authorization) => this.authorization = authorization;

            public Task<CredentialSnapshot> ResolveAsync(CancellationToken cancellationToken)
            {
                var headers = new Dictionary<string, string> { ["Authorization"] = this.authorization };
                return Task.FromResult(new CredentialSnapshot(headers, generation: 1, recoverable: false));
            }

            public void Invalidate(long generation)
            {
            }
        }

        /// <summary>
        /// A caller's own credentials: a new bearer value after each invalidation, plus a
        /// header of its own.
        /// </summary>
        private sealed class SequenceCredentials : IWorkOSCredentials
        {
            private readonly List<long> invalidated = new List<long>();
            private long generation = 1;

            internal IReadOnlyList<long> Invalidated => this.invalidated;

            public Task<CredentialSnapshot> ResolveAsync(CancellationToken cancellationToken)
            {
                var headers = new Dictionary<string, string>
                {
                    ["Authorization"] = $"Bearer custom-{this.generation}",
                    ["x-custom-tenant"] = "tenant-a",
                };
                return Task.FromResult(new CredentialSnapshot(headers, this.generation, recoverable: true));
            }

            public void Invalidate(long generation)
            {
                this.invalidated.Add(generation);
                if (generation == this.generation)
                {
                    this.generation++;
                }
            }
        }
    }
}
