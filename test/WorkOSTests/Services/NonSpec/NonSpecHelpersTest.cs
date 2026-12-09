// @oagen-ignore-file
namespace WorkOSTests
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Net;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading.Tasks;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using WorkOS;
    using Xunit;

    public class PasswordlessServiceTest
    {
        private readonly HttpMock httpMock;
        private readonly PasswordlessService service;

        public PasswordlessServiceTest()
        {
            this.httpMock = new HttpMock();
            var client = new WorkOSClient(new WorkOSOptions
            {
                ApiKey = "sk_test",
                HttpClient = this.httpMock.HttpClient,
            });
            this.service = new PasswordlessService(client);
        }

        [Fact]
        public async Task TestCreateSession()
        {
            var fixture = "{\"object\":\"passwordless_session\",\"id\":\"passwordless_session_01\",\"email\":\"test@example.com\",\"expires_at\":\"2025-01-01T00:00:00Z\",\"link\":\"https://auth.workos.com/passwordless/token\"}";
            this.httpMock.MockResponse(HttpMethod.Post, "/passwordless/sessions", HttpStatusCode.OK, fixture);
            var result = await this.service.CreateSession(new CreatePasswordlessSessionOptions { Email = "test@example.com" });
            Assert.NotNull(result);
            Assert.Equal("passwordless_session_01", result.Id);
            Assert.Equal("test@example.com", result.Email);
            this.httpMock.AssertRequestWasMade(HttpMethod.Post, "/passwordless/sessions");
        }

        [Fact]
        public async Task TestSendSession()
        {
            this.httpMock.MockResponse(HttpMethod.Post, "/passwordless/sessions/ps_01/send", HttpStatusCode.OK, "{}");
            await this.service.SendSession("ps_01");
            this.httpMock.AssertRequestWasMade(HttpMethod.Post, "/passwordless/sessions/ps_01/send");
        }
    }

    public class ActionsServiceTest
    {
        private const string Secret = "test_secret";
        private const string ActionPayload = "{\"object\":\"authentication_action_context\",\"id\":\"action_01\"}";

        private readonly ActionsService service = new ActionsService();

        [Fact]
        public void TestSignResponse()
        {
            var result = this.service.SignResponse(ActionType.Authentication, ActionVerdict.Allow, "test_secret");
            Assert.NotNull(result);
            Assert.Equal("authentication_action_response", result.Object);
            Assert.NotNull(result.Signature);
            Assert.NotEmpty(result.Signature);
        }

        [Fact]
        public void TestSignResponseDeny()
        {
            var result = this.service.SignResponse(ActionType.UserRegistration, ActionVerdict.Deny, "test_secret", "Not allowed");
            Assert.NotNull(result);
            Assert.Equal("user_registration_action_response", result.Object);
            Assert.NotNull(result.Signature);
        }

        [Fact]
        public void TestVerifyHeaderInvalidSignature()
        {
            Assert.Throws<InvalidOperationException>(() =>
                this.service.VerifyHeader("{}", "t=1234567890,sig=invalid_signature", "test_secret"));
        }

        [Fact]
        public void TestConstructActionInvalidSignature()
        {
            Assert.Throws<InvalidOperationException>(() =>
                this.service.ConstructAction("{}", "t=1234567890,sig=invalid_signature", "test_secret"));
        }

        [Fact]
        public void TestVerifyHeaderAcceptsV1Signature()
        {
            // WorkOS sends the header in this format: "t=<ms>, v1=<hex>".
            var timestamp = Now();
            var header = $"t={timestamp}, v1={Sign(timestamp, ActionPayload)}";

            var exception = Record.Exception(() => this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Null(exception);
        }

        [Fact]
        public void TestVerifyHeaderAcceptsLegacySigKey()
        {
            var timestamp = Now();
            var header = $"t={timestamp},sig={Sign(timestamp, ActionPayload)}";

            var exception = Record.Exception(() => this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Null(exception);
        }

        [Theory]
        [InlineData("t={0}, v1={1}, sig={2}")]
        [InlineData("t={0}, sig={2}, v1={1}")]
        public void TestVerifyHeaderPrefersV1OverSig(string format)
        {
            var timestamp = Now();
            var valid = Sign(timestamp, ActionPayload);
            var invalid = Sign(timestamp, ActionPayload, "another_secret");
            var header = string.Format(CultureInfo.InvariantCulture, format, timestamp, valid, invalid);

            var exception = Record.Exception(() => this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Null(exception);
        }

        [Theory]
        [InlineData("t={0}, v1={1}, sig={2}")]
        [InlineData("t={0}, sig={2}, v1={1}")]
        public void TestVerifyHeaderDoesNotFallBackToSig(string format)
        {
            // A valid sig= value must not replace an invalid v1= value.
            var timestamp = Now();
            var valid = Sign(timestamp, ActionPayload);
            var invalid = Sign(timestamp, ActionPayload, "another_secret");
            var header = string.Format(CultureInfo.InvariantCulture, format, timestamp, invalid, valid);

            var exception = Assert.Throws<InvalidOperationException>(() =>
                this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Contains("Signature does not match", exception.Message);
        }

        [Fact]
        public void TestVerifyHeaderRejectsWrongSignature()
        {
            var timestamp = Now();
            var header = $"t={timestamp}, v1={Sign(timestamp, ActionPayload, "another_secret")}";

            var exception = Assert.Throws<InvalidOperationException>(() =>
                this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Contains("Signature does not match", exception.Message);
        }

        [Fact]
        public void TestVerifyHeaderRejectsStaleTimestamp()
        {
            var timestamp = Now() - 60000;
            var header = $"t={timestamp}, v1={Sign(timestamp, ActionPayload)}";

            var exception = Assert.Throws<InvalidOperationException>(() =>
                this.service.VerifyHeader(ActionPayload, header, Secret));

            Assert.Contains("tolerance", exception.Message);
        }

        [Fact]
        public void TestVerifyHeaderRejectsHeaderWithoutSignature()
        {
            Assert.Throws<ArgumentException>(() =>
                this.service.VerifyHeader(ActionPayload, $"t={Now()}", Secret));
        }

        [Fact]
        public void TestConstructActionReturnsPayload()
        {
            var timestamp = Now();
            var header = $"t={timestamp}, v1={Sign(timestamp, ActionPayload)}";

            var action = this.service.ConstructAction(ActionPayload, header, Secret);

            Assert.Equal("authentication_action_context", action["object"]);
            Assert.Equal("action_01", action["id"]);
        }

        [Fact]
        public void TestSignResponseTimestampIsNumber()
        {
            var before = Now();

            var result = this.service.SignResponse(ActionType.Authentication, ActionVerdict.Allow, Secret);
            var payload = WirePayload(result);

            // WorkOS rejects a response that has a string timestamp.
            Assert.Equal(JTokenType.Integer, payload["timestamp"].Type);
            var timestamp = payload.Value<long>("timestamp");
            Assert.InRange(timestamp, before, Now());
            Assert.Equal(
                $"{{\"timestamp\":{timestamp},\"verdict\":\"Allow\"}}",
                payload.ToString(Formatting.None));
        }

        [Fact]
        public void TestSignResponseSignatureMatchesWirePayload()
        {
            var result = this.service.SignResponse(ActionType.UserRegistration, ActionVerdict.Deny, Secret, "Not allowed");
            var payload = WirePayload(result);

            // WorkOS signs "<timestamp>.<compact payload JSON>" and compares
            // the result with the signature in the response.
            var expected = Sign(payload.Value<long>("timestamp"), payload.ToString(Formatting.None));

            Assert.Equal("Not allowed", payload.Value<string>("error_message"));
            Assert.Equal(expected, result.Signature);
        }

        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private static string Sign(long timestamp, string payload, string secret = Secret)
        {
            var message = $"{timestamp.ToString(CultureInfo.InvariantCulture)}.{payload}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(message))).ToLowerInvariant();
        }

        // Returns the payload as WorkOS reads it from the response body.
        private static JObject WirePayload(SignedActionResponse response)
        {
            return (JObject)JObject.Parse(JsonConvert.SerializeObject(response))["payload"];
        }
    }

    public class SessionSealTest
    {
        [Fact]
        public void TestSealUnsealRoundTrip()
        {
            var data = new Dictionary<string, object>
            {
                { "access_token", "test_access_token" },
                { "refresh_token", "test_refresh_token" },
            };
            var password = "a-strong-cookie-password-32chars!";
            var sealed_data = SessionService.SealData(data, password);
            Assert.NotNull(sealed_data);
            Assert.Contains("~", sealed_data);

            var unsealed = SessionService.UnsealData(sealed_data, password);
            Assert.Equal("test_access_token", unsealed["access_token"].ToString());
            Assert.Equal("test_refresh_token", unsealed["refresh_token"].ToString());
        }

        [Fact]
        public void TestSealSessionFromAuthResponse()
        {
            var password = "a-strong-cookie-password-32chars!";
            var sealed_data = SessionService.SealSessionFromAuthResponse("at_123", "rt_456", password);
            Assert.NotNull(sealed_data);

            var unsealed = SessionService.UnsealData(sealed_data, password);
            Assert.Equal("at_123", unsealed["access_token"].ToString());
            Assert.Equal("rt_456", unsealed["refresh_token"].ToString());
        }

        [Fact]
        public void TestUnsealWithWrongPasswordFails()
        {
            var data = new Dictionary<string, object> { { "key", "value" } };
            var sealed_data = SessionService.SealData(data, "correct-password-32characters!!");
            Assert.ThrowsAny<Exception>(() => SessionService.UnsealData(sealed_data, "wrong-password-32characters!!!!"));
        }
    }

    public class PkceUtilitiesTest
    {
        [Fact]
        public void TestGenerateCodeVerifier()
        {
            var verifier = PkceUtilities.GenerateCodeVerifier();
            Assert.Equal(43, verifier.Length);
            Assert.DoesNotContain("+", verifier);
            Assert.DoesNotContain("/", verifier);
            Assert.DoesNotContain("=", verifier);
        }

        [Fact]
        public void TestGenerateCodeVerifierCustomLength()
        {
            var verifier = PkceUtilities.GenerateCodeVerifier(128);
            Assert.Equal(128, verifier.Length);
        }

        [Fact]
        public void TestGenerateCodeVerifierInvalidLength()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PkceUtilities.GenerateCodeVerifier(10));
            Assert.Throws<ArgumentOutOfRangeException>(() => PkceUtilities.GenerateCodeVerifier(200));
        }

        [Fact]
        public void TestGenerateCodeChallenge()
        {
            var challenge = PkceUtilities.GenerateCodeChallenge("test_verifier");
            Assert.NotNull(challenge);
            Assert.NotEmpty(challenge);
            Assert.DoesNotContain("+", challenge);
            Assert.DoesNotContain("/", challenge);
            Assert.DoesNotContain("=", challenge);
        }

        [Fact]
        public void TestGeneratePair()
        {
            var pair = PkceUtilities.Generate();
            Assert.NotNull(pair);
            Assert.Equal(43, pair.CodeVerifier.Length);
            Assert.NotEmpty(pair.CodeChallenge);
            Assert.Equal("S256", pair.CodeChallengeMethod);
        }

        [Fact]
        public void TestCodeChallengeIsDeterministic()
        {
            var c1 = PkceUtilities.GenerateCodeChallenge("fixed_verifier");
            var c2 = PkceUtilities.GenerateCodeChallenge("fixed_verifier");
            Assert.Equal(c1, c2);
        }
    }

    public class AuthorizationUrlBuilderTest
    {
        [Fact]
        public void TestBuildAuthKitAuthorizationUrl()
        {
            var url = AuthorizationUrlBuilder.BuildAuthKitAuthorizationUrl(
                "https://api.workos.com",
                "client_01",
                new AuthKitAuthorizationUrlOptions
                {
                    RedirectUri = "https://example.com/callback",
                    Provider = "authkit",
                });
            Assert.Contains("client_id=client_01", url);
            Assert.Contains("redirect_uri=", url);
            Assert.Contains("response_type=code", url);
            Assert.Contains("provider=authkit", url);
            Assert.StartsWith("https://api.workos.com/user_management/authorize?", url);
        }

        [Fact]
        public void TestBuildSSOAuthorizationUrl()
        {
            var url = AuthorizationUrlBuilder.BuildSSOAuthorizationUrl(
                "https://api.workos.com",
                "client_01",
                new SSOAuthorizationUrlOptions
                {
                    RedirectUri = "https://example.com/callback",
                    Connection = "conn_01",
                });
            Assert.Contains("client_id=client_01", url);
            Assert.Contains("connection=conn_01", url);
            Assert.StartsWith("https://api.workos.com/sso/authorize?", url);
        }

        [Fact]
        public void TestBuildSSOAuthorizationUrlRequiresIdentifier()
        {
            Assert.Throws<ArgumentException>(() =>
                AuthorizationUrlBuilder.BuildSSOAuthorizationUrl(
                    "https://api.workos.com",
                    "client_01",
                    new SSOAuthorizationUrlOptions
                    {
                        RedirectUri = "https://example.com/callback",
                    }));
        }

        [Fact]
        public void TestBuildLogoutUrl()
        {
            var url = AuthorizationUrlBuilder.BuildLogoutUrl("https://api.workos.com", "session_01", "https://example.com");
            Assert.Contains("session_id=session_01", url);
            Assert.Contains("return_to=", url);
            Assert.StartsWith("https://api.workos.com/user_management/sessions/logout?", url);
        }

        [Fact]
        public void TestBuildAuthKitAuthorizationUrlWithPkce()
        {
            var result = AuthorizationUrlBuilder.BuildAuthKitAuthorizationUrlWithPkce(
                "https://api.workos.com",
                "client_01",
                new AuthKitAuthorizationUrlOptions
                {
                    RedirectUri = "https://example.com/callback",
                });
            Assert.NotNull(result.Url);
            Assert.NotEmpty(result.State);
            Assert.NotEmpty(result.CodeVerifier);
            Assert.Contains("code_challenge=", result.Url);
            Assert.Contains("code_challenge_method=S256", result.Url);
        }
    }

    public class PublicWorkOSClientTest
    {
        [Fact]
        public void TestConstructionRequiresClientId()
        {
            Assert.Throws<ArgumentException>(() => new PublicWorkOSClient(new PublicWorkOSOptions()));
        }

        [Fact]
        public void TestGetAuthorizationUrl()
        {
            var client = new PublicWorkOSClient(new PublicWorkOSOptions { ClientId = "client_01" });
            var url = client.GetAuthorizationUrl(new AuthKitAuthorizationUrlOptions
            {
                RedirectUri = "https://example.com/callback",
            });
            Assert.Contains("client_id=client_01", url);
        }

        [Fact]
        public void TestGetJwksUrl()
        {
            var client = new PublicWorkOSClient(new PublicWorkOSOptions { ClientId = "client_01" });
            var url = client.GetJwksUrl();
            Assert.Equal("https://api.workos.com/sso/jwks/client_01", url);
        }

        [Fact]
        public void TestGetSSOAuthorizationUrl()
        {
            var client = new PublicWorkOSClient(new PublicWorkOSOptions { ClientId = "client_01" });
            var url = client.GetSSOAuthorizationUrl(new SSOAuthorizationUrlOptions
            {
                RedirectUri = "https://example.com/callback",
                Connection = "conn_01",
            });
            Assert.Contains("connection=conn_01", url);
        }
    }
}
