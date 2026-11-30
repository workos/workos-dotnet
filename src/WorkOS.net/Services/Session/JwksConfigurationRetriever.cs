// @oagen-ignore-file
namespace WorkOS
{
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
    /// type. As a result, a new key type in the JWKS does not stop
    /// verification with the other keys. The JWT library does not keep a
    /// signature verifier for the keys of this retriever. It makes a new
    /// verifier for each token.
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
            var jwks = new JsonWebKeySet(jwksJson);
            var config = new OpenIdConnectConfiguration();
            foreach (var key in jwks.Keys)
            {
                if (key.Kty == JsonWebAlgorithmsKeyTypes.RSA || key.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve)
                {
                    key.CryptoProviderFactory = UncachedProviders;
                    config.SigningKeys.Add(key);
                }
            }

            return config;
        }
    }
}
