// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.IdentityModel.Protocols;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;
    using Microsoft.IdentityModel.Tokens;

    /// <summary>
    /// Retrieves an <see cref="OpenIdConnectConfiguration"/> from a raw JWKS
    /// endpoint (one that returns <c>{ "keys": [...] }</c> directly) rather than
    /// from an OIDC discovery document.
    /// </summary>
    /// <remarks>
    /// The retriever keeps each RSA key and each EC key as a
    /// <see cref="JsonWebKey"/>. Then <see cref="SessionService"/> can examine
    /// the <c>kty</c>, <c>crv</c>, <c>alg</c>, and <c>use</c> members of the
    /// key that a token names. The retriever skips each key of a different
    /// type. It also skips each entry that is not a valid JWK, for example
    /// an entry with a member of an incorrect JSON type. As a result, such an
    /// entry does not stop verification with the other keys. The JWT library
    /// does not keep a signature verifier for the keys of this retriever. It
    /// makes a new verifier for each token.
    /// </remarks>
    internal sealed class JwksConfigurationRetriever : IConfigurationRetriever<OpenIdConnectConfiguration>
    {
        // The JWT library can keep a verifier for a key for the life of the
        // process. It identifies that verifier by the `n` and `e` members of
        // an RSA key. It builds the verifier from the `x5c` certificate if
        // the key has one. Thus a verifier of a replaced key can stay after
        // the JWKS corrects the certificate. With this factory, the library
        // makes a new verifier for each token from the key that the SDK
        // holds.
        private static readonly CryptoProviderFactory UncachedProviders = new CryptoProviderFactory
        {
            CacheSignatureProviders = false,
        };

        /// <inheritdoc/>
        public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
            string address,
            IDocumentRetriever retriever,
            CancellationToken cancel)
        {
            var jwksJson = await retriever.GetDocumentAsync(address, cancel).ConfigureAwait(false);
            var config = new OpenIdConnectConfiguration();
            using var jwks = JsonDocument.Parse(jwksJson);
            if (jwks.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("The JWKS is not a JSON object.");
            }

            if (!jwks.RootElement.TryGetProperty("keys", out var entries))
            {
                return config;
            }

            if (entries.ValueKind != JsonValueKind.Array)
            {
                throw new ArgumentException("The keys member of the JWKS is not an array.");
            }

            foreach (var entry in entries.EnumerateArray())
            {
                var key = ParseKey(entry);
                if (key != null
                    && (key.Kty == JsonWebAlgorithmsKeyTypes.RSA || key.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve))
                {
                    key.CryptoProviderFactory = UncachedProviders;
                    config.SigningKeys.Add(key);
                }
            }

            return config;
        }

        // Gives null for an entry that is not a valid JWK.
        private static JsonWebKey? ParseKey(JsonElement entry)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            try
            {
                return new JsonWebKey(entry.GetRawText());
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
