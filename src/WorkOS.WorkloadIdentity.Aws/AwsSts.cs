// @oagen-ignore-file
namespace WorkOS.WorkloadIdentity
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Amazon;
    using Amazon.Runtime;
    using Amazon.SecurityToken;
    using Amazon.SecurityToken.Model;

    /// <summary>
    /// Identity tokens from AWS STS (<c>GetWebIdentityToken</c>), for
    /// <see cref="WorkloadIdentityCredentialsOptions.IdentityTokenProvider"/>.
    /// The caller's IAM principal needs the <c>sts:GetWebIdentityToken</c> permission.
    /// </summary>
    public static class AwsSts
    {
        /// <summary>The signing algorithm requested for the token.</summary>
        internal const string SigningAlgorithm = "RS256";

        // The pseudo-region whose STS endpoint is the global one.
        private const string GlobalRegion = "aws-global";

        /// <summary>How long connecting to STS may take, and how long one request may take.</summary>
        private static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Creates a provider that asks STS for a web identity token. The token carries the
        /// audience of the client, <c>urn:workos:client:&lt;client_id&gt;</c>. The SDK derives
        /// that audience from the client ID and passes it to the provider.
        /// The STS client is built once, here, from the AWS SDK's default credential chain.
        /// </summary>
        /// <param name="region">
        /// The AWS region whose STS endpoint to call, for example <c>us-east-1</c>. When
        /// omitted, the region the AWS SDK resolves (<c>AWS_REGION</c>, the shared config
        /// file, instance metadata) is used.
        /// </param>
        /// <returns>A provider that fetches a token on every call. It neither caches nor retries; the SDK does both.</returns>
        /// <exception cref="InvalidOperationException">No region was given and the AWS SDK could not resolve one.</exception>
        public static IIdentityTokenProvider Create(string? region = null)
        {
            var config = BuildConfig(region, FallbackRegionFactory.GetRegionEndpoint);
            return new Provider(new AmazonSecurityTokenServiceClient(config));
        }

        /// <summary>
        /// Creates a provider on an existing STS client. The seam tests use to stub STS.
        /// </summary>
        /// <param name="client">The STS client to call.</param>
        /// <returns>A provider that fetches a token on every call.</returns>
        internal static IIdentityTokenProvider Create(IAmazonSecurityTokenService client)
        {
            return new Provider(client);
        }

        /// <summary>
        /// Builds the STS client configuration for a region. Always regional: STS is never
        /// called on its global endpoint. The client makes one attempt per call and allows
        /// 10 seconds to connect and 10 seconds for the request.
        /// </summary>
        /// <param name="region">The region the caller asked for, if any.</param>
        /// <param name="resolveRegion">Finds a region when the caller gave none; returns null when there is none.</param>
        /// <returns>The configuration to build the STS client from.</returns>
        internal static AmazonSecurityTokenServiceConfig BuildConfig(string? region, Func<RegionEndpoint?> resolveRegion)
        {
            var endpoint = string.IsNullOrWhiteSpace(region)
                ? resolveRegion()
                : RegionEndpoint.GetBySystemName(region);

            if (endpoint == null)
            {
                throw new InvalidOperationException(
                    "No AWS region is configured. Pass a region to AwsSts.Create, or set AWS_REGION.");
            }

            if (string.Equals(endpoint.SystemName, GlobalRegion, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "The STS global endpoint is not supported. Use a regional endpoint, for example us-east-1.");
            }

            return new AmazonSecurityTokenServiceConfig
            {
                RegionEndpoint = endpoint,

                // One provider call is one STS request. The AWS SDK would otherwise retry
                // a throttled or failed call inside the client, and the WorkOS SDK already
                // calls the provider again on every exchange attempt.
                MaxErrorRetry = 0,

                // The AWS SDK also sends a request again after some socket errors, for example a
                // connection reset. These retries are not part of MaxErrorRetry, and a timed-out
                // request can cause one.
                MaxStaleConnectionRetries = 0,

                // The limit the other providers give their one HTTP request.
                ConnectTimeout = HttpTimeout,
                Timeout = HttpTimeout,
            };
        }

        private sealed class Provider : IIdentityTokenProvider
        {
            private readonly IAmazonSecurityTokenService client;

            internal Provider(IAmazonSecurityTokenService client) => this.client = client;

            public async Task<string> GetTokenAsync(IdentityTokenContext context, CancellationToken cancellationToken)
            {
                ArgumentNullException.ThrowIfNull(context);

                // DurationSeconds is left unset, so STS applies its default lifetime.
                var request = new GetWebIdentityTokenRequest
                {
                    Audience = new List<string> { context.Audience },
                    SigningAlgorithm = SigningAlgorithm,
                };

                GetWebIdentityTokenResponse response;
                try
                {
                    response = await this.client.GetWebIdentityTokenAsync(request, cancellationToken).ConfigureAwait(false);
                }
                catch (AmazonServiceException ex)
                {
                    throw new InvalidOperationException($"sts:GetWebIdentityToken failed with {ex.ErrorCode}.", ex);
                }
                catch (AmazonClientException ex)
                {
                    throw new InvalidOperationException("sts:GetWebIdentityToken could not be called.", ex);
                }

                if (string.IsNullOrEmpty(response?.WebIdentityToken))
                {
                    throw new InvalidOperationException("sts:GetWebIdentityToken returned no token.");
                }

                return response.WebIdentityToken;
            }
        }
    }
}
