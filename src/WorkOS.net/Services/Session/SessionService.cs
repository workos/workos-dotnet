// @oagen-ignore-file
namespace WorkOS
{
    using System;
    using System.Collections.Generic;
    using System.IdentityModel.Tokens.Jwt;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.IdentityModel.Protocols;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;
    using Microsoft.IdentityModel.Tokens;
    using Newtonsoft.Json;

    /// <summary>Sealed session cookie management, JWT validation, and JWKS helpers.</summary>
    public class SessionService : Service
    {
        private const int SealVersion = 2;
        private const string VersionDelimiter = "~";

        // The ECDSA algorithm that RFC 7518 section 3.4 fixes for each curve,
        // and the size of its signature in bytes. The JWT library does not
        // bind the algorithm of a token to the curve of the key. It reads
        // the curve name `P-512` as P-521. Some runtimes do not bind the
        // key to its `crv` member. This table closes those gaps only. It is
        // not a list of the algorithms that the SDK permits. The SDK has no
        // such list.
        private static readonly Dictionary<string, (string Algorithm, int SignatureSize)> CurveAlgorithms =
            new Dictionary<string, (string Algorithm, int SignatureSize)>(StringComparer.Ordinal)
            {
                [JsonWebKeyECTypes.P256] = (SecurityAlgorithms.EcdsaSha256, 64),
                [JsonWebKeyECTypes.P384] = (SecurityAlgorithms.EcdsaSha384, 96),
                [JsonWebKeyECTypes.P521] = (SecurityAlgorithms.EcdsaSha512, 132),
                [JsonWebKeyECTypes.P512] = (SecurityAlgorithms.EcdsaSha512, 132),
            };

        // A symmetric key type with no key material. It cannot verify a
        // token. The SDK uses it only to ask the JWT library if an algorithm
        // is a symmetric algorithm, for example a MAC.
        private static readonly JsonWebKey SymmetricKeyType = new JsonWebKey
        {
            Kty = JsonWebAlgorithmsKeyTypes.Octet,
            CryptoProviderFactory = new CryptoProviderFactory(),
        };

        // The minimum time between two JWKS reads after the SDK holds keys.
        private static readonly TimeSpan JwksRefreshCooldown = TimeSpan.FromSeconds(30);

        // The age of the JWKS keys after which the SDK reads the JWKS again.
        // Then a key that the JWKS removed stops verifying.
        private static readonly TimeSpan JwksMaxAge = TimeSpan.FromMinutes(5);

        private JwksCache? jwksCache;

        public SessionService(WorkOSClient client)
            : base(client)
        {
        }

        /// <summary>
        /// Optional expected JWT issuer. Defaults to <see langword="null"/>.
        /// Issuer validation is disabled when null or empty. Set a non-empty
        /// value to enable issuer validation.
        /// </summary>
        public string? ValidIssuer { get; set; }

        /// <summary>
        /// Optional expected JWT audience. Defaults to <see langword="null"/>.
        /// Audience validation is disabled when null or empty. Set a non-empty
        /// value to enable audience validation.
        /// </summary>
        public string? ValidAudience { get; set; }

        /// <summary>
        /// Optional restriction of the JWT signature algorithms that the SDK
        /// accepts for an access token. Defaults to <see langword="null"/>.
        /// If the list is null or empty, the SDK has no list of algorithm
        /// names. The key that the WorkOS JWKS publishes for the token then
        /// decides the algorithm. The token verifies if the JWT library
        /// supports its algorithm for that key. If the list has names, the
        /// SDK also rejects each token whose algorithm is not in the list.
        /// The list cannot add an algorithm that the key does not permit. An
        /// unsigned token and a token with a MAC algorithm never verify. Set
        /// the list only if the application must accept fewer algorithms
        /// than WorkOS can use. With a list, the SDK rejects each token after
        /// WorkOS changes to an algorithm that is not in the list.
        /// </summary>
        public IList<string>? ValidAlgorithms { get; set; }

        /// <summary>Get the JWKS URL for the current client.</summary>
        /// <param name="clientId">Optional client ID override.</param>
        /// <returns>The JWKS URL string.</returns>
        public virtual string GetJwksUrl(string? clientId = null)
        {
            var id = clientId ?? this.Client.ClientId;
            if (string.IsNullOrEmpty(id))
            {
                throw new InvalidOperationException("Client ID is required to build JWKS URL.");
            }

            return $"{this.Client.ApiBaseURL}/sso/jwks/{Uri.EscapeDataString(id)}";
        }

