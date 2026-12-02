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
    /// after a key rotation, and when its keys are older than the maximum
    /// age. Then a key that the JWKS removed stops verifying. One read
    /// serves all callers. A caller whose key the cache does not have waits
    /// for the read. Thus the first token that names a new key
    /// authenticates. A caller whose key the cache has does not wait for a
    /// read that another caller started. It uses the keys that the cache
    /// holds. Each caller can cancel its own wait. The read continues. After
    /// the cache holds keys, it starts no more than one read in each
    /// cooldown period. If a read fails, the cache keeps the keys that it
    /// holds.
    /// </remarks>
    internal sealed class JwksCache
    {
        private readonly IConfigurationRetriever<OpenIdConnectConfiguration> configurationRetriever;
        private readonly IDocumentRetriever documentRetriever;
        private readonly object gate = new object();

        // The fields below change only in a lock on the gate.
        private OpenIdConnectConfiguration? jwks;
        private Task<OpenIdConnectConfiguration>? read;
        private long lastRead;
        private long? lastRefresh;

        public JwksCache(
            string address,
            IConfigurationRetriever<OpenIdConnectConfiguration> configurationRetriever,
            IDocumentRetriever documentRetriever,
            TimeSpan cooldown,
            TimeSpan maxAge)
        {
            this.Address = address;
            this.configurationRetriever = configurationRetriever;
            this.documentRetriever = documentRetriever;
            this.Cooldown = cooldown;
            this.MaxAge = maxAge;
        }

        /// <summary>Gets the URL of the JWKS.</summary>
        public string Address { get; }

        /// <summary>
        /// Gets the minimum time between two reads after the cache holds
        /// keys.
        /// </summary>
        public TimeSpan Cooldown { get; }

        /// <summary>
        /// Gets the age of the keys after which the next token starts a read.
        /// </summary>
        public TimeSpan MaxAge { get; }

        /// <summary>Gets the JWKS for a token.</summary>
        /// <param name="keyId">The key ID that the token names.</param>
        /// <param name="cancellationToken">Stops the wait for a read.</param>
        /// <returns>
        /// The JWKS that the cache holds after the call. It can lack the key.
        /// </returns>
        public async Task<OpenIdConnectConfiguration> GetAsync(string keyId, CancellationToken cancellationToken)
        {
            Task<OpenIdConnectConfiguration> read;
            lock (this.gate)
            {
                var jwks = this.jwks;
                var hasKey = jwks != null && HasKey(jwks, keyId);
                if (hasKey && this.IsFresh())
                {
                    return jwks!;
                }

                if (this.read != null)
                {
                    // Another caller started a read. A token with a key that
                    // the cache has uses the keys that the cache holds.
                    if (hasKey)
                    {
                        return jwks!;
                    }

                    read = this.read;
                }
                else
                {
                    if (jwks != null)
                    {
                        if (this.InCooldown())
                        {
                            return jwks;
                        }

                        this.lastRefresh = Stopwatch.GetTimestamp();
                    }

                    read = this.StartRead();
                }
            }

            try
            {
                return await read.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // The read failed. Keep the keys that the cache holds.
                lock (this.gate)
                {
                    if (this.jwks != null)
                    {
                        return this.jwks;
                    }
                }

                throw;
            }
        }

        private static bool HasKey(OpenIdConnectConfiguration jwks, string keyId)
        {
            return jwks.SigningKeys.Any(key => key.KeyId == keyId);
        }

        // Starts a read. The caller holds the lock on the gate.
        private Task<OpenIdConnectConfiguration> StartRead()
        {
            var completion = new TaskCompletionSource<OpenIdConnectConfiguration>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            this.read = completion.Task;
            _ = this.ReadAsync(completion);
            return completion.Task;
        }

        // Reads the JWKS and completes the task of the read. The read does
        // not stop when a caller cancels its wait.
        private async Task ReadAsync(TaskCompletionSource<OpenIdConnectConfiguration> completion)
        {
            try
            {
                var jwks = await this.configurationRetriever
                    .GetConfigurationAsync(this.Address, this.documentRetriever, CancellationToken.None)
                    .ConfigureAwait(false);
                lock (this.gate)
                {
                    this.jwks = jwks;
                    this.lastRead = Stopwatch.GetTimestamp();
                    this.read = null;
                }

                completion.SetResult(jwks);
            }
            catch (Exception exception)
            {
                lock (this.gate)
                {
                    this.read = null;
                }

                completion.SetException(exception);
            }
        }

        private bool IsFresh()
        {
            return Stopwatch.GetElapsedTime(this.lastRead) < this.MaxAge;
        }

        private bool InCooldown()
        {
            return this.lastRefresh is long lastRefresh
                && Stopwatch.GetElapsedTime(lastRefresh) < this.Cooldown;
        }
    }
}
