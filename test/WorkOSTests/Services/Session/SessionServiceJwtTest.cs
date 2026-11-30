// @oagen-ignore-file
namespace WorkOSTests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Security.Cryptography.X509Certificates;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.IdentityModel.Protocols;
    using Microsoft.IdentityModel.Protocols.OpenIdConnect;
    using Microsoft.IdentityModel.Tokens;
    using WorkOS;
    using Xunit;

    /// <summary>
    /// Tests for the signature algorithms and the JWKS keys that
    /// <see cref="SessionService.AuthenticateAsync"/> accepts. The tests
    /// make all private keys at test time. Each token that the SDK rejects
    /// must give <see cref="SessionFailureReason.InvalidJwt"/> and no
    /// exception.
    /// </summary>
    public class SessionServiceJwtTest
    {
        private const string CookiePassword = "test-password-at-least-32-chars!";
        private const string ClientId = "client_01TESTCLIENT";
        private const string JwksUrl = "https://api.workos.com/sso/jwks/" + ClientId;
        private const string RsaKid = "rsa-1";
        private const string EcKid = "ec-1";
        private const string P384Kid = "p384-1";

        private static readonly RSA Rsa = RSA.Create(2048);
        private static readonly RSA OtherRsa = RSA.Create(2048);
        private static readonly ECDsa Ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private static readonly ECDsa OtherEc = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private static readonly ECDsa P384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        private static readonly ConcurrentDictionary<AsymmetricAlgorithm, byte[]> Certificates =
            new ConcurrentDictionary<AsymmetricAlgorithm, byte[]>();

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_SingleKeyJwks_ReturnsAuthenticated(string algorithm)
        {
            var token = CreateToken(algorithm);

            var result = await AuthenticateAsync(token, algorithm == "RS256" ? RsaJwk() : EcJwk());

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
            Assert.Equal("session_01TEST", result.SessionId);
            Assert.Equal("org_01TEST", result.OrganizationId);
            Assert.Equal("admin", result.Role);
            Assert.Equal(token, result.AccessToken);
        }

        [Theory]
        [InlineData("RS256", true)]
        [InlineData("RS256", false)]
        [InlineData("ES256", true)]
        [InlineData("ES256", false)]
        public async Task AuthenticateAsync_MixedJwks_ReturnsAuthenticated(string algorithm, bool rsaFirst)
        {
            var keys = rsaFirst
                ? new[] { RsaJwk(), EcJwk() }
                : new[] { EcJwk(), RsaJwk() };

            var result = await AuthenticateAsync(CreateToken(algorithm), keys);

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_JwksWithUnknownKeyTypes_ReturnsAuthenticated(string algorithm)
        {
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                OkpJwk(),
                AkpJwk(),
                FutureJwk(),
                RsaJwk(),
                EcJwk());

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Theory]
        [InlineData("RS256", "x5c,x5t#S256")]
        [InlineData("ES256", "x5c,x5t#S256")]
        [InlineData("RS256", "alg")]
        [InlineData("ES256", "alg")]
        [InlineData("RS256", "use")]
        [InlineData("ES256", "use")]
        [InlineData("RS256", "alg,use,x5c,x5t#S256")]
        [InlineData("ES256", "alg,use,x5c,x5t#S256")]
        public async Task AuthenticateAsync_JwkWithoutOptionalMembers_ReturnsAuthenticated(string algorithm, string absent)
        {
            var members = absent.Split(',');

            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                Without(RsaJwk(), members),
                Without(EcJwk(), members));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Theory]
        [InlineData("RS256", EcKid, "RS256")]
        [InlineData("RS256", EcKid, "ES256")]
        [InlineData("ES256", RsaKid, "ES256")]
        [InlineData("ES256", RsaKid, "RS256")]
        public async Task AuthenticateAsync_AlgorithmThatDoesNotMatchKeyType_ReturnsInvalidJwt(
            string headerAlgorithm,
            string kid,
            string signatureAlgorithm)
        {
            var token = CreateToken(headerAlgorithm, kid, Signer(signatureAlgorithm));

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData(RsaKid, false)]
        [InlineData(RsaKid, true)]
        [InlineData(EcKid, false)]
        [InlineData(EcKid, true)]
        public async Task AuthenticateAsync_Hs256TokenSignedWithPublicKey_ReturnsInvalidJwt(string kid, bool pem)
        {
            var result = await AuthenticateAsync(CreateHs256Token(kid, pem), RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("none")]
        [InlineData("None")]
        [InlineData("NONE")]
        public async Task AuthenticateAsync_UnsignedToken_ReturnsInvalidJwt(string algorithm)
        {
            var token = CreateToken(algorithm, RsaKid, input => Array.Empty<byte>());

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("rs256", "RS256")]
        [InlineData("Rs256", "RS256")]
        [InlineData("es256", "ES256")]
        [InlineData("RS384", "RS384")]
        [InlineData("RS512", "RS512")]
        [InlineData("PS256", "PS256")]
        [InlineData("ES384", "ES384")]
        public async Task AuthenticateAsync_AlgorithmNotInDefaultList_ReturnsInvalidJwt(
            string headerAlgorithm,
            string signatureAlgorithm)
        {
            var kid = signatureAlgorithm switch
            {
                "ES256" => EcKid,
                "ES384" => P384Kid,
                _ => RsaKid,
            };
            var token = CreateToken(headerAlgorithm, kid, Signer(signatureAlgorithm));

            // The keys have no `alg` member. Thus only the allow-list can
            // reject the token.
            var result = await AuthenticateAsync(
                token,
                Without(RsaJwk(), "alg"),
                Without(EcJwk(), "alg"),
                Without(P384Jwk(), "alg"));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task AuthenticateAsync_Es256TokenThatNamesP384Key_ReturnsInvalidJwt(bool keyHasAlg)
        {
            var p384Jwk = keyHasAlg ? P384Jwk() : Without(P384Jwk(), "alg");
            var token = CreateToken(
                "ES256",
                P384Kid,
                input => P384.SignData(input, HashAlgorithmName.SHA256));

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk(), p384Jwk);

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_UnknownKid_ReturnsInvalidJwt(string algorithm)
        {
            var token = CreateToken(algorithm, "unknown-1", Signer(algorithm));

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256", "absent")]
        [InlineData("ES256", "absent")]
        [InlineData("RS256", "empty")]
        [InlineData("RS256", "number")]
        public async Task AuthenticateAsync_TokenWithoutUsableKid_ReturnsInvalidJwt(string algorithm, string kidForm)
        {
            var token = CreateToken(
                algorithm,
                kid: null,
                Signer(algorithm),
                header =>
                {
                    if (kidForm == "empty")
                    {
                        header["kid"] = string.Empty;
                    }
                    else if (kidForm == "number")
                    {
                        header["kid"] = 1;
                    }
                });

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_KidThatNamesDifferentKey_ReturnsInvalidJwt(string algorithm)
        {
            // The key that signed the token is in the JWKS, but the `kid` of
            // the token names a different key of the same type.
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                RsaJwk(OtherRsa, RsaKid),
                RsaJwk(Rsa, "rsa-2"),
                EcJwk(OtherEc, EcKid),
                EcJwk(Ec, "ec-2"));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256", true)]
        [InlineData("RS256", false)]
        [InlineData("ES256", true)]
        [InlineData("ES256", false)]
        public async Task AuthenticateAsync_KidSharedByRsaAndEcKeys_SelectsKeyForAlgorithm(string algorithm, bool rsaFirst)
        {
            var keys = rsaFirst
                ? new[] { RsaJwk(Rsa, "shared-1"), EcJwk(Ec, "shared-1") }
                : new[] { EcJwk(Ec, "shared-1"), RsaJwk(Rsa, "shared-1") };
            var token = CreateToken(algorithm, "shared-1", Signer(algorithm));

            var result = await AuthenticateAsync(token, keys);

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Fact]
        public async Task AuthenticateAsync_TamperedEs256Signature_ReturnsInvalidJwt()
        {
            var token = CreateToken("ES256", EcKid, input =>
            {
                var signature = Signer("ES256")(input);
                signature[signature.Length - 1] ^= 0x01;
                return signature;
            });

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData(63)]
        [InlineData(65)]
        public async Task AuthenticateAsync_Es256SignatureWithIncorrectSize_ReturnsInvalidJwt(int size)
        {
            var token = CreateToken("ES256", EcKid, input =>
            {
                var signature = Signer("ES256")(input);
                Assert.Equal(64, signature.Length);
                Array.Resize(ref signature, size);
                return signature;
            });

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Fact]
        public async Task AuthenticateAsync_Es256SignatureInDerForm_ReturnsInvalidJwt()
        {
            var token = CreateToken(
                "ES256",
                EcKid,
                input => Ec.SignData(input, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence));

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256", "alg", "PS256")]
        [InlineData("RS256", "alg", "ES256")]
        [InlineData("RS256", "alg", "rs256")]
        [InlineData("ES256", "alg", "ES384")]
        [InlineData("ES256", "alg", "RS256")]
        [InlineData("RS256", "use", "enc")]
        [InlineData("ES256", "use", "enc")]
        public async Task AuthenticateAsync_JwkMemberThatDoesNotPermitToken_ReturnsInvalidJwt(
            string algorithm,
            string member,
            string value)
        {
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                With(RsaJwk(), member, value),
                With(EcJwk(), member, value));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_TokenWithCritHeader_ReturnsInvalidJwt(string algorithm)
        {
            var token = CreateToken(
                algorithm,
                algorithm == "RS256" ? RsaKid : EcKid,
                Signer(algorithm),
                header =>
                {
                    header["crit"] = new[] { "urn:example:extension" };
                    header["urn:example:extension"] = true;
                });

            var result = await AuthenticateAsync(token, RsaJwk(), EcJwk());

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("missing-y")]
        [InlineData("short-x")]
        [InlineData("not-on-curve")]
        public async Task AuthenticateAsync_MalformedEcKey_StopsOnlyTokensThatNameIt(string defect)
        {
            var point = Ec.ExportParameters(false).Q;
            var malformed = defect switch
            {
                "missing-y" => Without(EcJwk(), "y"),
                "short-x" => With(EcJwk(), "x", Base64UrlEncoder.Encode(point.X.Skip(1).ToArray())),
                _ => With(EcJwk(), "y", Base64UrlEncoder.Encode(point.Y.Select((b, i) => i == 31 ? (byte)(b ^ 0x01) : b).ToArray())),
            };

            var rs256 = await AuthenticateAsync(CreateToken("RS256"), malformed, RsaJwk());
            var es256 = await AuthenticateAsync(CreateToken("ES256"), malformed, RsaJwk());

            Assert.True(rs256.Authenticated);
            AssertInvalidJwt(es256);
        }

        [Theory]
        [InlineData("ES384", true)]
        [InlineData("ES256", false)]
        [InlineData("RS256", false)]
        public async Task AuthenticateAsync_ValidAlgorithms_ReplacesDefaultList(string algorithm, bool expectedAuthenticated)
        {
            var session = CreateSession(new JwksDocument(Jwks(RsaJwk(), EcJwk(), P384Jwk())));
            session.ValidAlgorithms = new[] { "ES384" };

            var result = await AuthenticateAsync(session, CreateToken(algorithm));

            Assert.Equal(expectedAuthenticated, result.Authenticated);
            Assert.Equal(expectedAuthenticated ? null : SessionFailureReason.InvalidJwt, result.Reason);
        }

        [Fact]
        public async Task AuthenticateAsync_ValidAlgorithmsWithHs256_DoesNotVerifyWithPublicKey()
        {
            var session = CreateSession(new JwksDocument(Jwks(Without(RsaJwk(), "alg"), EcJwk())));
            session.ValidAlgorithms = new[] { "RS256", "HS256" };

            var result = await AuthenticateAsync(session, CreateHs256Token(RsaKid, pem: false));

            AssertInvalidJwt(result);
        }

        [Fact]
        public async Task AuthenticateAsync_UnknownKid_ReadsJwksAgain()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document);

            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            Assert.Equal(1, document.Reads);

            // A key rotation adds a key to the JWKS. The manager reads the
            // JWKS again in a background task. Then a subsequent call
            // authenticates the token.
            document.Json = Jwks(RsaJwk(), EcJwk());
            var result = await AuthenticateUntilAsync(session, CreateToken("ES256"));

            Assert.True(result.Authenticated);
            Assert.Equal(2, document.Reads);

            // A second unknown `kid` in the refresh interval starts no read.
            var unknown = CreateToken("RS256", "unknown-1", Signer("RS256"));
            AssertInvalidJwt(await AuthenticateAsync(session, unknown));
            await Task.Delay(250);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_KnownKidWithInvalidSignature_DoesNotReadJwksAgain()
        {
            var document = new JwksDocument(Jwks(RsaJwk(OtherRsa, RsaKid), EcJwk()));
            var session = CreateSession(document);

            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("RS256")));
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256", RsaKid, Signer("ES256"))));
            await Task.Delay(250);

            Assert.Equal(1, document.Reads);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task AuthenticateAsync_CertificateOfReplacedKey_StopsWhenJwksCorrectsIt(bool correctedKeyHasCertificate)
        {
            // New keys for this test only. The JWT library can keep a
            // verifier for a key for the life of the process.
            using var replaced = RSA.Create(2048);
            using var current = RSA.Create(2048);
            string Token(RSA key) => CreateToken(
                "RS256",
                RsaKid,
                input => key.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

            // The entry has the `n` and `e` of the current key, but the
            // certificate of the replaced key. The JWT library builds the
            // verifier for the entry from the certificate.
            var document = new JwksDocument(Jwks(WithCertificate(replaced, RsaJwk(current))));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, Token(replaced))).Authenticated);

            // The JWKS corrects the entry. An unknown `kid` starts a JWKS
            // read.
            document.Json = Jwks(correctedKeyHasCertificate
                ? RsaJwk(current)
                : Without(RsaJwk(current), "x5c", "x5t#S256"));
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("RS256", "unknown-1", Signer("RS256"))));

            Assert.True((await AuthenticateUntilAsync(session, Token(current))).Authenticated);
            Assert.Equal(2, document.Reads);
            AssertInvalidJwt(await AuthenticateAsync(session, Token(replaced)));
        }

        [Fact]
        public void CreateJwksManager_LimitsJwksReadsForUnknownKid()
        {
            var client = new WorkOSClient(new WorkOSOptions
            {
                ApiKey = "sk_test",
                ClientId = ClientId,
            });

            var manager = client.Session.CreateJwksManager();

            Assert.Equal(JwksUrl, manager.MetadataAddress);
            Assert.Equal(TimeSpan.FromSeconds(30), manager.RefreshInterval);
        }

        [Fact]
        public async Task JwksConfigurationRetriever_KeepsRsaAndEcKeysOnly()
        {
            var document = new JwksDocument(Jwks(OkpJwk(), RsaJwk(), AkpJwk(), EcJwk(), FutureJwk(), P384Jwk()));

            var config = await new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                document,
                CancellationToken.None);

            Assert.Equal(new[] { RsaKid, EcKid, P384Kid }, config.SigningKeys.Select(key => key.KeyId));
            Assert.All(config.SigningKeys, key => Assert.IsType<JsonWebKey>(key));
        }

        private static void AssertInvalidJwt(SessionAuthResult result)
        {
            Assert.False(result.Authenticated);
            Assert.Equal(SessionFailureReason.InvalidJwt, result.Reason);
            Assert.Null(result.SessionId);
            Assert.Null(result.AccessToken);
        }

        private static SessionService CreateSession(IDocumentRetriever document)
        {
            var client = new WorkOSClient(new WorkOSOptions
            {
                ApiKey = "sk_test",
                ClientId = ClientId,
            });
            var session = client.Session;
            session.SetJwksManagerForTesting(new ConfigurationManager<OpenIdConnectConfiguration>(
                JwksUrl,
                new JwksConfigurationRetriever(),
                document));
            return session;
        }

        private static Task<SessionAuthResult> AuthenticateAsync(string token, params Dictionary<string, object>[] keys)
        {
            return AuthenticateAsync(CreateSession(new JwksDocument(Jwks(keys))), token);
        }

        private static Task<SessionAuthResult> AuthenticateAsync(SessionService session, string token)
        {
            var sealedSession = SessionService.SealSessionFromAuthResponse(
                token,
                "refresh_token_value",
                CookiePassword);
            return session.AuthenticateAsync(sealedSession, CookiePassword);
        }

        // Authenticates again until the SDK accepts the token, for a maximum
        // of 10 seconds. The JWKS read after an unknown `kid` is a
        // background task of the configuration manager.
        private static async Task<SessionAuthResult> AuthenticateUntilAsync(SessionService session, string token)
        {
            var clock = Stopwatch.StartNew();
            var result = await AuthenticateAsync(session, token);
            while (!result.Authenticated && clock.Elapsed < TimeSpan.FromSeconds(10))
            {
                await Task.Delay(20);
                result = await AuthenticateAsync(session, token);
            }

            return result;
        }

        private static string Jwks(params Dictionary<string, object>[] keys)
        {
            return JsonSerializer.Serialize(new { keys });
        }

        // An RSA key with all the members that the WorkOS JWKS has.
        private static Dictionary<string, object> RsaJwk(RSA key = null, string kid = RsaKid)
        {
            key ??= Rsa;
            var parameters = key.ExportParameters(false);
            return WithCertificate(key, new Dictionary<string, object>
            {
                ["kty"] = "RSA",
                ["kid"] = kid,
                ["use"] = "sig",
                ["alg"] = "RS256",
                ["n"] = Base64UrlEncoder.Encode(parameters.Modulus),
                ["e"] = Base64UrlEncoder.Encode(parameters.Exponent),
            });
        }

        private static Dictionary<string, object> EcJwk(ECDsa key = null, string kid = EcKid)
        {
            return EcJwk(key ?? Ec, kid, "P-256", "ES256");
        }

        private static Dictionary<string, object> P384Jwk()
        {
            return EcJwk(P384, P384Kid, "P-384", "ES384");
        }

        private static Dictionary<string, object> EcJwk(ECDsa key, string kid, string curve, string algorithm)
        {
            var point = key.ExportParameters(false).Q;
            return WithCertificate(key, new Dictionary<string, object>
            {
                ["kty"] = "EC",
                ["kid"] = kid,
                ["use"] = "sig",
                ["alg"] = algorithm,
                ["crv"] = curve,
                ["x"] = Base64UrlEncoder.Encode(point.X),
                ["y"] = Base64UrlEncoder.Encode(point.Y),
            });
        }

        // Adds the `x5c` and `x5t#S256` members: a certificate of the key
        // that the key signs.
        private static Dictionary<string, object> WithCertificate(AsymmetricAlgorithm key, Dictionary<string, object> jwk)
        {
            var certificate = Certificates.GetOrAdd(key, CreateCertificate);
            jwk["x5c"] = new[] { Convert.ToBase64String(certificate) };
            jwk["x5t#S256"] = Base64UrlEncoder.Encode(SHA256.HashData(certificate));
            return jwk;
        }

        private static byte[] CreateCertificate(AsymmetricAlgorithm key)
        {
            var name = new X500DistinguishedName("CN=session-test");
            var request = key is RSA rsa
                ? new CertificateRequest(name, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                : new CertificateRequest(name, (ECDsa)key, HashAlgorithmName.SHA256);
            var generator = key is RSA rsaKey
                ? X509SignatureGenerator.CreateForRSA(rsaKey, RSASignaturePadding.Pkcs1)
                : X509SignatureGenerator.CreateForECDsa((ECDsa)key);
            var now = DateTimeOffset.UtcNow;
            using var certificate = request.Create(name, generator, now.AddDays(-1), now.AddDays(1), new byte[] { 1 });
            return certificate.RawData;
        }

        // The Ed25519 public key of RFC 8037 appendix A.2.
        private static Dictionary<string, object> OkpJwk()
        {
            return new Dictionary<string, object>
            {
                ["kty"] = "OKP",
                ["kid"] = "okp-1",
                ["use"] = "sig",
                ["alg"] = "EdDSA",
                ["crv"] = "Ed25519",
                ["x"] = "11qYAYKxCrfVS_7TyWQHOg7hcvPapiMlrwIaaPcHURo",
            };
        }

        // An ML-DSA-44 key (RFC 9964). The public key has 1312 bytes. The
        // bytes here are not a key that a signer holds.
        private static Dictionary<string, object> AkpJwk()
        {
            return new Dictionary<string, object>
            {
                ["kty"] = "AKP",
                ["kid"] = "akp-1",
                ["use"] = "sig",
                ["alg"] = "ML-DSA-44",
                ["pub"] = Base64UrlEncoder.Encode(Enumerable.Range(0, 1312).Select(i => (byte)i).ToArray()),
            };
        }

        private static Dictionary<string, object> FutureJwk()
        {
            return new Dictionary<string, object>
            {
                ["kty"] = "FUTURE",
                ["kid"] = "future-1",
                ["use"] = "sig",
                ["alg"] = "FUTURE-1",
                ["material"] = "AAECAwQFBgc",
            };
        }

        private static Dictionary<string, object> Without(Dictionary<string, object> jwk, params string[] members)
        {
            foreach (var member in members)
            {
                jwk.Remove(member);
            }

            return jwk;
        }

        private static Dictionary<string, object> With(Dictionary<string, object> jwk, string member, object value)
        {
            jwk[member] = value;
            return jwk;
        }

        private static Func<byte[], byte[]> Signer(string algorithm)
        {
            return algorithm switch
            {
                "RS256" => input => Rsa.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
                "RS384" => input => Rsa.SignData(input, HashAlgorithmName.SHA384, RSASignaturePadding.Pkcs1),
                "RS512" => input => Rsa.SignData(input, HashAlgorithmName.SHA512, RSASignaturePadding.Pkcs1),
                "PS256" => input => Rsa.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pss),
                "ES256" => input => Ec.SignData(input, HashAlgorithmName.SHA256),
                "ES384" => input => P384.SignData(input, HashAlgorithmName.SHA384),
                _ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
            };
        }

        // A token that the key of the algorithm signs and names.
        private static string CreateToken(string algorithm)
        {
            var kid = algorithm switch
            {
                "ES256" => EcKid,
                "ES384" => P384Kid,
                _ => RsaKid,
            };
            return CreateToken(algorithm, kid, Signer(algorithm));
        }

        // An HS256 token. The secret is the public key that `kid` names.
        private static string CreateHs256Token(string kid, bool pem)
        {
            AsymmetricAlgorithm key = kid == RsaKid ? Rsa : Ec;
            var secret = pem
                ? Encoding.ASCII.GetBytes(key.ExportSubjectPublicKeyInfoPem())
                : key.ExportSubjectPublicKeyInfo();
            return CreateToken("HS256", kid, input => HMACSHA256.HashData(secret, input));
        }

        private static string CreateToken(
            string algorithm,
            string kid,
            Func<byte[], byte[]> sign,
            Action<Dictionary<string, object>> editHeader = null)
        {
            var header = new Dictionary<string, object>
            {
                ["alg"] = algorithm,
                ["typ"] = "JWT",
            };
            if (kid != null)
            {
                header["kid"] = kid;
            }

            editHeader?.Invoke(header);

            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var claims = new Dictionary<string, object>
            {
                ["sub"] = "user_01TEST",
                ["sid"] = "session_01TEST",
                ["org_id"] = "org_01TEST",
                ["role"] = "admin",
                ["auth_time"] = now,
                ["iat"] = now,
                ["exp"] = now + 3600,
            };

            var signingInput = Base64UrlEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(header))
                + "." + Base64UrlEncoder.Encode(JsonSerializer.SerializeToUtf8Bytes(claims));
            var signature = sign(Encoding.ASCII.GetBytes(signingInput));
            return signingInput + "." + (signature.Length == 0 ? string.Empty : Base64UrlEncoder.Encode(signature));
        }

        /// <summary>
        /// An <see cref="IDocumentRetriever"/> that gives a JWKS document
        /// from memory and counts the reads. A test can change the document.
        /// </summary>
        private sealed class JwksDocument : IDocumentRetriever
        {
            private int reads;

            public JwksDocument(string json)
            {
                this.Json = json;
            }

            public string Json { get; set; }

            public int Reads => Volatile.Read(ref this.reads);

            public Task<string> GetDocumentAsync(string address, CancellationToken cancel)
            {
                Interlocked.Increment(ref this.reads);
                return Task.FromResult(this.Json);
            }
        }
    }
}