        /// <summary>Authenticate a sealed session cookie.</summary>
        /// <param name="sessionData">The sealed session cookie string.</param>
        /// <param name="cookiePassword">The password used to seal the session.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The authentication result.</returns>
        public virtual async Task<SessionAuthResult> AuthenticateAsync(
            string sessionData,
            string cookiePassword,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(sessionData))
            {
                return new SessionAuthResult
                {
                    Authenticated = false,
                    Reason = SessionFailureReason.NoSessionCookieProvided,
                };
            }

            Dictionary<string, object> session;
            try
            {
                session = UnsealData(sessionData, cookiePassword);
            }
            catch (Exception)
            {
                return new SessionAuthResult
                {
                    Authenticated = false,
                    Reason = SessionFailureReason.InvalidSessionCookie,
                };
            }

            if (!session.ContainsKey("access_token") || session["access_token"] == null)
            {
                return new SessionAuthResult
                {
                    Authenticated = false,
                    Reason = SessionFailureReason.InvalidSessionCookie,
                };
            }

            var accessToken = session["access_token"].ToString()!;

            try
            {
                var claims = await this.ValidateJwt(accessToken, cancellationToken);
                return new SessionAuthResult
                {
                    Authenticated = true,
                    SessionId = claims.GetValueOrDefault("sid")?.ToString(),
                    OrganizationId = claims.GetValueOrDefault("org_id")?.ToString(),
                    Role = claims.GetValueOrDefault("role")?.ToString(),
                    AccessToken = accessToken,
                };
            }
            catch (Exception)
            {
                return new SessionAuthResult
                {
                    Authenticated = false,
                    Reason = SessionFailureReason.InvalidJwt,
                };
            }
        }

        /// <summary>Compatibility wrapper for <see cref="AuthenticateAsync"/>.</summary>
        public virtual Task<SessionAuthResult> Authenticate(
            string sessionData,
            string cookiePassword,
            CancellationToken cancellationToken = default)
        {
            return this.AuthenticateAsync(sessionData, cookiePassword, cancellationToken);
        }

        /// <summary>Seal session data from an authentication response.</summary>
        /// <param name="accessToken">The access token.</param>
        /// <param name="refreshToken">The refresh token.</param>
        /// <param name="cookiePassword">The password to seal the session with.</param>
        /// <returns>The sealed session string.</returns>
        public static string SealSessionFromAuthResponse(
            string accessToken,
            string refreshToken,
            string cookiePassword)
        {
            var data = new Dictionary<string, object>
            {
                { "access_token", accessToken },
                { "refresh_token", refreshToken },
            };
            return SealData(data, cookiePassword);
        }

        /// <summary>Seal data using AES-GCM with a password-derived key.</summary>
        /// <param name="data">The data to seal.</param>
        /// <param name="password">The password for key derivation.</param>
        /// <returns>The sealed data string.</returns>
        public static string SealData(Dictionary<string, object> data, string password)
        {
            var json = JsonConvert.SerializeObject(data);
            var plaintext = Encoding.UTF8.GetBytes(json);

            var salt = RandomNumberGenerator.GetBytes(16);
            var key = DeriveKey(password, salt);
            var nonce = RandomNumberGenerator.GetBytes(12);
            var ciphertext = new byte[plaintext.Length];
            var tag = new byte[16];

            using var aes = new AesGcm(key, 16);
            aes.Encrypt(nonce, plaintext, ciphertext, tag);

            // Format: base64(salt + nonce + tag + ciphertext) + ~VERSION
            var combined = new byte[salt.Length + nonce.Length + tag.Length + ciphertext.Length];
            Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
            Buffer.BlockCopy(nonce, 0, combined, salt.Length, nonce.Length);
            Buffer.BlockCopy(tag, 0, combined, salt.Length + nonce.Length, tag.Length);
            Buffer.BlockCopy(ciphertext, 0, combined, salt.Length + nonce.Length + tag.Length, ciphertext.Length);

            return Convert.ToBase64String(combined) + VersionDelimiter + SealVersion;
        }

