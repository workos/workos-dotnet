// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Reflection;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A client to manage requests to the WorkOS API.
    /// </summary>
    public partial class WorkOSClient : IDisposable
    {
        /// <summary>
        /// Upper bound applied to a server-supplied Retry-After value, so a
        /// 429/503 carrying a very long hint cannot stall the call indefinitely.
        /// </summary>
        internal static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

        private readonly bool ownsHttpClient;

        // Every request authenticates through this, a static API key included.
        private readonly IWorkOSCredentials credentials;

        // Non-spec service backing fields (hand-maintained)
        private PasswordlessService? passwordless;
        private ActionsService? actions;
        private SessionService? session;
        private bool disposed;

        /// <summary>
        /// Initializes a new instance of the <see cref="WorkOSClient"/> class.
        /// </summary>
        /// <param name="options">Parameters to create the client with.</param>
        /// <exception cref="ArgumentException">Neither an API key nor credentials were given, or both were.</exception>
        public WorkOSClient(WorkOSOptions options)
        {
            var hasApiKey = !string.IsNullOrEmpty(options.ApiKey);

            if (options.Credentials != null && hasApiKey)
            {
                throw new ArgumentException(
                    "Set either ApiKey or Credentials, not both.",
                    nameof(options));
            }

            if (options.Credentials == null && !hasApiKey)
            {
                throw new ArgumentException("API Key is required", nameof(options.ApiKey));
            }

            this.ApiBaseURL = options.ApiBaseURL ?? DefaultApiBaseURL;
            this.ApiKey = options.ApiKey ?? string.Empty;
            this.credentials = options.Credentials ?? new StaticKeyCredentials(this.ApiKey);
            this.ClientId = options.ClientId;
            this.MaxRetries = options.MaxRetries;
            this.ownsHttpClient = options.HttpClient == null;
            this.HttpClient = options.HttpClient ?? this.DefaultHttpClient();
        }

        /// <summary>
        /// Describes the .NET SDK version.
        /// </summary>
        public static string SdkVersion =>
            typeof(WorkOSClient).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion
                .Split('+')[0] ?? "unknown";

        /// <summary>
        /// Default timeout for HTTP requests.
        /// </summary>
        public static TimeSpan DefaultTimeout => TimeSpan.FromSeconds(60);

        /// <summary>
        /// Default base URL for the WorkOS API.
        /// </summary>
        public static string DefaultApiBaseURL => "https://api.workos.com";

        /// <summary>
        /// The base URL for the WorkOS API.
        /// </summary>
        public string ApiBaseURL { get; }

        /// <summary>
        /// The API key used to authenticate requests to the WorkOS API. Empty when the client
        /// was constructed with <see cref="WorkOSOptions.Credentials"/> instead of a key.
        /// </summary>
        public string ApiKey { get; }

        /// <summary>
        /// The WorkOS Client ID (e.g., <c>client_01H...</c>) used for SSO and User Management
        /// endpoints that require an OAuth client identifier. May be <see langword="null"/>
        /// if the client was constructed without one; operations that require a Client ID will
        /// throw via <see cref="RequireClientId"/>.
        /// </summary>
        public string? ClientId { get; }

        /// <summary>
        /// Maximum number of automatic retries for retryable requests.
        /// </summary>
        public int MaxRetries { get; }

        // Non-spec service accessors (hand-maintained)

        /// <summary>Gets the Passwordless service for magic-link sessions.</summary>
        public virtual PasswordlessService Passwordless => this.passwordless ??= new PasswordlessService(this);

        /// <summary>Gets the Actions service for AuthKit Actions verification and signing.</summary>
        public virtual ActionsService Actions => this.actions ??= new ActionsService();

        /// <summary>Gets the Session service for sealed session management and JWT validation.</summary>
        public virtual SessionService Session => this.session ??= new SessionService(this);

        /// <summary>
        /// The <c>User-Agent</c> the SDK sends, on API requests and on the workload identity
        /// token exchange.
        /// </summary>
        internal static string UserAgent => $"workos-dotnet/{SdkVersion}";

        /// <summary>
        /// The client used to make HTTP requests to the WorkOS API.
        /// </summary>
        private HttpClient HttpClient { get; }

        /// <summary>
        /// Creates a caller-owned feature flags runtime using this client's transport.
        /// Call StartAsync to begin polling and dispose the runtime before disposing this client.
        /// </summary>
        /// <param name="options">Polling and bootstrap options.</param>
        /// <returns>A locally evaluating runtime client.</returns>
        public FeatureFlagsRuntimeClient CreateFeatureFlagsRuntimeClient(FeatureFlagsRuntimeOptions? options = null)
        {
            return new FeatureFlagsRuntimeClient(this, options);
        }

        /// <summary>
        /// Creates a new HTTP client instance.
        /// </summary>
        /// <returns>An instance of the HTTP client to make requests.</returns>
        public HttpClient DefaultHttpClient()
        {
            return new HttpClient
            {
                Timeout = DefaultTimeout,
            };
        }

        /// <summary>
        /// Disposes the internally-created <see cref="HttpClient"/> instance.
        /// Caller-supplied clients remain owned by the caller.
        /// </summary>
        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Constructs the absolute URL the SDK would send for <paramref name="request"/>,
        /// without performing any HTTP I/O. Used by URL-builder methods such as
        /// <c>GetAuthorizationUrl</c> on the SSO service and
        /// <see cref="UserManagementService.GetAuthorizationUrl"/>, which return a URL
        /// that the caller redirects the browser to rather than calling themselves.
        /// </summary>
        /// <param name="request">The request to build a URI for. Only the Path and (for
        /// GET/DELETE) Options participate; Method, AccessToken, headers, and request
        /// bodies are ignored.</param>
        /// <returns>The full request URI including any query string.</returns>
        /// <exception cref="ArgumentException">The request path contains a raw or percent-encoded dot segment.</exception>
        public virtual Uri BuildRequestUri(WorkOSRequest request)
        {
            return this.BuildUri(request);
        }

        /// <summary>
        /// Returns the configured <see cref="ClientId"/>, throwing an <see cref="InvalidOperationException"/>
        /// with a descriptive message if it was not set. Used by generated services for endpoints
        /// that require a <c>client_id</c> parameter (SSO, User Management authenticate-with-* flows).
        /// </summary>
        /// <returns>The non-empty Client ID.</returns>
        /// <exception cref="InvalidOperationException">Thrown when the client was configured without a <see cref="ClientId"/>.</exception>
        public string RequireClientId()
        {
            if (string.IsNullOrEmpty(this.ClientId))
            {
                throw new InvalidOperationException(
                    "ClientId is required for this operation. Set WorkOSOptions.ClientId when constructing the WorkOSClient.");
            }

            return this.ClientId!;
        }

        /// <summary>
        /// Makes a request to the WorkOS API with automatic retries for retryable
        /// failures (429, 5xx, and network errors). Uses exponential backoff with
        /// full jitter and honors the <c>Retry-After</c> header when present.
        /// </summary>
        /// <param name="request">The request to make to the WorkOS API.</param>
        /// <param name="cancellationToken">A token used to cancel the request.</param>
        /// <returns>The response from the WorkOS API.</returns>
        public virtual async Task<HttpResponseMessage> MakeRawAPIRequest(
            WorkOSRequest request,
            CancellationToken cancellationToken = default)
        {
            var maxRetries = request.RequestOptions?.MaxRetries ?? this.MaxRetries;

            // Resolve the idempotency key once, outside the retry loop, so every
            // attempt for a given logical request reuses the same key. Generating
            // a fresh GUID per attempt would defeat the server-side dedup that
            // makes retries safe.
            var idempotencyKey = request.RequestOptions?.IdempotencyKey;
            if (string.IsNullOrWhiteSpace(idempotencyKey) && request.Method == HttpMethod.Post)
            {
                idempotencyKey = Guid.NewGuid().ToString();
            }

            // One 401 recovery per logical request. Set once and never cleared, however
            // many transport retries follow, so a rejected credential cannot loop.
            var recoveryUsed = false;

            HttpResponseMessage? response = null;

            for (int attempt = 0; attempt <= maxRetries; attempt++)
            {
                if (attempt > 0)
                {
                    var delay = ComputeRetryDelay(attempt, response);
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }

                var canRetry = attempt < maxRetries;

                // Resolve before every attempt, transport retries included, so a retry
                // never sends an expired token. Resolving happens outside the send, so a
                // credential failure is final and is never retried as a network error.
                var snapshot = await this.ResolveCredentialsAsync(request, cancellationToken).ConfigureAwait(false);
                response = await this.SendAttemptAsync(request, idempotencyKey, snapshot, canRetry, cancellationToken)
                    .ConfigureAwait(false);

                if (response != null
                    && response.StatusCode == HttpStatusCode.Unauthorized
                    && snapshot.Recoverable
                    && !recoveryUsed)
                {
                    // The credential this attempt used was rejected. Invalidate that
                    // generation (not whichever is current), resolve again and resend the
                    // same request at once: no backoff, and no transport retry spent.
                    recoveryUsed = true;
                    response.Dispose();
                    this.credentials.Invalidate(snapshot.Generation);
                    snapshot = await this.ResolveCredentialsAsync(request, cancellationToken).ConfigureAwait(false);
                    response = await this.SendAttemptAsync(request, idempotencyKey, snapshot, canRetry, cancellationToken)
                        .ConfigureAwait(false);
                }

                if (response == null)
                {
                    // Retryable transport error, and we have attempts left.
                    continue;
                }

                if (response.IsSuccessStatusCode)
                {
                    return response;
                }

                // Only retry on 429 and 5xx.
                var statusCode = (int)response.StatusCode;
                if ((statusCode == 429 || statusCode >= 500) && attempt < maxRetries)
                {
                    continue;
                }

                // Non-retryable error or out of retries.
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                throw MapError(response.StatusCode, body);
            }

            // Should not be reachable, but satisfy the compiler.
            return response!;
        }

        /// <summary>
        /// Makes a request to the WorkOS API and parses the JSON response.
        /// </summary>
        /// <typeparam name="T">The return type from the request.</typeparam>
        /// <param name="request">The request to make to the WorkOS API.</param>
        /// <param name="cancellationToken">A token used to cancel the request.</param>
        /// <returns>The response from the WorkOS API.</returns>
        public virtual async Task<T> MakeAPIRequest<T>(
            WorkOSRequest request,
            CancellationToken cancellationToken = default)
        {
            var response = await this.MakeRawAPIRequest(request, cancellationToken).ConfigureAwait(false);
            var reader = new StreamReader(
                await response.Content.ReadAsStreamAsync().ConfigureAwait(false));
            var data = await reader.ReadToEndAsync().ConfigureAwait(false);
            return RequestUtilities.FromJson<T>(data);
        }

        /// <summary>
        /// Auto-pages through a list endpoint, yielding individual items across all pages.
        /// </summary>
        /// <typeparam name="T">The item type.</typeparam>
        /// <param name="request">The initial list request.</param>
        /// <param name="cancellationToken">A token used to cancel the request.</param>
        /// <returns>An async sequence of items.</returns>
        public async IAsyncEnumerable<T> ListAutoPagingAsync<T>(
            WorkOSRequest request,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            // Clone the caller's options up front so advancement never
            // mutates state the caller still holds a reference to. The
            // first request uses the untouched clone; subsequent pages
            // update only our copy.
            //
            // A caller that gives no options still needs a place for the
            // cursor. Without one, each request is the first request again
            // and the loop does not end. The stand-in has no order, so the
            // first request stays as it was: it has no query parameters.
            BaseOptions workingOptions = request.Options?.Clone() ?? new ListOptions { Order = null };
            var workingRequest = new WorkOSRequest
            {
                Method = request.Method,
                Path = request.Path,
                AccessToken = request.AccessToken,
                Options = workingOptions,
                RequestOptions = request.RequestOptions,
                ExtraQueryParams = request.ExtraQueryParams,
                ExtraBodyParams = request.ExtraBodyParams,
            };

            string? afterCursor = null;
            while (true)
            {
                if (afterCursor != null && workingOptions is ListOptions listOpts)
                {
                    // Advancing with `after` — clear `before` so we don't send
                    // both cursors (which the API treats as an invalid request).
                    listOpts.After = afterCursor;
                    listOpts.Before = null;
                }

                var page = await this.MakeAPIRequest<WorkOSList<T>>(workingRequest, cancellationToken)
                    .ConfigureAwait(false);

                if (page?.Data == null)
                {
                    yield break;
                }

                foreach (var item in page.Data)
                {
                    yield return item;
                }

                afterCursor = page.ListMetadata?.After;
                if (string.IsNullOrEmpty(afterCursor))
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// The delay before a retry: exponential backoff with full jitter, and never less
        /// than the previous response's <c>Retry-After</c> (capped at <see cref="MaxRetryAfter"/>).
        /// Shared with the workload identity token exchange, so both retry the same way.
        /// </summary>
        /// <param name="attempt">The number of the attempt about to be made; the first retry is 1.</param>
        /// <param name="response">The response that is being retried, if there was one.</param>
        /// <returns>How long to wait.</returns>
        internal static TimeSpan ComputeRetryDelay(int attempt, HttpResponseMessage? response)
        {
            // Base delay: 0.5s * 2^(attempt-1) → 0.5s, 1s, 2s, 4s, ...
            var baseDelay = TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt - 1));

            // Full jitter: uniform random in [0, baseDelay]
            var jitteredMs = Random.Shared.NextDouble() * baseDelay.TotalMilliseconds;
            var delay = TimeSpan.FromMilliseconds(jitteredMs);

            // Honor Retry-After header as minimum.
            if (response?.Headers.RetryAfter != null)
            {
                TimeSpan retryAfterDelay;
                if (response.Headers.RetryAfter.Delta.HasValue)
                {
                    retryAfterDelay = response.Headers.RetryAfter.Delta.Value;
                }
                else if (response.Headers.RetryAfter.Date.HasValue)
                {
                    retryAfterDelay = response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow;
                    if (retryAfterDelay < TimeSpan.Zero)
                    {
                        retryAfterDelay = TimeSpan.Zero;
                    }
                }
                else
                {
                    retryAfterDelay = TimeSpan.Zero;
                }

                if (retryAfterDelay > MaxRetryAfter)
                {
                    retryAfterDelay = MaxRetryAfter;
                }

                if (retryAfterDelay > delay)
                {
                    delay = retryAfterDelay;
                }
            }

            return delay;
        }

        /// <summary>
        /// Returns the API key for a request that sends it as <c>client_secret</c>: the User
        /// Management authenticate calls and the SSO token exchange. A client built with
        /// <see cref="WorkOSOptions.Credentials"/> has no API key to send, so the call is
        /// refused here, before any request or token exchange.
        /// </summary>
        /// <param name="method">The calling method, named in the error. The compiler fills it in.</param>
        /// <returns>The non-empty API key.</returns>
        /// <exception cref="InvalidOperationException">The client was built with credentials and has no API key.</exception>
        internal string GetClientSecret([System.Runtime.CompilerServices.CallerMemberName] string method = "")
        {
            // The constructor accepts an empty key only together with credentials, so an
            // empty key here means a client that authenticates with credentials.
            if (string.IsNullOrEmpty(this.ApiKey))
            {
                throw new InvalidOperationException(
                    $"{method} needs an API key: this request sends it as the client secret. A client that authenticates with workload identity has no API key, so use a client built with one for this call.");
            }

            return this.ApiKey;
        }

        private static Exception MapError(HttpStatusCode statusCode, string body)
        {
            switch ((int)statusCode)
            {
                case 401:
                    return new AuthenticationException(body);
                case 404:
                    return new NotFoundException(body);
                case 422:
                    return new UnprocessableEntityException(body);
                case 429:
                    return new RateLimitExceededException(body);
                default:
                    if ((int)statusCode >= 500)
                    {
                        return new ServerException(body);
                    }

                    return new ApiException(body, statusCode);
            }
        }

        // Sets the credential's headers on a request. Authorization goes through the typed
        // setter, which replaces any existing value and throws on a malformed credential,
        // where an unvalidated add would drop the header and send the request without one.
        private static void ApplyCredentialHeaders(HttpRequestMessage requestMessage, CredentialSnapshot snapshot)
        {
            foreach (var header in snapshot.Headers)
            {
                if (string.Equals(header.Key, "Authorization", StringComparison.OrdinalIgnoreCase))
                {
                    var separator = header.Value.IndexOf(' ');
                    var scheme = separator < 0 ? header.Value : header.Value.Substring(0, separator);
                    try
                    {
                        requestMessage.Headers.Authorization = separator < 0
                            ? new AuthenticationHeaderValue(scheme)
                            : new AuthenticationHeaderValue(scheme, header.Value.Substring(separator + 1));
                    }
                    catch (FormatException ex) when (ex.Message.Contains(scheme, StringComparison.Ordinal))
                    {
                        // The runtime quotes an invalid scheme in its message. For a value with
                        // no scheme, that text is the credential itself, so it is not repeated.
                        throw new FormatException("The credentials returned an Authorization header that is not a valid header value.");
                    }

                    continue;
                }

                requestMessage.Headers.Remove(header.Key);
                requestMessage.Headers.Add(header.Key, header.Value);
            }
        }

        /// <summary>
        /// Releases managed resources owned by the client.
        /// </summary>
        /// <param name="disposing">Whether managed resources should be disposed.</param>
        private void Dispose(bool disposing)
        {
            if (this.disposed)
            {
                return;
            }

            if (disposing && this.ownsHttpClient)
            {
                this.HttpClient.Dispose();
            }

            this.disposed = true;
        }

        private static bool UsesQueryString(HttpMethod method) =>
            method == HttpMethod.Get || method == HttpMethod.Delete;

        // The credential one attempt of this request is sent with. A per-request access
        // token or API key keeps its precedence over the client's credentials; such a
        // request is never recoverable, because the override is fixed and a 401 on it is final.
        private Task<CredentialSnapshot> ResolveCredentialsAsync(WorkOSRequest request, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(request.AccessToken))
            {
                return Task.FromResult(StaticKeyCredentials.Snapshot(request.AccessToken));
            }

            // Per-request API key override via RequestOptions
            var apiKeyOverride = request.RequestOptions?.ApiKey;
            if (apiKeyOverride != null)
            {
                return Task.FromResult(StaticKeyCredentials.Snapshot(apiKeyOverride));
            }

            return this.credentials.ResolveAsync(cancellationToken);
        }

        // Sends one HTTP attempt. Returns null for a retryable transport failure when another
        // attempt is allowed; when none is, the failure propagates to the caller.
        private async Task<HttpResponseMessage?> SendAttemptAsync(
            WorkOSRequest request,
            string? idempotencyKey,
            CredentialSnapshot snapshot,
            bool canRetry,
            CancellationToken cancellationToken)
        {
            // Must build a fresh HttpRequestMessage per attempt because
            // HttpClient disposes the content after sending.
            var requestMessage = this.CreateHttpRequestMessage(request, idempotencyKey, snapshot);

            try
            {
                return await this.HttpClient.SendAsync(requestMessage, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (HttpRequestException) when (canRetry)
            {
                // Retryable transport error.
                return null;
            }
            catch (TaskCanceledException) when (canRetry && !cancellationToken.IsCancellationRequested)
            {
                // Timeout (not caller cancellation) — retryable.
                return null;
            }
        }

        private HttpRequestMessage CreateHttpRequestMessage(WorkOSRequest request, string? idempotencyKey, CredentialSnapshot snapshot)
        {
            Uri uri = this.BuildUri(request);
            HttpContent? content = null;

            if (!UsesQueryString(request.Method))
            {
                content = RequestUtilities.CreateHttpContent(request);
            }

            var requestMessage = new HttpRequestMessage(request.Method, uri);
            requestMessage.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("utf-8"));

            // The credential resolved for this attempt: the API key, a per-request
            // override, or a workload identity token with its environment header.
            ApplyCredentialHeaders(requestMessage, snapshot);

            // Idempotency key is resolved once per logical request in
            // MakeRawAPIRequest (outside the retry loop) and passed in here so
            // that every retry attempt sends the same value (per
            // sdk-runtime-contract §2). Fall back to the explicit
            // RequestOptions value for callers that invoke this directly.
            var effectiveIdempotencyKey = idempotencyKey ?? request.RequestOptions?.IdempotencyKey;
            if (!string.IsNullOrWhiteSpace(effectiveIdempotencyKey))
            {
                requestMessage.Headers.TryAddWithoutValidation("Idempotency-Key", effectiveIdempotencyKey);
            }

            requestMessage.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            if (request.WorkOSHeaders != null)
            {
                foreach (var header in request.WorkOSHeaders)
                {
                    requestMessage.Headers.Add(header.Key, header.Value);
                }
            }

            requestMessage.Content = content;
            return requestMessage;
        }

        private Uri BuildUri(WorkOSRequest request)
        {
            // System.Uri normalizes raw and escaped dot segments, which can retarget requests.
            foreach (var segment in request.Path.Split('/'))
            {
                var unescapedSegment = Uri.UnescapeDataString(segment);
                if (unescapedSegment == "." || unescapedSegment == "..")
                {
                    throw new ArgumentException("Request paths must not contain dot segments.", nameof(request.Path));
                }
            }

            var builder = new StringBuilder();
            var options = request.Options;
            builder.Append(this.ApiBaseURL);
            builder.Append(request.Path);

            if (UsesQueryString(request.Method) && options != null)
            {
                var queryParameters = RequestUtilities.CreateQueryString(options);
                if (queryParameters != null && queryParameters.Length > 0)
                {
                    builder.Append("?");
                    builder.Append(queryParameters);
                }
            }

            // Append extra query params from parameter-group dispatch.
            if (request.ExtraQueryParams != null)
            {
                foreach (var kv in request.ExtraQueryParams)
                {
                    builder.Append(builder.ToString().Contains("?") ? "&" : "?");
                    builder.Append($"{System.Net.WebUtility.UrlEncode(kv.Key)}={System.Net.WebUtility.UrlEncode(kv.Value)}");
                }
            }

            return new Uri(builder.ToString());
        }
    }
}
