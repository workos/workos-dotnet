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

        // The signature algorithms that the SDK accepts when ValidAlgorithms is
        // not set. The token header and the JWKS cannot add to this list.
        private static readonly IList<string> DefaultAlgorithms = Array.AsReadOnly(new[]
        {
            SecurityAlgorithms.RsaSha256,
            SecurityAlgorithms.EcdsaSha256,
        });

        // The RSA algorithms. Each one verifies only with an RSA key.
        private static readonly HashSet<string> RsaAlgorithms = new HashSet<string>(StringComparer.Ordinal)
        {
            SecurityAlgorithms.RsaSha256,
            SecurityAlgorithms.RsaSha384,
            SecurityAlgorithms.RsaSha512,
            SecurityAlgorithms.RsaSsaPssSha256,
            SecurityAlgorithms.RsaSsaPssSha384,
            SecurityAlgorithms.RsaSsaPssSha512,
        };

        // The ECDSA algorithms. Each one verifies only with an EC key on its
        // curve. Its signature is `r || s` and has a fixed size in bytes
        // (RFC 7518 section 3.4).
        private static readonly Dictionary<string, (string Curve, int SignatureSize)> EcdsaAlgorithms =
            new Dictionary<string, (string Curve, int SignatureSize)>(StringComparer.Ordinal)
            {
                [SecurityAlgorithms.EcdsaSha256] = (JsonWebKeyECTypes.P256, 64),
                [SecurityAlgorithms.EcdsaSha384] = (JsonWebKeyECTypes.P384, 96),
                [SecurityAlgorithms.EcdsaSha512] = (JsonWebKeyECTypes.P521, 132),
            };

        // The minimum time between two JWKS reads that an unknown key ID starts.
        private static readonly TimeSpan JwksRefreshInterval = TimeSpan.FromSeconds(30);

        private ConfigurationManager<OpenIdConnectConfiguration>? jwksManager;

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
        /// Optional override for the JWT signing algorithms accepted during
        /// access-token validation. Defaults to <c>RS256</c> and <c>ES256</c>.
        /// An RSA algorithm verifies only with an RSA key. An ECDSA algorithm
        /// verifies only with an EC key on the curve of that algorithm. The
        /// SDK rejects all other algorithms, for example the HMAC algorithms.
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

        internal void SetJwksManagerForTesting(ConfigurationManager<OpenIdConnectConfiguration> manager)
        {
            this.jwksManager = manager;
        }

        internal ConfigurationManager<OpenIdConnectConfiguration> CreateJwksManager()
        {
            return new ConfigurationManager<OpenIdConnectConfiguration>(
                this.GetJwksUrl(),
                new JwksConfigurationRetriever(),
                new HttpDocumentRetriever())
            {
                RefreshInterval = JwksRefreshInterval,
            };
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

        // Binds an algorithm to the keys that it can use. The `kty` of the key
        // (and the `crv` for ECDSA) must be the one that the algorithm
        // requires. If the key has an `alg` member, it must be the algorithm
        // of the token. If the key has a `use` member, it must be `sig`. The
        // SDK does these checks itself because the JWT library does not do
        // all of them.
        private static bool IsKeyForAlgorithm(JsonWebKey key, string algorithm)
        {
            if ((key.Use != null && key.Use != JsonWebKeyUseNames.Sig)
                || (key.Alg != null && key.Alg != algorithm))
            {
                return false;
            }

            if (EcdsaAlgorithms.TryGetValue(algorithm, out var ecdsa))
            {
                return key.Kty == JsonWebAlgorithmsKeyTypes.EllipticCurve && key.Crv == ecdsa.Curve;
            }

            return RsaAlgorithms.Contains(algorithm) && key.Kty == JsonWebAlgorithmsKeyTypes.RSA;
        }

        private static List<JsonWebKey> FindKeys(OpenIdConnectConfiguration config, string keyId)
        {
            return config.SigningKeys.OfType<JsonWebKey>().Where(key => key.Kid == keyId).ToList();
        }

        // Gets the key that a token names. The key must have the key ID of
        // the token, and the algorithm of the token must be able to use it.
        private async Task<JsonWebKey> GetKeyAsync(string keyId, string algorithm, CancellationToken cancellationToken)
        {
            this.jwksManager ??= this.CreateJwksManager();
            var config = await this.jwksManager.GetConfigurationAsync(cancellationToken);
            var keys = FindKeys(config, keyId);
            if (keys.Count == 0)
            {
                // The JWKS that the SDK holds does not have the key that the
                // token names. This occurs after a key rotation. Ask the
                // manager for a new JWKS read. The manager starts no more
                // than one such read in each refresh interval, and it keeps
                // its keys if the read fails. By default the read is a
                // background task. Then a subsequent call gets the new keys.
                this.jwksManager.RequestRefresh();
                config = await this.jwksManager.GetConfigurationAsync(cancellationToken);
                keys = FindKeys(config, keyId);
            }

            return keys.FirstOrDefault(key => IsKeyForAlgorithm(key, algorithm))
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
            var effectiveAlgorithms = this.ValidAlgorithms is { Count: > 0 }
                ? this.ValidAlgorithms
                : DefaultAlgorithms;

            // The token header selects one algorithm from the allow-list and
            // one key from the JWKS by its key ID. It cannot supply an
            // algorithm or a key.
            if (!jwt.Header.TryGetValue(JwtHeaderParameterNames.Alg, out var alg)
                || alg is not string algorithm
                || !effectiveAlgorithms.Contains(algorithm, StringComparer.Ordinal))
            {
                throw new SecurityTokenInvalidAlgorithmException("The token algorithm is not in the allow-list.");
            }

            if (!jwt.Header.TryGetValue(JwtHeaderParameterNames.Kid, out var kid)
                || kid is not string keyId
                || keyId.Length == 0)
            {
                throw new SecurityTokenSignatureKeyNotFoundException("The token does not name a signing key.");
            }

            var key = await this.GetKeyAsync(keyId, algorithm, cancellationToken);

            if (EcdsaAlgorithms.TryGetValue(algorithm, out var ecdsa)
                && Base64UrlEncoder.DecodeBytes(jwt.RawSignature).Length != ecdsa.SignatureSize)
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
                ValidAlgorithms = effectiveAlgorithms,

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