        /// <summary>Unseal data sealed with <see cref="SealData"/>.</summary>
        /// <param name="sealedData">The sealed data string.</param>
        /// <param name="password">The password used during sealing.</param>
        /// <returns>The unsealed data dictionary.</returns>
        public static Dictionary<string, object> UnsealData(string sealedData, string password)
        {
            var parts = sealedData.Split(new[] { VersionDelimiter }, StringSplitOptions.None);
            if (parts.Length < 2)
            {
                throw new InvalidOperationException("Invalid sealed data format.");
            }

            var combined = Convert.FromBase64String(parts[0]);
            if (combined.Length < 44)
            {
                throw new InvalidOperationException("Sealed data is too short.");
            }

            var salt = new byte[16];
            var nonce = new byte[12];
            var tag = new byte[16];
            var ciphertext = new byte[combined.Length - 44];

            Buffer.BlockCopy(combined, 0, salt, 0, 16);
            Buffer.BlockCopy(combined, 16, nonce, 0, 12);
            Buffer.BlockCopy(combined, 28, tag, 0, 16);
            Buffer.BlockCopy(combined, 44, ciphertext, 0, ciphertext.Length);

            var key = DeriveKey(password, salt);
            var plaintext = new byte[ciphertext.Length];

            using var aes = new AesGcm(key, 16);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);

