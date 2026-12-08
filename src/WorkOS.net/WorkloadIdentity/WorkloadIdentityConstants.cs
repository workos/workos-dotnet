// @oagen-ignore-file
namespace WorkOS
{
    using System;

    /// <summary>
    /// The fixed values of workload identity federation. Each one is defined here and nowhere else.
    /// </summary>
    internal static class WorkloadIdentityConstants
    {
        /// <summary>The header that carries the environment ID on every API request, when one is set.</summary>
        internal const string EnvironmentHeader = "x-url-environment-id";

        /// <summary>The OAuth grant type of the exchange.</summary>
        internal const string GrantType = "urn:ietf:params:oauth:grant-type:jwt-bearer";

        /// <summary>The token endpoint when none is configured. One URL serves every environment.</summary>
        internal const string DefaultTokenUrl = "https://signin.workos.com/oauth2/token";

        /// <summary>
        /// The start of the audience of a client. The client ID follows it. The server
        /// derives the same audience and accepts no other.
        /// </summary>
        internal const string AudiencePrefix = "urn:workos:client:";

        /// <summary>The <c>resource</c> form field when none is configured.</summary>
        internal const string DefaultResource = "https://api.workos.com";

        /// <summary>The share of a token's lifetime that counts as "about to expire".</summary>
        internal const double RefreshThresholdFraction = 0.2;

        /// <summary>The longest <see cref="WorkloadIdentityException.Description"/> kept from a server response.</summary>
        internal const int DescriptionLimit = 500;

        /// <summary>What replaces the assertion wherever the token endpoint repeats it in its error text.</summary>
        internal const string Redacted = "[redacted]";

        /// <summary>The refresh threshold never exceeds this, however long the token lives.</summary>
        internal static readonly TimeSpan RefreshThresholdCap = TimeSpan.FromSeconds(60);

        /// <summary>The lifetime assumed when the token response has no usable <c>expires_in</c>.</summary>
        internal static readonly TimeSpan DefaultLifetime = TimeSpan.FromSeconds(300);

        /// <summary>The time allowed for one whole exchange, including its retries and backoff.</summary>
        internal static readonly TimeSpan ExchangeDeadline = TimeSpan.FromSeconds(30);

        /// <summary>
        /// The time allowed for one exchange POST, so that an attempt that stalls leaves time
        /// for a retry inside the deadline. The provider packages use the same limit.
        /// </summary>
        internal static readonly TimeSpan ExchangeAttemptTimeout = TimeSpan.FromSeconds(10);
    }
}
