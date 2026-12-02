// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.IdentityModel.Protocols;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;

    /// <summary>
    /// Holds the JWKS of the client for <see cref="SessionService"/>.
    /// </summary>
    /// <remarks>
    /// The cache reads the JWKS when it holds no keys. It reads the JWKS
    /// again when a token names a key that it does not have, for example
    /// after a key rotation. Each read is awaited. Thus the first token that
    /// names a new key authenticates. Concurrent callers wait for the same
    /// read. A read that an unknown key ID starts occurs no more than once
    /// in each cooldown period. If a read fails, the cache keeps the keys
    /// that it holds.
    /// </remarks>
    internal sealed class JwksCache
    {
        private readonly IConfigurationRetriever<OpenIdConnectConfiguration> configurationRetriever;
        private readonly IDocumentRetriever documentRetriever;
        private readonly SemaphoreSlim readLock = new SemaphoreSlim(1, 1);
        private OpenIdConnectConfiguration? jwks;

        // The Stopwatch timestamp of the last read that an unknown key ID
        // started. Null before the first such read.
        private long? lastRefresh;

        public JwksCache(
            string address,
            IConfigurationRetriever<OpenIdConnectConfiguration> configurationRetriever,
            IDocumentRetriever documentRetriever,
            TimeSpan cooldown)
        {
            this.Address = address;
            this.configurationRetriever = configurationRetriever;
            this.documentRetriever = documentRetriever;
            this.Cooldown = cooldown;
        }

        /// <summary>Gets the URL of the JWKS.</summary>
        public string Address { get; }

        /// <summary>
        /// Gets the minimum time between two reads that an unknown key ID
        /// starts.
        /// </summary>
        public TimeSpan Cooldown { get; }

        /// <summary>
        /// Gets the JWKS. Reads the JWKS if the cache holds none. Reads the
        /// JWKS again if it has no key with the key ID and the cooldown
        /// period after the last such read has passed.
        /// </summary>
        /// <param name="keyId">The key ID that the token names.</param>
        /// <param name="cancellationToken">
        /// Stops the wait for a read that another caller started. The read
        /// itself continues, because other callers wait for its result.
        /// </param>
        /// <returns>
        /// The JWKS that the cache holds after the call. It can lack the key.
        /// </returns>
        public async Task<OpenIdConnectConfiguration> GetAsync(string keyId, CancellationToken cancellationToken)
        {
            var jwks = Volatile.Read(ref this.jwks);
            if (jwks != null && HasKey(jwks, keyId))
            {
                return jwks;
            }

            await this.readLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                // Another caller can complete a read while this one waits.
                jwks = this.jwks;
                if (jwks != null)
                {
                    if (HasKey(jwks, keyId) || this.InCooldown())
                    {
                        return jwks;
                    }

                    this.lastRefresh = Stopwatch.GetTimestamp();
                }

                try
                {
                    jwks = await this.configurationRetriever
                        .GetConfigurationAsync(this.Address, this.documentRetriever, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch when (this.jwks is { } current)
                {
                    return current;
                }

                Volatile.Write(ref this.jwks, jwks);
                return jwks;
            }
            finally
            {
                this.readLock.Release();
            }
        }

        private static bool HasKey(OpenIdConnectConfiguration jwks, string keyId)
        {
            return jwks.SigningKeys.Any(key => key.KeyId == keyId);
        }

        private bool InCooldown()
        {
            return this.lastRefresh is long lastRefresh
                && Stopwatch.GetElapsedTime(lastRefresh) < this.Cooldown;
        }
    }
}