            var json = Encoding.UTF8.GetString(plaintext);
            return JsonConvert.DeserializeObject<Dictionary<string, object>>(json)!;
        }

        internal void SetJwksCacheForTesting(JwksCache cache)
        {
            this.jwksCache = cache;
        }

        internal JwksCache CreateJwksCache()
        {
            return new JwksCache(
                this.GetJwksUrl(),
                new JwksConfigurationRetriever(),
                new HttpDocumentRetriever(),
                JwksRefreshCooldown,
                JwksMaxAge);
        }

        private static byte[] DeriveKey(string password, byte[] salt)
        {
            using var pbkdf2 = new Rfc2898DeriveBytes(
                password,
                salt,
                100000,
                HashAlgorithmName.SHA256);
            return pbkdf2.GetBytes(32); // 256-bit key for AES-256
        }

        // The key decides the algorithm. The JWT library tells the SDK if it
        // supports the algorithm for the type of the key. The SDK has no
        // list of algorithm names for that decision. The SDK does three
        // checks itself because the JWT library does not do them. If the key
        // has a `use` member, it must be `sig`. If the key has an `alg`
        // member, it must be the algorithm of the token. An EC key on a
        // curve of RFC 7518 permits only the ECDSA algorithm of that curve.
        private static bool IsKeyForAlgorithm(JsonWebKey key, string algorithm)
        {
            if ((key.Use != null && key.Use != JsonWebKeyUseNames.Sig)
                || (key.Alg != null && key.Alg != algorithm))
            {
                return false;
            }

            if (TryGetCurve(key, out var curve) && curve.Algorithm != algorithm)
            {
                return false;
            }

            return key.IsSupportedAlgorithm(algorithm);
        }

        // Gets the row of the curve table for an EC key on a curve of RFC
        // 7518.
        private static bool TryGetCurve(JsonWebKey key, out (string Algorithm, int SignatureSize) curve)
        {
            curve = default;
            return key.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve
                && key.Crv != null
                && CurveAlgorithms.TryGetValue(key.Crv, out curve);
        }

        private static List<JsonWebKey> FindKeys(OpenIdConnectConfiguration config, string keyId)
        {
            return config.SigningKeys.OfType<JsonWebKey>().Where(key => key.Kid == keyId).ToList();
        }

        // Gets the key that a token names. The key must have the key ID of
        // the token, and the key must permit the algorithm of the token.
        private async Task<JsonWebKey> GetKeyAsync(string keyId, string algorithm, CancellationToken cancellationToken)
        {
            this.jwksCache ??= this.CreateJwksCache();

            // The cache reads the JWKS again if it has no key with this key
            // ID, for example after a key rotation, or if its keys are older
            // than the maximum age. The call waits for the read when it
            // needs the key. Thus the first token that names a new key
            // authenticates.
            var jwks = await this.jwksCache.GetAsync(keyId, cancellationToken);
            return FindKeys(jwks, keyId).FirstOrDefault(key => IsKeyForAlgorithm(key, algorithm))
                ?? throw new SecurityTokenSignatureKeyNotFoundException("The JWKS has no key for the token.");
        }

        private async Task<Dictionary<string, object>> ValidateJwt(string token, CancellationToken cancellationToken)
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(token);

            // A `crit` header names extensions that the recipient must
            // understand (RFC 7515 section 4.1.11). The SDK implements no
            // extension, and the JWT library does not examine this header.
            if (jwt.Header.ContainsKey("crit"))
            {
                throw new SecurityTokenValidationException("The token has a critical header.");
            }

            // Issuer and audience validation are opt-in via ValidIssuer /
            // ValidAudience. The canonical WorkOS `iss` and `aud` claim
            // values are not documented across SDKs (workos-node validates
            // only sig+alg+exp; Ruby/Python skip `aud`), so hard-coding a
            // default would risk rejecting every legitimate token on
            // upgrade. Signature + algorithm + lifetime are enforced
            // unconditionally; callers can layer on iss/aud once the
            // canonical strings for their deployment are confirmed.
            var restriction = this.ValidAlgorithms is { Count: > 0 }
                ? this.ValidAlgorithms
                : null;

            // The token header names one algorithm and one key of the JWKS.
            // It cannot supply a key. The SDK has no list of algorithm
            // names. The key that the JWKS publishes decides the algorithm.
            // The caller can set a restriction. The SDK rejects three types
            // of token before it reads the JWKS. The first type has an
            // algorithm that the restriction does not permit. The second
            // type has no signature. The third type has a symmetric
            // algorithm, for example a MAC. No key that the SDK uses can
            // verify the second type or the third type.
            if (!jwt.Header.TryGetValue(JwtHeaderParameterNames.Alg, out var alg)
                || alg is not string algorithm
                || (restriction != null && !restriction.Contains(algorithm, StringComparer.Ordinal))
                || string.IsNullOrEmpty(jwt.RawSignature)
                || SymmetricKeyType.IsSupportedAlgorithm(algorithm))
            {
                throw new SecurityTokenInvalidAlgorithmException("The token has no signature, or the SDK does not permit its algorithm.");
            }

            if (!jwt.Header.TryGetValue(JwtHeaderParameterNames.Kid, out var kid)
                || kid is not string keyId
                || keyId.Length == 0)
            {
                throw new SecurityTokenSignatureKeyNotFoundException("The token does not name a signing key.");
            }

            var key = await this.GetKeyAsync(keyId, algorithm, cancellationToken);

            // The signature of an ECDSA token is `r || s` with the size that
            // the curve of the key fixes. The SDK checks that size, because
            // the JWT library does not do it on each runtime. Some runtimes,
            // for example the runtime on macOS, take the curve from the size
            // of the point, and not from the `crv` member. Such a runtime
            // verifies a signature of a different curve for an entry whose
            // `crv` member is incorrect.
            if (TryGetCurve(key, out var curve)
                && Base64UrlEncoder.DecodeBytes(jwt.RawSignature).Length != curve.SignatureSize)
            {
                throw new SecurityTokenInvalidSignatureException("The ECDSA signature does not have the correct size.");
            }

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = !string.IsNullOrEmpty(this.ValidIssuer),
                ValidIssuer = this.ValidIssuer,
                ValidateAudience = !string.IsNullOrEmpty(this.ValidAudience),
                ValidAudience = this.ValidAudience,
                ValidateLifetime = true,

                // With no restriction, the handler gets no list of names. It
                // then asks the key if the key supports the algorithm.
                ValidAlgorithms = restriction,

                // The handler verifies with the selected key only.
                IssuerSigningKey = key,
                TryAllIssuerSigningKeys = false,
            };

            handler.ValidateToken(token, validationParameters, out _);

            if (!IsUserAccessToken(jwt.Payload))
            {
                throw new SecurityTokenValidationException("Token is not a user access token.");
            }

            var claims = new Dictionary<string, object>();
            foreach (var claim in jwt.Claims)
            {
                claims[claim.Type] = claim.Value;
            }

            return claims;
        }

        // Other token types signed by the same environment key (agent and
        // widget tokens) must not authenticate a session cookie.
        private static bool IsUserAccessToken(JwtPayload payload)
        {
            payload.TryGetValue("sid", out var sid);
            payload.TryGetValue("auth_time", out var authTime);
            payload.TryGetValue("sub_profile", out var subProfile);
            return sid is string
                && authTime is int or long or double or decimal
                && (subProfile == null || subProfile is "user")
                && !payload.ContainsKey("sub_type");
        }
    }
}
