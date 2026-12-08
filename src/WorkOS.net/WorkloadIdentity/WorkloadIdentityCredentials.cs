// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Authenticates a <see cref="WorkOSClient"/> with workload identity federation: the
    /// identity token the workload's platform issues is exchanged for a short-lived WorkOS
    /// access token, so no API key is stored.
    /// <para>
    /// The access token is cached in memory on this instance, refreshed on demand shortly
    /// before it expires, and replaced once when the API rejects it. Concurrent requests
    /// share one exchange. Pass an instance as <see cref="WorkOSOptions.Credentials"/>.
    /// </para>
    /// </summary>
    public sealed class WorkloadIdentityCredentials : IWorkOSCredentials, IDisposable
    {
        private readonly object gate = new object();
        private readonly string clientId;

        // What every provider call gets: the audience of the client, derived from the client ID.
        private readonly IdentityTokenContext tokenContext;
        private readonly Uri tokenUrl;
        private readonly string? environmentId;
        private readonly string resource;
        private readonly string? scope;
        private readonly IIdentityTokenProvider provider;
        private readonly HttpClient httpClient;
        private readonly TimeProvider clock;
        private readonly Func<TimeSpan, CancellationToken, Task> sleeper;

        // Canceled by Dispose, which stops an exchange in progress. The token is kept apart
        // from its source, so it stays readable after the source is disposed.
        private readonly CancellationTokenSource disposal = new CancellationTokenSource();
        private readonly CancellationToken disposalToken;

        // The cache, guarded by gate. Generation 0 has no token. Nothing here is static:
        // two instances never share a token, even with identical settings.
        private CredentialSnapshot? snapshot;
        private TimeSpan lifetime;
        private long generation;

        // When the cached token was stored, as a timestamp of the clock. A timestamp is
        // monotonic, so a jump of the wall clock moves no expiry.
        private long acquiredAt;

        // Set when the API rejected the cached token: it is not fresh, whatever its age.
        private bool rejected;

        // The one exchange in progress, or null. Guarded by gate.
        private Task<CredentialSnapshot>? inflight;
        private bool disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkloadIdentityCredentials"/> class.
        /// </summary>
        /// <param name="options">The settings. They come only from this object; no environment variable is read for them.</param>
        /// <exception cref="WorkloadIdentityException">
        /// A required setting is missing, or <see cref="WorkloadIdentityCredentialsOptions.TokenUrl"/>
        /// is not an absolute <c>https</c> URL or carries a user name or a password, with code
        /// <c>invalid_configuration</c>.
        /// </exception>
        public WorkloadIdentityCredentials(WorkloadIdentityCredentialsOptions options)
            : this(options, handler: null, clock: null, sleeper: null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkloadIdentityCredentials"/> class
        /// with the test seams filled in.
        /// </summary>
        /// <param name="options">The settings. They come only from this object; no environment variable is read for them.</param>
        /// <param name="handler">Answers the exchange request in place of the network.</param>
        /// <param name="clock">The clock the cache and the exchange deadline run on.</param>
        /// <param name="sleeper">Waits between exchange attempts.</param>
        /// <param name="allowHttpTokenUrl">
        /// Also accepts a plain <c>http</c> token URL. For tests only, which exchange against
        /// a loopback server that has no certificate: this is not a public option and is not
        /// read from the environment.
        /// </param>
        internal WorkloadIdentityCredentials(
            WorkloadIdentityCredentialsOptions options,
            HttpMessageHandler? handler,
            TimeProvider? clock,
            Func<TimeSpan, CancellationToken, Task>? sleeper,
            bool allowHttpTokenUrl = false)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            this.clientId = Require(options.ClientId, nameof(options.ClientId));

            // The server derives the audience of a client from its ID and accepts no other.
            // The SDK derives the same string, so the caller does not write it a second time.
            this.tokenContext = new IdentityTokenContext(WorkloadIdentityConstants.AudiencePrefix + this.clientId);

            // A token URL that is not set, or is an empty string, is the default one. A value
            // of only whitespace is a value that the caller set: the default does not replace
            // it, and the check below rejects it.
            var url = string.IsNullOrEmpty(options.TokenUrl)
                ? WorkloadIdentityConstants.DefaultTokenUrl
                : options.TokenUrl;
            this.environmentId = FirstSet(options.EnvironmentId);
            this.resource = FirstSet(options.Resource) ?? WorkloadIdentityConstants.DefaultResource;
            this.scope = FirstSet(options.Scope);

            // https only, with no exception for localhost or a loopback address: the POST
            // carries the workload's identity token and the response carries the access token.
            if (!Uri.TryCreate(url, UriKind.Absolute, out var parsedUrl)
                || !IsTokenUrlScheme(parsedUrl.Scheme, allowHttpTokenUrl)
                || parsedUrl.Host.Length == 0)
            {
                throw new WorkloadIdentityException(
                    WorkloadIdentityException.InvalidConfiguration,
                    $"{nameof(options.TokenUrl)} must be an absolute https URL");
            }

            // The exchange sends no client secret and no Authorization header, so a user name
            // or a password in the URL has no use. The error does not quote the URL.
            if (parsedUrl.UserInfo.Length != 0)
            {
                throw new WorkloadIdentityException(
                    WorkloadIdentityException.InvalidConfiguration,
                    $"{nameof(options.TokenUrl)} must not contain a user name or password");
            }

            this.tokenUrl = parsedUrl;

            if (options.IdentityTokenProvider != null && options.IdentityTokenCallback != null)
            {
                throw new WorkloadIdentityException(
                    WorkloadIdentityException.InvalidConfiguration,
                    $"Set {nameof(options.IdentityTokenProvider)} or {nameof(options.IdentityTokenCallback)}, not both");
            }

            if (options.IdentityTokenProvider != null)
            {
                this.provider = options.IdentityTokenProvider;
            }
            else if (options.IdentityTokenCallback != null)
            {
                this.provider = IdentityTokenProvider.FromCallback(options.IdentityTokenCallback);
            }
            else
            {
                throw new WorkloadIdentityException(
                    WorkloadIdentityException.InvalidConfiguration,
                    $"{nameof(options.IdentityTokenProvider)} is required");
            }

            this.clock = clock ?? TimeProvider.System;
            this.sleeper = sleeper ?? ((delay, token) => Task.Delay(delay, this.clock, token));
            this.disposalToken = this.disposal.Token;

            // The exchange has its own HTTP client. Redirects can only be switched off on the
            // handler, and the client's own HttpClient may carry the caller's handlers, which
            // must never see the identity token.
            this.httpClient = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false }, disposeHandler: true)
            {
                // Each attempt has its own time limit on the clock (see ExchangeAsync), and
                // the whole exchange has the deadline. A third limit here would only hide them.
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }

        /// <summary>
        /// Returns the current access token as request headers. Reuses the cached token while
        /// it is fresh; otherwise waits for the one shared exchange.
        /// </summary>
        /// <param name="cancellationToken">Stops this caller's wait. The shared exchange keeps running for the others.</param>
        /// <returns>The <c>Authorization</c> header, the environment header when an environment ID is set, and their generation.</returns>
        /// <exception cref="WorkloadIdentityException">The exchange failed. A failure is not cached; the next call tries again.</exception>
        /// <exception cref="ObjectDisposedException">The credentials were disposed, before the call or while it waited for the exchange.</exception>
        public Task<CredentialSnapshot> ResolveAsync(CancellationToken cancellationToken)
        {
            Task<CredentialSnapshot> call;
            lock (this.gate)
            {
                ObjectDisposedException.ThrowIf(this.disposed, this);

                if (this.snapshot != null && this.IsFresh())
                {
                    return Task.FromResult(this.snapshot);
                }

                if (this.inflight == null)
                {
                    // Detached from this caller: it runs on its own deadline, so a caller
                    // that gives up does not cancel it for everyone else.
                    this.inflight = this.StartExchange();
                    Observe(this.inflight);
                }

                call = this.inflight;
            }

            return call.WaitAsync(cancellationToken);
        }

        /// <summary>
        /// Marks the token of the given generation as expired, so the next resolve exchanges
        /// again. Does nothing when a newer token is already cached, which keeps a late 401
        /// for an old token from discarding a fresh one.
        /// </summary>
        /// <param name="generation">The generation of the snapshot the API rejected.</param>
        public void Invalidate(long generation)
        {
            lock (this.gate)
            {
                if (this.generation == generation)
                {
                    this.rejected = true;
                }
            }
        }

        /// <summary>
        /// Stops an exchange in progress and releases the HTTP client used for the exchange.
        /// A call that waits for that exchange fails with <see cref="ObjectDisposedException"/>.
        /// </summary>
        public void Dispose()
        {
            lock (this.gate)
            {
                if (this.disposed)
                {
                    return;
                }

                this.disposed = true;
            }

            // Cancel first, outside the gate. An exchange in progress then stops as disposed.
            // Without the cancel, the exchange sees a failed attempt, and its retry spends one
            // more single-use identity token before it finds that the HTTP client is gone.
            try
            {
                this.disposal.Cancel();
            }
            finally
            {
                this.httpClient.Dispose();
                this.disposal.Dispose();
            }
        }

        private static string Require(string? value, string field)
        {
            return FirstSet(value)
                ?? throw new WorkloadIdentityException(
                    WorkloadIdentityException.InvalidConfiguration,
                    $"{field} is required");
        }

        // Uri lower-cases the scheme it parsed, so HTTPS:// is https here.
        private static bool IsTokenUrlScheme(string scheme, bool allowHttp)
        {
            return scheme == Uri.UriSchemeHttps || (allowHttp && scheme == Uri.UriSchemeHttp);
        }

        private static string? FirstSet(params string?[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }

        private static TimeSpan RefreshThreshold(TimeSpan lifetime)
        {
            var share = TimeSpan.FromTicks((long)Math.Round(lifetime.Ticks * WorkloadIdentityConstants.RefreshThresholdFraction));
            return share < WorkloadIdentityConstants.RefreshThresholdCap ? share : WorkloadIdentityConstants.RefreshThresholdCap;
        }

        // A token endpoint may repeat the assertion it was sent in its error text. Every
        // occurrence is replaced before the text is kept, so the assertion reaches no error.
        private static string? Scrub(string? text, string assertion)
        {
            if (text == null || assertion.Length == 0)
            {
                return text;
            }

            return text.Replace(assertion, WorkloadIdentityConstants.Redacted, StringComparison.Ordinal);
        }

        // Keeps the failure of a task that nobody waits for any more (every caller gave up,
        // or the deadline passed) from surfacing as an unobserved task exception.
        private static void Observe(Task task)
        {
            task.ContinueWith(
                faulted => _ = faulted.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        // Called with the gate held. The token's age comes from the clock's timestamp, which
        // is monotonic: a wall clock that is set back or forward changes nothing here.
        private bool IsFresh()
        {
            var remaining = this.lifetime - this.clock.GetElapsedTime(this.acquiredAt);
            return !this.rejected && remaining >= RefreshThreshold(this.lifetime);
        }

        // Starts the shared exchange on the thread pool without the starting caller's
        // execution context, so it carries no one request's ambient state or trace.
        private Task<CredentialSnapshot> StartExchange()
        {
            if (ExecutionContext.IsFlowSuppressed())
            {
                return Task.Run(this.RunExchangeAsync);
            }

            using (ExecutionContext.SuppressFlow())
            {
                return Task.Run(this.RunExchangeAsync);
            }
        }

        private async Task<CredentialSnapshot> RunExchangeAsync()
        {
            try
            {
                // The exchange stops at its deadline, or at once when the credentials are disposed.
                TokenBody token;
                using (var deadline = new CancellationTokenSource(WorkloadIdentityConstants.ExchangeDeadline, this.clock))
                using (var stop = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, this.disposalToken))
                {
                    token = await this.ExchangeAsync(stop.Token).ConfigureAwait(false);
                }

                var headers = new Dictionary<string, string>
                {
                    ["Authorization"] = "Bearer " + token.AccessToken,
                };

                // The server takes the environment from the client's own binding, so the
                // header is only a safety check. It is sent only when an environment ID is set.
                if (this.environmentId != null)
                {
                    headers[WorkloadIdentityConstants.EnvironmentHeader] = this.environmentId;
                }

                // Store the token and clear the in-flight exchange under one lock, before the
                // waiters are woken (they wake when this method returns).
                lock (this.gate)
                {
                    this.generation++;
                    this.lifetime = token.Lifetime;
                    this.acquiredAt = this.clock.GetTimestamp();
                    this.rejected = false;
                    this.snapshot = new CredentialSnapshot(headers, this.generation, recoverable: true);
                    this.inflight = null;
                    return this.snapshot;
                }
            }
            catch (Exception ex)
            {
                // Clear first, so a caller that sees the error and calls again at once starts
                // a new exchange and never joins this finished one.
                lock (this.gate)
                {
                    this.inflight = null;
                }

                if (ex is WorkloadIdentityException)
                {
                    throw;
                }

                // Disposed while the exchange ran: the waiters get the same error as a call
                // made after Dispose, whichever step the disposal interrupted.
                ObjectDisposedException.ThrowIf(this.disposalToken.IsCancellationRequested, this);

                throw new WorkloadIdentityException(WorkloadIdentityException.ExchangeFailed, description: null, innerException: ex);
            }
        }

        // One exchange: the provider call and the POST, retried on provider failures, transport
        // failures, 429 and 5xx with the client's own retry count and backoff. The stop token
        // is canceled at the deadline, and when the credentials are disposed.
        private async Task<TokenBody> ExchangeAsync(CancellationToken stop)
        {
            // What to report if the exchange stops now: the most recent failure.
            var failureCode = WorkloadIdentityException.ProviderFailed;
            string? failureDescription = null;
            Exception? failureCause = null;

            // The last 429 or 5xx response, kept until the next attempt for its Retry-After.
            HttpResponseMessage? retryResponse = null;

            try
            {
                for (var attempt = 0; attempt <= WorkOSOptions.DefaultMaxRetries; attempt++)
                {
                    if (attempt > 0)
                    {
                        var delay = WorkOSClient.ComputeRetryDelay(attempt, retryResponse);
                        await this.sleeper(delay, stop).ConfigureAwait(false);
                    }

                    retryResponse?.Dispose();
                    retryResponse = null;

                    // The provider is called again on every attempt: the source may have rotated.
                    failureCode = WorkloadIdentityException.ProviderFailed;
                    failureDescription = null;
                    failureCause = null;

                    string? provided;
                    try
                    {
                        // The provider is the caller's code. Run it off this thread and stop
                        // waiting at the deadline, so a provider that ignores its token, or
                        // blocks, cannot keep the exchange (and every waiter) from ending.
                        var providerCall = Task.Run(() => this.provider.GetTokenAsync(this.tokenContext, stop), stop);
                        Observe(providerCall);
                        provided = await providerCall.WaitAsync(stop).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException) || !stop.IsCancellationRequested)
                    {
                        failureCause = ex;
                        continue;
                    }

                    // Trimmed once, here. The form carries the trimmed token, and the redaction
                    // of an error looks for the string that the form carried.
                    var assertion = provided?.Trim() ?? string.Empty;
                    if (assertion.Length == 0)
                    {
                        failureDescription = "The identity token provider returned an empty token.";
                        continue;
                    }

                    failureCode = WorkloadIdentityException.ExchangeFailed;

                    HttpResponseMessage response;
                    try
                    {
                        // One attempt gets at most its own limit, so an attempt that stalls
                        // leaves time for a retry inside the deadline.
                        using var attemptLimit = new CancellationTokenSource(WorkloadIdentityConstants.ExchangeAttemptTimeout, this.clock);
                        using var attemptStop = CancellationTokenSource.CreateLinkedTokenSource(stop, attemptLimit.Token);
                        using var request = this.BuildExchangeRequest(assertion);
                        response = await this.httpClient.SendAsync(request, attemptStop.Token).ConfigureAwait(false);
                    }
                    catch (HttpRequestException ex)
                    {
                        failureCause = ex;
                        continue;
                    }
                    catch (OperationCanceledException ex) when (!stop.IsCancellationRequested)
                    {
                        // The attempt's own limit, not the deadline: a transport failure.
                        var seconds = (int)WorkloadIdentityConstants.ExchangeAttemptTimeout.TotalSeconds;
                        failureDescription = $"The token endpoint did not answer within {seconds} seconds.";
                        failureCause = ex;
                        continue;
                    }

                    // The status is checked before the body: a 429 or 5xx is retried even
                    // when its body carries an OAuth error.
                    var status = (int)response.StatusCode;
                    var body = TokenBody.Parse(await response.Content.ReadAsStringAsync(stop).ConfigureAwait(false), assertion);

                    if (status == 429 || status >= 500)
                    {
                        failureCode = body.Error ?? WorkloadIdentityException.ExchangeFailed;
                        failureDescription = body.ErrorDescription ?? $"The token endpoint returned HTTP {status}.";
                        retryResponse = response;
                        continue;
                    }

                    response.Dispose();

                    if (body.Error != null)
                    {
                        // An OAuth error is the server's final answer. It is not retried.
                        throw new WorkloadIdentityException(body.Error, body.ErrorDescription);
                    }

                    if (status >= 300 && status < 400)
                    {
                        throw new WorkloadIdentityException(
                            WorkloadIdentityException.ExchangeFailed,
                            $"The token endpoint answered with a redirect (HTTP {status}), which is not followed.");
                    }

                    if (status != 200)
                    {
                        throw new WorkloadIdentityException(
                            WorkloadIdentityException.InvalidResponse,
                            $"The token endpoint returned HTTP {status}.");
                    }

                    if (!body.IsObject)
                    {
                        throw new WorkloadIdentityException(
                            WorkloadIdentityException.InvalidResponse,
                            "The token endpoint's response was not a JSON object.");
                    }

                    if (string.IsNullOrEmpty(body.AccessToken))
                    {
                        throw new WorkloadIdentityException(
                            WorkloadIdentityException.InvalidResponse,
                            "The token endpoint's response has no access_token.");
                    }

                    return body;
                }
            }
            catch (OperationCanceledException ex) when (stop.IsCancellationRequested && !this.disposalToken.IsCancellationRequested)
            {
                // The deadline. A disposal is not caught here: the caller reports it.
                var seconds = (int)WorkloadIdentityConstants.ExchangeDeadline.TotalSeconds;
                throw new WorkloadIdentityException(
                    failureCode,
                    failureDescription ?? $"The exchange did not finish within {seconds} seconds.",
                    failureCause ?? ex);
            }
            finally
            {
                retryResponse?.Dispose();
            }

            throw new WorkloadIdentityException(failureCode, failureDescription, failureCause);
        }

        // No client secret, no Authorization header and no API key: the assertion is the credential.
        private HttpRequestMessage BuildExchangeRequest(string assertion)
        {
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("grant_type", WorkloadIdentityConstants.GrantType),
                new KeyValuePair<string, string>("assertion", assertion),
                new KeyValuePair<string, string>("client_id", this.clientId),
                new KeyValuePair<string, string>("resource", this.resource),
            };

            if (this.scope != null)
            {
                form.Add(new KeyValuePair<string, string>("scope", this.scope));
            }

            var request = new HttpRequestMessage(HttpMethod.Post, this.tokenUrl)
            {
                Content = new FormUrlEncodedContent(form),
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.TryAddWithoutValidation("User-Agent", WorkOSClient.UserAgent);
            return request;
        }

        /// <summary>
        /// The fields of a token endpoint response that the exchange reads. The two error
        /// fields are the server's own text: the assertion is taken out of them when the
        /// response is parsed, before anything keeps them.
        /// </summary>
        private readonly struct TokenBody
        {
            private TokenBody(string? error, string? errorDescription, string? accessToken, TimeSpan lifetime)
            {
                this.IsObject = true;
                this.Error = error;
                this.ErrorDescription = errorDescription;
                this.AccessToken = accessToken;
                this.Lifetime = lifetime;
            }

            internal bool IsObject { get; }

            internal string? Error { get; }

            internal string? ErrorDescription { get; }

            internal string? AccessToken { get; }

            internal TimeSpan Lifetime { get; }

            internal static TokenBody Parse(string body, string assertion)
            {
                try
                {
                    using var document = JsonDocument.Parse(body);
                    var root = document.RootElement;
                    if (root.ValueKind != JsonValueKind.Object)
                    {
                        return default;
                    }

                    return new TokenBody(
                        Scrub(StringField(root, "error"), assertion),
                        Scrub(StringField(root, "error_description"), assertion),
                        StringField(root, "access_token"),
                        LifetimeOf(root));
                }
                catch (JsonException)
                {
                    return default;
                }
            }

            private static string? StringField(JsonElement root, string name)
            {
                if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    var text = value.GetString();
                    return string.IsNullOrEmpty(text) ? null : text;
                }

                return null;
            }

            // Absent, not a number, not positive, or too large to be a real lifetime: the default.
            private static TimeSpan LifetimeOf(JsonElement root)
            {
                if (root.TryGetProperty("expires_in", out var value)
                    && value.ValueKind == JsonValueKind.Number
                    && value.TryGetDouble(out var seconds)
                    && seconds > 0
                    && seconds <= int.MaxValue)
                {
                    return TimeSpan.FromSeconds(seconds);
                }

                return WorkloadIdentityConstants.DefaultLifetime;
            }
        }
    }
}
