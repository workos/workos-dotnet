// @oagen-ignore-file
namespace WorkOSTests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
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
        private const string P521Kid = "p521-1";
        private const string OctKid = "oct-1";

        private static readonly RSA Rsa = RSA.Create(2048);
        private static readonly RSA OtherRsa = RSA.Create(2048);
        private static readonly ECDsa Ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private static readonly ECDsa OtherEc = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private static readonly ECDsa P384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        private static readonly ECDsa P521 = ECDsa.Create(ECCurve.NamedCurves.nistP521);
        private static readonly byte[] OctSecret = RandomNumberGenerator.GetBytes(64);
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
        [InlineData("RS384", true)]
        [InlineData("RS384", false)]
        [InlineData("RS512", true)]
        [InlineData("RS512", false)]
        [InlineData("PS256", true)]
        [InlineData("PS256", false)]
        [InlineData("PS384", true)]
        [InlineData("PS384", false)]
        [InlineData("PS512", true)]
        [InlineData("PS512", false)]
        [InlineData("ES256", true)]
        [InlineData("ES256", false)]
        [InlineData("ES384", true)]
        [InlineData("ES384", false)]
        [InlineData("ES512", true)]
        [InlineData("ES512", false)]
        public async Task AuthenticateAsync_AlgorithmThatKeyPermits_ReturnsAuthenticated(string algorithm, bool keyHasAlg)
        {
            // The SDK has no list of algorithm names. The key that the JWKS
            // publishes decides. A key with an `alg` member permits that
            // algorithm. A key without an `alg` member permits each
            // algorithm that the JWT library supports for the key.
            var token = CreateToken(algorithm);

            var result = await AuthenticateAsync(token, Jwk(algorithm, keyHasAlg));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
            Assert.Equal("session_01TEST", result.SessionId);
            Assert.Equal(token, result.AccessToken);
        }

        [Theory]
        [InlineData(2048)]
        [InlineData(3072)]
        [InlineData(4096)]
        public async Task AuthenticateAsync_Rs256TokenOfRsaKeySize_ReturnsAuthenticated(int bits)
        {
            using var key = RSA.Create(bits);
            var token = CreateToken(
                "RS256",
                RsaKid,
                input => key.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));

            var result = await AuthenticateAsync(token, RsaJwk(key));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("PS256")]
        [InlineData("ES256")]
        [InlineData("ES384")]
        [InlineData("ES512")]
        public async Task AuthenticateAsync_JwksWithAllKeyTypes_ReturnsAuthenticated(string algorithm)
        {
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                OctJwk(),
                OkpJwk(),
                P521Jwk(),
                AkpJwk(),
                Without(RsaJwk(), "alg"),
                FutureJwk(),
                P384Jwk(),
                UnknownCurveJwk(),
                EcJwk());

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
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
        [InlineData("akp")]
        [InlineData("okp")]
        [InlineData("unknown-kty")]
        [InlineData("unknown-crv")]
        [InlineData("oct")]
        [InlineData("ec-without-y")]
        [InlineData("rsa-without-n")]
        [InlineData("string")]
        public async Task AuthenticateAsync_JwksEntryThatSdkCannotUse_DoesNotStopOtherKeys(string entry)
        {
            object unusable = entry switch
            {
                "akp" => AkpJwk(),
                "okp" => OkpJwk(),
                "unknown-kty" => FutureJwk(),
                "unknown-crv" => UnknownCurveJwk(),
                "oct" => OctJwk(),
                "ec-without-y" => Without(EcJwk(OtherEc, "ec-2"), "y"),
                "rsa-without-n" => Without(RsaJwk(OtherRsa, "rsa-2"), "n"),
                _ => "not-a-key",
            };
            foreach (var first in new[] { true, false })
            {
                var good = new object[] { Without(RsaJwk(), "alg"), P384Jwk() };
                var keys = first ? good.Prepend(unusable) : good.Append(unusable);
                var jwks = JsonSerializer.Serialize(new { keys });

                foreach (var algorithm in new[] { "PS256", "ES384" })
                {
                    var result = await AuthenticateAsync(CreateSession(new JwksDocument(jwks)), CreateToken(algorithm));

                    Assert.True(result.Authenticated, $"{algorithm}, {entry} entry {(first ? "first" : "last")}");
                }
            }
        }

        [Theory]
        [InlineData(61, true)]
        [InlineData(62, false)]
        [InlineData(64, false)]
        [InlineData(1000, false)]
        [InlineData(100000, false)]
        public async Task AuthenticateAsync_JwksEntryWithDeepJson_StopsFullKeySetOnlyAboveDepthLimit(int depth, bool expectedAuthenticated)
        {
            // One entry has a member with nested arrays. The entry is at
            // level 3 of the JWKS. The JSON reader of the runtime permits 64
            // levels. The SDK keeps that limit. If the JWKS is deeper, the
            // SDK reads no key of it. A session that holds no keys then
            // gives InvalidJwt for each token.
            var deep = "{\"kty\":\"EC\",\"kid\":\"deep-1\",\"member\":"
                + new string('[', depth) + new string(']', depth) + "}";
            var jwks = "{\"keys\":[" + deep + "," + JsonSerializer.Serialize(RsaJwk()) + ","
                + JsonSerializer.Serialize(P384Jwk()) + "]}";

            var rs256 = await AuthenticateAsync(CreateSession(new JwksDocument(jwks)), CreateToken("RS256"));
            var es384 = await AuthenticateAsync(CreateSession(new JwksDocument(jwks)), CreateToken("ES384"));
            var named = await AuthenticateAsync(
                CreateSession(new JwksDocument(jwks)),
                CreateToken("ES256", "deep-1", Signer("ES256")));

            if (expectedAuthenticated)
            {
                Assert.True(rs256.Authenticated);
                Assert.True(es384.Authenticated);
            }
            else
            {
                AssertInvalidJwt(rs256);
                AssertInvalidJwt(es384);
            }

            AssertInvalidJwt(named);
        }

        [Theory]
        [InlineData("akp-1", "ML-DSA-44")]
        [InlineData("okp-1", "EdDSA")]
        [InlineData("okp-1", "Ed25519")]
        [InlineData("future-1", "FUTURE-1")]
        [InlineData("crv-1", "ES256")]
        [InlineData("crv-1", "ES256K")]
        [InlineData(OctKid, "HS256")]
        [InlineData(OctKid, "RS256")]
        public async Task AuthenticateAsync_TokenThatNamesKeyThatSdkCannotUse_ReturnsInvalidJwt(string kid, string algorithm)
        {
            // The token of the unknown curve has a signature that is correct
            // for the point of that entry. Each other token has a signature
            // that no key made.
            var token = CreateToken(
                algorithm,
                kid,
                kid == "crv-1" ? Signer("ES256") : input => new byte[64]);

            var result = await AuthenticateAsync(
                token,
                AkpJwk(),
                OkpJwk(),
                FutureJwk(),
                UnknownCurveJwk(),
                OctJwk(),
                RsaJwk(),
                EcJwk());

            AssertInvalidJwt(result);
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
        [InlineData("RS256", EcKid, "RS256")]
        [InlineData("RS256", EcKid, "ES256")]
        [InlineData("PS256", EcKid, "PS256")]
        [InlineData("PS512", P384Kid, "ES384")]
        [InlineData("RS384", P521Kid, "ES512")]
        [InlineData("ES256", RsaKid, "ES256")]
        [InlineData("ES256", RsaKid, "RS256")]
        [InlineData("ES384", RsaKid, "RS384")]
        [InlineData("ES512", RsaKid, "PS512")]
        public async Task AuthenticateAsync_AlgorithmThatDoesNotFitTypeOfKeyWithoutAlg_ReturnsInvalidJwt(
            string headerAlgorithm,
            string kid,
            string signatureAlgorithm)
        {
            var token = CreateToken(headerAlgorithm, kid, Signer(signatureAlgorithm));

            // The keys have no `alg` member. Thus only the type of the key
            // can reject the token.
            var result = await AuthenticateAsync(
                token,
                Without(RsaJwk(), "alg"),
                Without(EcJwk(), "alg"),
                Without(P384Jwk(), "alg"),
                Without(P521Jwk(), "alg"));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("EdDSA")]
        [InlineData("Ed25519")]
        [InlineData("ES256K")]
        [InlineData("ML-DSA-44")]
        [InlineData("RSA-OAEP")]
        [InlineData("FUTURE-1")]
        [InlineData("")]
        public async Task AuthenticateAsync_AlgorithmThatLibraryDoesNotSupportForKey_ReturnsInvalidJwt(string algorithm)
        {
            var keys = new[] { Without(RsaJwk(), "alg"), Without(EcJwk(), "alg") };

            var rsa = await AuthenticateAsync(CreateToken(algorithm, RsaKid, Signer("RS256")), keys);
            var ec = await AuthenticateAsync(CreateToken(algorithm, EcKid, Signer("ES256")), keys);

            AssertInvalidJwt(rsa);
            AssertInvalidJwt(ec);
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
        [InlineData("HS256", RsaKid, false)]
        [InlineData("HS256", RsaKid, true)]
        [InlineData("HS256", EcKid, false)]
        [InlineData("HS384", RsaKid, false)]
        [InlineData("HS384", RsaKid, true)]
        [InlineData("HS384", P384Kid, true)]
        [InlineData("HS512", RsaKid, false)]
        [InlineData("HS512", RsaKid, true)]
        [InlineData("HS512", P521Kid, false)]
        public async Task AuthenticateAsync_MacTokenSignedWithPublicKey_ReturnsInvalidJwt(string algorithm, string kid, bool pem)
        {
            // The keys have no `alg` member. The secret of the MAC is the
            // public key that `kid` names.
            var result = await AuthenticateAsync(
                CreateMacToken(algorithm, kid, PublicKeyBytes(kid, pem)),
                Without(RsaJwk(), "alg"),
                Without(EcJwk(), "alg"),
                Without(P384Jwk(), "alg"),
                Without(P521Jwk(), "alg"));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("HS256", "oct-only")]
        [InlineData("HS384", "oct-only")]
        [InlineData("HS512", "oct-only")]
        [InlineData("HS256", "oct-with-use-and-alg")]
        [InlineData("HS256", "oct-first-with-kid-of-rsa-key")]
        [InlineData("HS512", "oct-last-with-kid-of-rsa-key")]
        public async Task AuthenticateAsync_MacTokenWithOctKeyInJwks_ReturnsInvalidJwt(string algorithm, string keySet)
        {
            // The JWKS publishes a symmetric key with the `kid` of the token,
            // and the MAC of the token is correct for that key. The SDK
            // never uses a symmetric key.
            var kid = keySet.EndsWith("kid-of-rsa-key") ? RsaKid : OctKid;
            var oct = keySet == "oct-with-use-and-alg"
                ? With(With(OctJwk(kid), "use", "sig"), "alg", algorithm)
                : OctJwk(kid);
            var keys = keySet switch
            {
                "oct-first-with-kid-of-rsa-key" => new[] { oct, Without(RsaJwk(), "alg"), EcJwk() },
                "oct-last-with-kid-of-rsa-key" => new[] { Without(RsaJwk(), "alg"), EcJwk(), oct },
                _ => new[] { oct, RsaJwk(), EcJwk() },
            };
            var token = CreateMacToken(algorithm, kid, OctSecret);

            var result = await AuthenticateAsync(token, keys);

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
        [InlineData("none")]
        [InlineData("None")]
        public async Task AuthenticateAsync_UnsignedTokenWithSignatureBytes_ReturnsInvalidJwt(string algorithm)
        {
            // The header says that the token is unsigned, but the token has
            // the signature of the key that `kid` names.
            var rsa = CreateToken(algorithm, RsaKid, Signer("RS256"));
            var ec = CreateToken(algorithm, EcKid, Signer("ES256"));
            var keys = new[] { Without(RsaJwk(), "alg"), Without(EcJwk(), "alg") };

            AssertInvalidJwt(await AuthenticateAsync(rsa, keys));
            AssertInvalidJwt(await AuthenticateAsync(ec, keys));
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        [InlineData("ES384")]
        public async Task AuthenticateAsync_TokenWithoutSignature_ReturnsInvalidJwt(string algorithm)
        {
            var kid = Jwk(algorithm)["kid"].ToString();
            var token = CreateToken(algorithm, kid, input => Array.Empty<byte>());

            var result = await AuthenticateAsync(token, Jwk(algorithm, keyHasAlg: false));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("none")]
        [InlineData("NONE")]
        [InlineData("RS256")]
        [InlineData("HS256")]
        [InlineData("HS384")]
        [InlineData("HS512")]
        public async Task AuthenticateAsync_UnsignedOrMacToken_DoesNotReadJwks(string algorithm)
        {
            // No key of the JWKS can verify an unsigned token or a MAC
            // token. The SDK rejects each one before it reads the JWKS.
            var document = new JwksDocument(Jwks(OctJwk(), Without(RsaJwk(), "alg")));
            var session = CreateSession(document);
            var token = algorithm.StartsWith("HS")
                ? CreateMacToken(algorithm, OctKid, OctSecret)
                : CreateToken(algorithm, RsaKid, input => Array.Empty<byte>());

            var result = await AuthenticateAsync(session, token);

            AssertInvalidJwt(result);
            Assert.Equal(0, document.Reads);
        }

        [Theory]
        [InlineData("rs256", "RS256")]
        [InlineData("Rs256", "RS256")]
        [InlineData("es256", "ES256")]
        [InlineData("ps256", "PS256")]
        [InlineData("Es384", "ES384")]
        public async Task AuthenticateAsync_AlgorithmNameInDifferentCase_ReturnsInvalidJwt(
            string headerAlgorithm,
            string signatureAlgorithm)
        {
            var kid = Jwk(signatureAlgorithm)["kid"].ToString();
            var token = CreateToken(headerAlgorithm, kid, Signer(signatureAlgorithm));

            // The keys have no `alg` member. Algorithm names are
            // case-sensitive. Thus the JWT library supports none of these
            // names for the key.
            var result = await AuthenticateAsync(
                token,
                Without(RsaJwk(), "alg"),
                Without(EcJwk(), "alg"),
                Without(P384Jwk(), "alg"));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS384", "RS384")]
        [InlineData("RS512", "RS512")]
        [InlineData("PS256", "PS256")]
        [InlineData("ES384", "ES384")]
        public async Task AuthenticateAsync_AlgorithmThatKeyWithoutAlgPermits_ReturnsAuthenticated(
            string headerAlgorithm,
            string signatureAlgorithm)
        {
            var kid = Jwk(signatureAlgorithm)["kid"].ToString();
            var token = CreateToken(headerAlgorithm, kid, Signer(signatureAlgorithm));

            // The keys have no `alg` member. The SDK has no list of
            // algorithm names. Thus each key decides, and the token
            // verifies.
            var result = await AuthenticateAsync(
                token,
                Without(RsaJwk(), "alg"),
                Without(EcJwk(), "alg"),
                Without(P384Jwk(), "alg"));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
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
        [InlineData("ES256", "ES384")]
        [InlineData("ES256", "ES512")]
        [InlineData("ES384", "ES256")]
        [InlineData("ES384", "ES512")]
        [InlineData("ES512", "ES256")]
        [InlineData("ES512", "ES384")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha256", "ES256")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha256", "ES384")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha512", "ES384")]
        public async Task AuthenticateAsync_EcdsaAlgorithmThatCurveOfKeyDoesNotFix_ReturnsInvalidJwt(
            string headerAlgorithm,
            string keyAlgorithm)
        {
            // The key of `keyAlgorithm` signs with the hash of the header
            // algorithm. The JWT library verifies such a signature. The keys
            // have no `alg` member. Thus only the checks that the SDK does
            // for the curve of the key can reject the token. The last rows
            // use the names that the JWT library also accepts for the ECDSA
            // algorithms.
            var key = EcKey(keyAlgorithm);
            var hash = headerAlgorithm.EndsWith("256") ? HashAlgorithmName.SHA256
                : headerAlgorithm.EndsWith("384") ? HashAlgorithmName.SHA384
                : HashAlgorithmName.SHA512;
            var token = CreateToken(
                headerAlgorithm,
                Jwk(keyAlgorithm)["kid"].ToString(),
                input => key.SignData(input, hash));
            var keys = new[] { Without(EcJwk(), "alg"), Without(P384Jwk(), "alg"), Without(P521Jwk(), "alg") };

            var result = await AuthenticateAsync(token, keys);

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha256", "ES256", "P-256")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha384", "ES384", "P-384")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha512", "ES512", "P-521")]
        [InlineData("http://www.w3.org/2001/04/xmldsig-more#ecdsa-sha512", "ES512", "P-512")]
        public async Task AuthenticateAsync_SecondNameOfAlgorithmThatCurveOfKeyFixes_ReturnsInvalidJwt(
            string headerAlgorithm,
            string keyAlgorithm,
            string curveName)
        {
            // The JWT library accepts a second name for each ECDSA
            // algorithm. It replaces that name when it writes a token
            // header. The private key of the JWKS entry signs each token
            // with the hash that the curve fixes. The token with the second
            // name does not verify if the entry has no `alg` member. It does
            // not verify if the `alg` member is the first name or the second
            // name. The token with the first name verifies.
            var key = EcKey(keyAlgorithm);
            var hash = keyAlgorithm == "ES256" ? HashAlgorithmName.SHA256
                : keyAlgorithm == "ES384" ? HashAlgorithmName.SHA384
                : HashAlgorithmName.SHA512;
            Func<Dictionary<string, object>> jwk = () => With(Jwk(keyAlgorithm), "crv", curveName);
            var kid = jwk()["kid"].ToString();
            var token = CreateToken(headerAlgorithm, kid, input => key.SignData(input, hash));
            var control = CreateToken(keyAlgorithm, kid, input => key.SignData(input, hash));

            var withoutAlg = await AuthenticateAsync(token, Without(jwk(), "alg"));
            var withFirstName = await AuthenticateAsync(token, With(jwk(), "alg", keyAlgorithm));
            var withSecondName = await AuthenticateAsync(token, With(jwk(), "alg", headerAlgorithm));
            var withFirstNameInToken = await AuthenticateAsync(control, Without(jwk(), "alg"));

            AssertInvalidJwt(withoutAlg);
            AssertInvalidJwt(withFirstName);
            AssertInvalidJwt(withSecondName);
            Assert.True(withFirstNameInToken.Authenticated);
            Assert.Null(withFirstNameInToken.Reason);
        }

        [Theory]
        [InlineData("ES256")]
        [InlineData("ES384")]
        public async Task AuthenticateAsync_EcdsaAlgorithmWithP521KeyThatHasCurveNameP512_ReturnsInvalidJwt(string algorithm)
        {
            // The JWT library reads the curve name `P-512` as P-521.
            var hash = algorithm == "ES256" ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA384;
            var token = CreateToken(algorithm, P521Kid, input => P521.SignData(input, hash));

            var result = await AuthenticateAsync(token, With(Without(P521Jwk(), "alg"), "crv", "P-512"));

            AssertInvalidJwt(result);
        }

        [Fact]
        public async Task AuthenticateAsync_Es512TokenOfP521KeyThatHasCurveNameP512_ReturnsAuthenticated()
        {
            // The JWT library reads the curve name `P-512` as P-521. Thus
            // the signature of the token has the size that P-521 fixes.
            var result = await AuthenticateAsync(
                CreateToken("ES512"),
                With(Without(P521Jwk(), "alg"), "crv", "P-512"));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Fact]
        public async Task AuthenticateAsync_RsaKeyWithCrvMember_ReturnsAuthenticated()
        {
            // The `crv` member does not apply to an RSA key. The SDK does
            // the checks of a curve only for an EC key.
            var result = await AuthenticateAsync(
                CreateToken("RS256"),
                With(Without(RsaJwk(), "alg"), "crv", "P-256"));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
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
        [InlineData("absent")]
        [InlineData("empty")]
        [InlineData("number")]
        public async Task AuthenticateAsync_TokenWithoutUsableKid_DoesNotReadJwks(string kidForm)
        {
            // A token that names no key cannot select a key of the JWKS.
            // The JWKS has a key with an empty `kid`.
            var document = new JwksDocument(Jwks(With(RsaJwk(), "kid", string.Empty)));
            var session = CreateSession(document);
            var token = CreateToken(
                "RS256",
                kidForm == "empty" ? string.Empty : null,
                Signer("RS256"),
                header =>
                {
                    if (kidForm == "number")
                    {
                        header["kid"] = 1;
                    }
                });

            var result = await AuthenticateAsync(session, token);

            AssertInvalidJwt(result);
            Assert.Equal(0, document.Reads);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        public async Task AuthenticateAsync_SecondKeyOfSameType_SelectsKeyByKid(string algorithm)
        {
            // The first key of each type fits the algorithm, but the `kid`
            // of the token names the second key.
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                RsaJwk(OtherRsa, "rsa-0"),
                RsaJwk(),
                EcJwk(OtherEc, "ec-0"),
                EcJwk());

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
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

        [Theory]
        [InlineData("RS256", true)]
        [InlineData("RS256", false)]
        [InlineData("PS384", true)]
        [InlineData("PS384", false)]
        [InlineData("ES256", true)]
        [InlineData("ES256", false)]
        public async Task AuthenticateAsync_KidSharedByRsaAndEcKeysWithoutAlg_SelectsKeyForAlgorithm(string algorithm, bool rsaFirst)
        {
            // The keys have no `alg` member. The JWT library tells the SDK
            // which of the two keys supports the algorithm of the token.
            var rsa = Without(RsaJwk(Rsa, "shared-1"), "alg");
            var ec = Without(EcJwk(Ec, "shared-1"), "alg");
            var token = CreateToken(algorithm, "shared-1", Signer(algorithm));

            var result = await AuthenticateAsync(token, rsaFirst ? new[] { rsa, ec } : new[] { ec, rsa });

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
        [InlineData("ES256", 64, "one-byte-short")]
        [InlineData("ES256", 64, "one-byte-long")]
        [InlineData("ES256", 64, "zero-byte-before-each-half")]
        [InlineData("ES256", 64, "der")]
        [InlineData("ES384", 96, "one-byte-short")]
        [InlineData("ES384", 96, "one-byte-long")]
        [InlineData("ES384", 96, "zero-byte-before-each-half")]
        [InlineData("ES384", 96, "der")]
        [InlineData("ES512", 132, "one-byte-short")]
        [InlineData("ES512", 132, "one-byte-long")]
        [InlineData("ES512", 132, "zero-byte-before-each-half")]
        [InlineData("ES512", 132, "der")]
        public async Task AuthenticateAsync_EcdsaSignatureThatIsNotRawWithCorrectSize_ReturnsInvalidJwt(
            string algorithm,
            int size,
            string form)
        {
            // The signature of an ECDSA token is `r || s` with a fixed size
            // (RFC 7518 section 3.4). The SDK checks the size. For a key
            // with a correct `crv` member, the JWT library also rejects
            // each other form.
            var key = EcKey(algorithm);
            var hash = algorithm == "ES256" ? HashAlgorithmName.SHA256
                : algorithm == "ES384" ? HashAlgorithmName.SHA384
                : HashAlgorithmName.SHA512;
            var kid = Jwk(algorithm)["kid"].ToString();
            var token = CreateToken(algorithm, kid, input =>
            {
                var signature = key.SignData(input, hash);
                Assert.Equal(size, signature.Length);
                var half = size / 2;
                return form switch
                {
                    "one-byte-short" => signature.Take(size - 1).ToArray(),
                    "one-byte-long" => signature.Append((byte)0).ToArray(),
                    "zero-byte-before-each-half" => new byte[] { 0 }
                        .Concat(signature.Take(half))
                        .Append((byte)0)
                        .Concat(signature.Skip(half))
                        .ToArray(),
                    _ => key.SignData(input, hash, DSASignatureFormat.Rfc3279DerSequence),
                };
            });

            var result = await AuthenticateAsync(token, Jwk(algorithm, keyHasAlg: false));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("P-256", "ES384", true)]
        [InlineData("P-256", "ES384", false)]
        [InlineData("P-256", "ES512", true)]
        [InlineData("P-256", "ES512", false)]
        [InlineData("P-384", "ES256", true)]
        [InlineData("P-384", "ES256", false)]
        [InlineData("P-384", "ES512", true)]
        [InlineData("P-384", "ES512", false)]
        [InlineData("P-521", "ES256", true)]
        [InlineData("P-521", "ES256", false)]
        [InlineData("P-521", "ES384", true)]
        [InlineData("P-521", "ES384", false)]
        [InlineData("P-512", "ES256", true)]
        [InlineData("P-512", "ES256", false)]
        [InlineData("P-512", "ES384", true)]
        [InlineData("P-512", "ES384", false)]
        public async Task AuthenticateAsync_EcKeyWithCrvThatDoesNotAgreeWithPoint_ReturnsInvalidJwt(
            string curve,
            string pointAlgorithm,
            bool keyHasAlg)
        {
            // The `crv` member of the entry names one curve, but the point
            // of the entry is on the curve of `pointAlgorithm`. Some
            // runtimes, for example the runtime on macOS, take the curve
            // from the size of the point. Such a runtime verifies with the
            // key of the point. Then only the SDK check of the signature
            // size can reject the first token. Other runtimes, for example
            // the runtime on Linux, cannot import the entry.
            var key = EcKey(pointAlgorithm);
            var algorithm = curve == "P-256" ? "ES256" : curve == "P-384" ? "ES384" : "ES512";
            var hash = algorithm == "ES256" ? HashAlgorithmName.SHA256
                : algorithm == "ES384" ? HashAlgorithmName.SHA384
                : HashAlgorithmName.SHA512;
            var jwk = EcJwk(key, EcKid, curve, algorithm);
            if (!keyHasAlg)
            {
                Without(jwk, "alg");
            }

            // The first token has the algorithm of the `crv` member. The
            // second token has the algorithm of the point. The key of the
            // point signs each token.
            var first = CreateToken(algorithm, EcKid, input => key.SignData(input, hash));
            var second = CreateToken(pointAlgorithm, EcKid, Signer(pointAlgorithm));

            AssertInvalidJwt(await AuthenticateAsync(first, jwk));
            AssertInvalidJwt(await AuthenticateAsync(second, jwk));
        }

        [Theory]
        [InlineData("ES256", "ES256", true)]
        [InlineData("ES256", "ES384", false)]
        [InlineData("ES256", "ES512", false)]
        [InlineData("ES384", "ES256", false)]
        [InlineData("ES384", "ES512", false)]
        [InlineData("ES512", "ES256", false)]
        [InlineData("ES512", "ES384", false)]
        public async Task AuthenticateAsync_EcdsaSignatureThatVerifierAccepts_MustHaveSizeOfCurveOfKey(
            string algorithm,
            string verifierAlgorithm,
            bool expectedAuthenticated)
        {
            // Some runtimes verify with a key on a curve that is not the
            // curve of the `crv` member. This test gives that behavior to
            // each runtime. The verifier of the entry uses the key of
            // `verifierAlgorithm`, and not the key of the entry. That key
            // signs the token with the hash of the header algorithm. The
            // JWT library verifies such a signature. Thus only the SDK check
            // of the signature size can reject the token. The first row is
            // a control. Its two keys are on the same curve. Its token
            // verifies only if the SDK uses the verifier of the test.
            var verifierKey = EcKey(verifierAlgorithm);
            var hash = algorithm == "ES256" ? HashAlgorithmName.SHA256
                : algorithm == "ES384" ? HashAlgorithmName.SHA384
                : HashAlgorithmName.SHA512;
            var jwk = Without(algorithm == "ES256" ? EcJwk(OtherEc, EcKid) : Jwk(algorithm), "alg");
            var kid = jwk["kid"].ToString();
            var session = CreateSession(new JwksDocument(Jwks(jwk)));
            session.SetJwksCacheForTesting(new JwksCache(
                JwksUrl,
                new RetrieverWithVerifierKey(verifierKey),
                new JwksDocument(Jwks(jwk)),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromMinutes(5)));

            var result = await AuthenticateAsync(
                session,
                CreateToken(algorithm, kid, input => verifierKey.SignData(input, hash)));

            Assert.Equal(expectedAuthenticated, result.Authenticated);
            Assert.Equal(expectedAuthenticated ? null : SessionFailureReason.InvalidJwt, result.Reason);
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
        [InlineData("PS256", "alg", "RS256")]
        [InlineData("RS384", "alg", "RS256")]
        [InlineData("RS512", "alg", "RS256")]
        [InlineData("RS256", "alg", "RS384")]
        [InlineData("PS384", "alg", "PS256")]
        [InlineData("PS512", "alg", "ps512")]
        [InlineData("ES384", "alg", "ES256")]
        [InlineData("ES384", "alg", "es384")]
        [InlineData("ES512", "alg", "ES384")]
        [InlineData("ES512", "alg", "")]
        [InlineData("PS256", "use", "enc")]
        [InlineData("ES384", "use", "enc")]
        [InlineData("ES512", "use", "")]
        public async Task AuthenticateAsync_JwkMemberThatDoesNotPermitTokenOfKeyThatFits_ReturnsInvalidJwt(
            string algorithm,
            string member,
            string value)
        {
            // The key fits the algorithm, and the signature is correct. The
            // JWT library does not examine the `alg` and `use` members of
            // the key. Thus only the SDK check of the member can reject the
            // token.
            var result = await AuthenticateAsync(
                CreateToken(algorithm),
                With(Jwk(algorithm, keyHasAlg: false), member, value));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("jwk")]
        [InlineData("x5c")]
        [InlineData("jku")]
        [InlineData("x5u")]
        public async Task AuthenticateAsync_TokenHeaderThatSuppliesKey_HasNoEffect(string member)
        {
            // The header of each token supplies the key of an attacker. The
            // SDK uses only the key of the JWKS that `kid` names.
            var attackerJwk = Without(RsaJwk(OtherRsa), "alg", "use");
            void Supply(Dictionary<string, object> header)
            {
                header[member] = member switch
                {
                    "jwk" => attackerJwk,
                    "x5c" => attackerJwk["x5c"],
                    _ => "https://attacker.example/keys",
                };
            }

            var forged = CreateToken(
                "RS256",
                RsaKid,
                input => OtherRsa.SignData(input, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
                Supply);
            var good = CreateToken("RS256", RsaKid, Signer("RS256"), Supply);

            AssertInvalidJwt(await AuthenticateAsync(forged, RsaJwk(), EcJwk()));
            Assert.True((await AuthenticateAsync(good, RsaJwk(), EcJwk())).Authenticated);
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
        [InlineData("RS256", "ec-members")]
        [InlineData("ES256", "rsa-members")]
        [InlineData("ES256", "no-crv")]
        [InlineData("RS256", "kid-number")]
        [InlineData("ES256", "kid-number")]
        [InlineData("RS256", "n-number")]
        [InlineData("ES256", "x-number")]
        [InlineData("ES256", "crv-number")]
        [InlineData("RS256", "use-boolean")]
        [InlineData("RS256", "x5c-string")]
        [InlineData("ES256", "x5c-string")]
        public async Task AuthenticateAsync_WrongTypedJwksEntry_StopsOnlyTokensThatNameIt(string algorithm, string defect)
        {
            var other = algorithm == "RS256" ? "ES256" : "RS256";
            var entry = WrongTypedJwk(algorithm, defect);

            var named = await AuthenticateAsync(CreateToken(algorithm), entry, Jwk(other));
            var unaffected = await AuthenticateAsync(CreateToken(other), entry, Jwk(other));

            AssertInvalidJwt(named);
            Assert.True(unaffected.Authenticated);
        }

        [Fact]
        public void SessionService_HasNoMemberThatRestrictsAlgorithms()
        {
            // An application cannot give algorithm names to the SDK. The
            // property `ValidAlgorithms` does not exist. No public member of
            // the service has a name or a parameter for algorithms.
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var members = typeof(SessionService).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            var parameters = members.OfType<MethodBase>().SelectMany(method => method.GetParameters());

            Assert.Empty(typeof(SessionService).GetMember("ValidAlgorithms", all));
            Assert.DoesNotContain(members, member => member.Name.Contains("Algorithm", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(parameters, parameter => parameter.Name.Contains("Algorithm", StringComparison.OrdinalIgnoreCase));
        }

        [Theory]
        [InlineData("ES384")]
        [InlineData("ES256")]
        [InlineData("RS256")]
        public async Task AuthenticateAsync_NoRestrictionOfAlgorithms_ReturnsAuthenticated(string algorithm)
        {
            // The SDK has no option that restricts the algorithms. The key
            // that the token names permits the algorithm of each token.
            var session = CreateSession(new JwksDocument(Jwks(RsaJwk(), EcJwk(), P384Jwk())));

            var result = await AuthenticateAsync(session, CreateToken(algorithm));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
        }

        [Theory]
        [InlineData("RS256")]
        [InlineData("ES256")]
        [InlineData("ES384")]
        [InlineData("ES512")]
        [InlineData("PS256")]
        [InlineData("RS384")]
        public async Task AuthenticateAsync_AlgorithmThatKeyPermits_ReadsJwksOnce(string algorithm)
        {
            // The SDK has no option that restricts the algorithms. The keys
            // permit each of these algorithms. Thus the SDK reads the JWKS
            // one time for each token.
            var document = new JwksDocument(Jwks(Without(RsaJwk(), "alg"), EcJwk(), P384Jwk(), P521Jwk()));
            var session = CreateSession(document);

            var result = await AuthenticateAsync(session, CreateToken(algorithm));

            Assert.True(result.Authenticated);
            Assert.Null(result.Reason);
            Assert.Equal(1, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_NoRestrictionOfAlgorithms_KeyDecidesAlgorithm()
        {
            var session = CreateSession(new JwksDocument(Jwks(Without(RsaJwk(), "alg"), EcJwk(), P384Jwk())));

            Assert.True((await AuthenticateAsync(session, CreateToken("ES384"))).Authenticated);
            Assert.True((await AuthenticateAsync(session, CreateToken("PS512"))).Authenticated);
            AssertInvalidJwt(await AuthenticateAsync(session, CreateHs256Token(RsaKid, pem: false)));
        }

        [Theory]
        [InlineData("ES384", "RS256")]
        [InlineData("PS256", "ES256")]
        [InlineData("ES256", "ES384")]
        public async Task AuthenticateAsync_AlgorithmThatKeyThatTokenNamesDoesNotPermit_ReturnsInvalidJwt(string algorithm, string keyAlgorithm)
        {
            // A different key of the JWKS permits the algorithm of the
            // token, but the key that the token names does not.
            var kid = Jwk(keyAlgorithm)["kid"].ToString();
            var session = CreateSession(new JwksDocument(Jwks(Without(RsaJwk(), "alg"), Without(EcJwk(), "alg"), Without(P384Jwk(), "alg"))));

            var result = await AuthenticateAsync(session, CreateToken(algorithm, kid, Signer(keyAlgorithm)));

            AssertInvalidJwt(result);
        }

        [Fact]
        public async Task AuthenticateAsync_Hs256TokenThatNamesRsaKeyWithoutAlg_DoesNotVerifyWithPublicKey()
        {
            var session = CreateSession(new JwksDocument(Jwks(Without(RsaJwk(), "alg"), EcJwk())));

            var result = await AuthenticateAsync(session, CreateHs256Token(RsaKid, pem: false));

            AssertInvalidJwt(result);
        }

        [Theory]
        [InlineData("RS256", "ES256")]
        [InlineData("ES256", "RS256")]
        public async Task AuthenticateAsync_KeyAddedByRotation_AuthenticatesFirstToken(string before, string after)
        {
            var document = new JwksDocument(Jwks(Jwk(before)));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, CreateToken(before))).Authenticated);
            Assert.Equal(1, document.Reads);

            // A key rotation adds a key to the JWKS. The first token that
            // names the new key starts a JWKS read and waits for it.
            document.Json = Jwks(Jwk(before), Jwk(after));
            var result = await AuthenticateAsync(session, CreateToken(after));

            Assert.True(result.Authenticated);
            Assert.Equal(2, document.Reads);
            Assert.True((await AuthenticateAsync(session, CreateToken(before))).Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_UnknownKidInCooldown_DoesNotReadJwksAgain()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The first unknown `kid` starts a read. The JWKS does not have
            // the key.
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256")));
            Assert.Equal(2, document.Reads);

            // The JWKS now has the key, but the cooldown period after the
            // read has not passed. A known key authenticates without a read.
            document.Json = Jwks(RsaJwk(), EcJwk());
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256")));
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("RS256", "unknown-1", Signer("RS256"))));
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_UnknownKidAfterCooldown_ReadsJwksAgain()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document, cooldown: TimeSpan.Zero);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256")));
            Assert.Equal(2, document.Reads);

            document.Json = Jwks(RsaJwk(), EcJwk());
            var result = await AuthenticateAsync(session, CreateToken("ES256"));

            Assert.True(result.Authenticated);
            Assert.Equal(3, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_ConcurrentTokensWithUnknownKid_WaitForOneJwksRead()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The next read completes when the test permits. Each call with
            // the new `kid` waits for that read. No call gets a rejection.
            var started = new TaskCompletionSource();
            var permitted = new TaskCompletionSource();
            document.Json = Jwks(RsaJwk(), EcJwk());
            document.Delay = () =>
            {
                started.TrySetResult();
                return permitted.Task;
            };
            var token = CreateToken("ES256");
            var calls = Enumerable.Range(0, 8).Select(_ => AuthenticateAsync(session, token)).ToArray();

            await started.Task;
            Assert.DoesNotContain(calls, call => call.IsCompleted);
            permitted.SetResult();
            var results = await Task.WhenAll(calls);

            Assert.All(results, result => Assert.True(result.Authenticated));
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_JwksReadFails_KeepsKeys()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document, cooldown: TimeSpan.Zero);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The read that an unknown `kid` starts fails. The SDK keeps the
            // keys that it holds.
            document.Error = new IOException("The JWKS endpoint is not available.");
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256")));
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            Assert.Equal(2, document.Reads);

            // The JWKS endpoint is available again.
            document.Error = null;
            document.Json = Jwks(RsaJwk(), EcJwk());
            Assert.True((await AuthenticateAsync(session, CreateToken("ES256"))).Authenticated);
            Assert.Equal(3, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_FirstJwksReadFails_ReadsAgainOnNextCall()
        {
            var document = new JwksDocument(Jwks(RsaJwk()))
            {
                Error = new IOException("The JWKS endpoint is not available."),
            };
            var session = CreateSession(document);

            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("RS256")));
            document.Error = null;
            var result = await AuthenticateAsync(session, CreateToken("RS256"));

            Assert.True(result.Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_KeyRemovedAfterMaxAge_ReturnsInvalidJwt()
        {
            var document = new JwksDocument(Jwks(RsaJwk(), EcJwk()));
            var session = CreateSession(document, maxAge: TimeSpan.Zero);
            Assert.True((await AuthenticateAsync(session, CreateToken("ES256"))).Authenticated);
            Assert.Equal(1, document.Reads);

            // The keys are older than the maximum age. A token with a known
            // `kid` starts a read and waits for it. The JWKS removed the key.
            document.Json = Jwks(RsaJwk());
            var result = await AuthenticateAsync(session, CreateToken("ES256"));

            AssertInvalidJwt(result);
            Assert.Equal(2, document.Reads);
        }

        [Theory]
        [InlineData("{\"\\ud800\":1,\"keys\":[<ec>]}", true)]
        [InlineData("{\"keys\":[<ec>],\"\\ud800\":1}", false)]
        public async Task AuthenticateAsync_JwksMemberNameWithHalfOfSurrogatePair_KeepsRemovedKeyOnlyIfReadFails(string form, bool expectedRead)
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The JWKS replaces the RSA key with an EC key. A different
            // member of the new JWKS has a name with one half of a
            // surrogate pair as an escape. The runtime cannot decode that
            // name. It looks for the `keys` member from the end of the JSON
            // object. In the first row, it finds `keys` before it examines
            // the name. The SDK then reads the new keys. Thus the key that
            // the JWKS removed does not verify a token. In the second row,
            // the runtime examines the name first. The read then fails. The
            // SDK keeps the keys that it holds.
            document.Json = form.Replace("<ec>", JsonSerializer.Serialize(EcJwk()));
            var es256 = await AuthenticateAsync(session, CreateToken("ES256"));
            var rs256 = await AuthenticateAsync(session, CreateToken("RS256"));

            if (expectedRead)
            {
                Assert.True(es256.Authenticated);
                AssertInvalidJwt(rs256);
            }
            else
            {
                AssertInvalidJwt(es256);
                Assert.True(rs256.Authenticated);
            }

            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_ReadAfterMaxAgeFails_KeepsKeys()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document, maxAge: TimeSpan.Zero);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The keys are older than the maximum age, and the read fails.
            // The SDK keeps the keys. The next token in the cooldown period
            // starts no read.
            document.Error = new IOException("The JWKS endpoint is not available.");
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_KnownKidDuringJwksRead_DoesNotWait()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document, maxAge: TimeSpan.Zero);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // The keys are older than the maximum age. The first token starts
            // a read and waits for it. The second token uses the keys that
            // the SDK holds.
            var started = new TaskCompletionSource();
            var permitted = new TaskCompletionSource();
            document.Delay = () =>
            {
                started.TrySetResult();
                return permitted.Task;
            };
            var first = AuthenticateAsync(session, CreateToken("RS256"));
            await started.Task;
            var second = AuthenticateAsync(session, CreateToken("RS256"));

            Assert.Same(second, await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(10))));
            Assert.True((await second).Authenticated);
            Assert.False(first.IsCompleted);
            permitted.SetResult();
            Assert.True((await first).Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_CanceledDuringJwksRead_StopsWaiting()
        {
            var document = new JwksDocument(Jwks(RsaJwk()));
            var session = CreateSession(document);
            Assert.True((await AuthenticateAsync(session, CreateToken("RS256"))).Authenticated);

            // A token with an unknown `kid` starts a read. The caller cancels
            // its wait. The read continues, and a subsequent call uses its
            // keys.
            var started = new TaskCompletionSource();
            var permitted = new TaskCompletionSource();
            document.Json = Jwks(RsaJwk(), EcJwk());
            document.Delay = () =>
            {
                started.TrySetResult();
                return permitted.Task;
            };
            using var cancellation = new CancellationTokenSource();
            var canceled = AuthenticateAsync(session, CreateToken("ES256"), cancellation.Token);
            await started.Task;
            cancellation.Cancel();

            AssertInvalidJwt(await canceled);
            permitted.SetResult();
            Assert.True((await AuthenticateAsync(session, CreateToken("ES256"))).Authenticated);
            Assert.Equal(2, document.Reads);
        }

        [Fact]
        public async Task AuthenticateAsync_KnownKidWithInvalidSignature_DoesNotReadJwksAgain()
        {
            var document = new JwksDocument(Jwks(RsaJwk(OtherRsa, RsaKid), EcJwk()));
            var session = CreateSession(document);

            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("RS256")));
            AssertInvalidJwt(await AuthenticateAsync(session, CreateToken("ES256", RsaKid, Signer("ES256"))));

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
            Assert.Equal(2, document.Reads);

            Assert.True((await AuthenticateAsync(session, Token(current))).Authenticated);
            AssertInvalidJwt(await AuthenticateAsync(session, Token(replaced)));
        }

        [Fact]
        public void CreateJwksCache_SetsCooldownAndMaxAge()
        {
            var client = new WorkOSClient(new WorkOSOptions
            {
                ApiKey = "sk_test",
                ClientId = ClientId,
            });

            var cache = client.Session.CreateJwksCache();

            Assert.Equal(JwksUrl, cache.Address);
            Assert.Equal(TimeSpan.FromSeconds(30), cache.Cooldown);
            Assert.Equal(TimeSpan.FromMinutes(5), cache.MaxAge);
        }

        [Fact]
        public async Task JwksConfigurationRetriever_KeepsKeysThatLibraryImportsAsAsymmetricKeys()
        {
            // The retriever has no list of key types. The JWT library
            // imports the RSA keys and the EC keys on each runtime. The
            // other entries are not asymmetric keys that a JWT library can
            // import.
            var document = new JwksDocument(Jwks(
                OctJwk(),
                RsaJwk(),
                FutureJwk(),
                EcJwk(),
                UnknownCurveJwk(),
                P384Jwk(),
                Without(OctJwk("oct-2"), "k"),
                P521Jwk(),
                Without(EcJwk(OtherEc, "ec-2"), "y"),
                Without(RsaJwk(OtherRsa, "rsa-2"), "n", "x5c", "x5t#S256")));

            var config = await new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                document,
                CancellationToken.None);

            Assert.Equal(new[] { RsaKid, EcKid, P384Kid, P521Kid }, config.SigningKeys.Select(key => key.KeyId));
            Assert.All(config.SigningKeys, key => Assert.IsType<JsonWebKey>(key));
        }

        [Theory]
        [InlineData("okp")]
        [InlineData("akp")]
        public async Task JwksConfigurationRetriever_KeepsKeyOfNewTypeOnlyIfLibraryCanImportIt(string type)
        {
            // The JWT library and the runtime decide if the SDK can use a
            // key of a type that is new. The SDK code does not name the
            // type.
            var jwk = type == "okp" ? OkpJwk() : AkpJwk();
            var canImport = JsonWebKeyConverter.TryConvertToSecurityKey(
                new JsonWebKey(JsonSerializer.Serialize(jwk)),
                out var imported) && imported is AsymmetricSecurityKey;
            var document = new JwksDocument(Jwks(jwk, RsaJwk()));

            var config = await new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                document,
                CancellationToken.None);

            var expected = canImport ? new[] { jwk["kid"].ToString(), RsaKid } : new[] { RsaKid };
            Assert.Equal(expected, config.SigningKeys.Select(key => key.KeyId));
        }

        [Fact]
        public async Task JwksConfigurationRetriever_SkipsEntriesThatAreNotValidJwks()
        {
            var document = new JwksDocument(JsonSerializer.Serialize(new
            {
                keys = new object[]
                {
                    "not-a-key",
                    WrongTypedJwk("RS256", "kid-number"),
                    RsaJwk(OtherRsa, "rsa-2"),
                    null,
                    WrongTypedJwk("ES256", "x5c-string"),
                    1,
                    EcJwk(OtherEc, "ec-2"),
                },
            }));

            var config = await new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                document,
                CancellationToken.None);

            Assert.Equal(new[] { "rsa-2", "ec-2" }, config.SigningKeys.Select(key => key.KeyId));
        }

        [Theory]
        [InlineData("{}", "")]
        [InlineData("{\"keys\":[]}", "")]
        [InlineData(" { \"other\" : [ { \"keys\" : [ <rsa> ] } ] , \"keys\" : [ <ec> ] } ", EcKid)]
        [InlineData("{\"keys\":[<rsa>],\"other\":{\"keys\":[<ec>]}}", RsaKid)]
        [InlineData("{\"keys\":[<rsa>],\"keys\":[<ec>]}", EcKid)]
        [InlineData("{\"keys\":1,\"keys\":[<rsa>]}", RsaKid)]
        [InlineData("{\"\\u006beys\":[<rsa>]}", RsaKid)]
        [InlineData("{\"\\u006Be\\u0079s\":[<rsa>]}", RsaKid)]
        [InlineData("{\"\\u006b\\u0065\\u0079\\u0073\":[<rsa>]}", RsaKid)]
        [InlineData("{\"Keys\":[<rsa>]}", "")]
        [InlineData("{\"\\u004beys\":[<rsa>]}", "")]
        [InlineData("{\"\\u016beys\":[<rsa>]}", "")]
        [InlineData("{\"\\\\u006beys\":[<rsa>]}", "")]
        [InlineData("{\"\\n006beys\":[<rsa>]}", "")]
        [InlineData("{\"xu006beys\":[<rsa>]}", "")]
        [InlineData("{\"key\":[<rsa>]}", "")]
        [InlineData("{\"key\\u0073\\u0073\":[<rsa>]}", "")]
        [InlineData("{\"keys\":[[<rsa>],<ec>,[],{},\"text\",<rsa>]}", EcKid + "," + RsaKid)]
        [InlineData("{\"\\ud800\":1,\"keys\":[<rsa>]}", RsaKid)]
        [InlineData("{\"\\udc00\":1,\"keys\":[<rsa>]}", RsaKid)]
        [InlineData("{\"k\\ud800\":1,\"keys\":[<rsa>]}", RsaKid)]
        [InlineData("{\"keys\":[<rsa>],\"keys\\ud800\":[<ec>]}", RsaKid)]
        [InlineData("{\"keys\\ud800\":[<rsa>]}", "")]
        public async Task JwksConfigurationRetriever_JwksDocument_GivesKeysOfLastKeysMember(string form, string expectedKids)
        {
            // The retriever uses only the `keys` member of the JWKS object.
            // If the object has more than one such member, the last one
            // applies. The name of the member is case-sensitive. A letter
            // of the name can be an escape. An entry of the array that is
            // not a JSON object is not a key. The last five rows have a
            // member name with one half of a surrogate pair as an escape.
            // Such a name is not `keys`. In these rows, the runtime does
            // not decode the name. Thus the name does not stop the read.
            var jwks = form
                .Replace("<rsa>", JsonSerializer.Serialize(RsaJwk()))
                .Replace("<ec>", JsonSerializer.Serialize(EcJwk()));

            var config = await new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                new JwksDocument(jwks),
                CancellationToken.None);

            Assert.Equal(
                expectedKids.Split(',', StringSplitOptions.RemoveEmptyEntries),
                config.SigningKeys.Select(key => key.KeyId));
        }

        [Theory]
        [InlineData("")]
        [InlineData("keys")]
        [InlineData("[<rsa>]")]
        [InlineData("\"keys\"")]
        [InlineData("{\"keys\":{\"rsa-1\":<rsa>}}")]
        [InlineData("{\"keys\":null}")]
        [InlineData("{\"keys\":[<rsa>],\"keys\":1}")]
        [InlineData("{\"keys\":[<rsa>]}]")]
        [InlineData("{\"keys\":[<rsa>]}{}")]
        [InlineData("{\"keys\":[<rsa>]")]
        [InlineData("{\"keys\":[<rsa>,{\"kty\":}]}")]
        [InlineData("{\"other\":[1,],\"keys\":[<rsa>]}")]
        [InlineData("{\"keys\":[<rsa>]/**/}")]
        [InlineData("{\"keys\":[<rsa>],\"other\":\"<surrogate>\"}")]
        [InlineData("{\"keys\":[<rsa>],\"\\ud800\":1}")]
        [InlineData("{\"keys\":[<rsa>],\"k\\ud800\":1}")]
        public async Task JwksConfigurationRetriever_JwksDocumentThatIsNotValid_ThrowsException(string form)
        {
            // The JWKS is not one JSON object with a `keys` array, or a
            // part of it is not valid JSON. The last three rows have one
            // half of a surrogate pair. In the last two rows, it is an
            // escape in a member name after the `keys` member. The runtime
            // cannot decode that name. The retriever gives no keys of such
            // a JWKS. The cache then keeps the keys that it holds.
            var jwks = form
                .Replace("<rsa>", JsonSerializer.Serialize(RsaJwk()))
                .Replace("<surrogate>", "\ud800");

            var exception = await Record.ExceptionAsync(() => new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                new JwksDocument(jwks),
                CancellationToken.None));

            Assert.NotNull(exception);
        }

        [Fact]
        public async Task JwksConfigurationRetriever_EntryWithOneMillionJsonLevels_StopsReadInTimeLimit()
        {
            // One entry has a member with 1,000,000 nested arrays. The JSON
            // reader of the runtime permits 64 levels. The retriever keeps
            // that limit. Thus the read stops at level 65. The retriever
            // gives no keys. With no depth limit, the time of that reader
            // increases with the square of the depth. It then needs minutes
            // for this JWKS.
            const int depth = 1000000;
            var deep = "{\"kty\":\"EC\",\"kid\":\"deep-1\",\"member\":"
                + new string('[', depth) + new string(']', depth) + "}";
            var jwks = "{\"keys\":[" + deep + "," + JsonSerializer.Serialize(RsaJwk()) + ","
                + JsonSerializer.Serialize(P384Jwk()) + "]}";

            var read = Task.Run(() => new JwksConfigurationRetriever().GetConfigurationAsync(
                JwksUrl,
                new JwksDocument(jwks),
                CancellationToken.None));

            Assert.Same(read, await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(30))));
            await Assert.ThrowsAnyAsync<JsonException>(() => read);
        }

        private static void AssertInvalidJwt(SessionAuthResult result)
        {
            Assert.False(result.Authenticated);
            Assert.Equal(SessionFailureReason.InvalidJwt, result.Reason);
            Assert.Null(result.SessionId);
            Assert.Null(result.AccessToken);
        }

        // The cooldown and the maximum age are the ones of the SDK unless
        // the test gives others.
        private static SessionService CreateSession(
            IDocumentRetriever document,
            TimeSpan? cooldown = null,
            TimeSpan? maxAge = null)
        {
            var client = new WorkOSClient(new WorkOSOptions
            {
                ApiKey = "sk_test",
                ClientId = ClientId,
            });
            var session = client.Session;
            session.SetJwksCacheForTesting(new JwksCache(
                JwksUrl,
                new JwksConfigurationRetriever(),
                document,
                cooldown ?? TimeSpan.FromSeconds(30),
                maxAge ?? TimeSpan.FromMinutes(5)));
            return session;
        }

        private static Task<SessionAuthResult> AuthenticateAsync(string token, params Dictionary<string, object>[] keys)
        {
            return AuthenticateAsync(CreateSession(new JwksDocument(Jwks(keys))), token);
        }

        private static Task<SessionAuthResult> AuthenticateAsync(
            SessionService session,
            string token,
            CancellationToken cancellationToken = default)
        {
            var sealedSession = SessionService.SealSessionFromAuthResponse(
                token,
                "refresh_token_value",
                CookiePassword);
            return session.AuthenticateAsync(sealedSession, CookiePassword, cancellationToken);
        }

        private static string Jwks(params Dictionary<string, object>[] keys)
        {
            return JsonSerializer.Serialize(new { keys });
        }

        // The JWK of the key that CreateToken uses for the algorithm.
        private static Dictionary<string, object> Jwk(string algorithm)
        {
            return algorithm switch
            {
                "ES256" => EcJwk(),
                "ES384" => P384Jwk(),
                "ES512" => P521Jwk(),
                _ => RsaJwk(),
            };
        }

        // The JWK of the key that CreateToken uses for the algorithm. Its
        // `alg` member is the algorithm, or the key has no `alg` member.
        private static Dictionary<string, object> Jwk(string algorithm, bool keyHasAlg)
        {
            return keyHasAlg ? With(Jwk(algorithm), "alg", algorithm) : Without(Jwk(algorithm), "alg");
        }

        // The EC key that CreateToken uses for the algorithm.
        private static ECDsa EcKey(string algorithm)
        {
            return algorithm switch
            {
                "ES256" => Ec,
                "ES384" => P384,
                "ES512" => P521,
                _ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
            };
        }

        // A JWKS entry whose members do not agree with its `kty`, or whose
        // member has a JSON type that RFC 7517 does not permit.
        private static Dictionary<string, object> WrongTypedJwk(string algorithm, string defect)
        {
            var jwk = Jwk(algorithm);
            switch (defect)
            {
                case "ec-members":
                    var ec = EcJwk();
                    Without(jwk, "n", "e", "x5c", "x5t#S256");
                    jwk["crv"] = ec["crv"];
                    jwk["x"] = ec["x"];
                    jwk["y"] = ec["y"];
                    break;
                case "rsa-members":
                    var rsa = RsaJwk();
                    Without(jwk, "x", "y", "x5c", "x5t#S256");
                    jwk["n"] = rsa["n"];
                    jwk["e"] = rsa["e"];
                    break;
                case "no-crv":
                    Without(jwk, "crv");
                    break;
                case "kid-number":
                    jwk["kid"] = 1;
                    break;
                case "n-number":
                    jwk["n"] = 65537;
                    break;
                case "x-number":
                    jwk["x"] = 1;
                    break;
                case "crv-number":
                    jwk["crv"] = 256;
                    break;
                case "use-boolean":
                    jwk["use"] = true;
                    break;
                case "x5c-string":
                    jwk["x5c"] = ((string[])jwk["x5c"])[0];
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(defect));
            }

            return jwk;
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

        private static Dictionary<string, object> P521Jwk()
        {
            return EcJwk(P521, P521Kid, "P-521", "ES512");
        }

        // An EC key with a curve name that no JWT library knows. The point
        // is on P-256.
        private static Dictionary<string, object> UnknownCurveJwk()
        {
            return Without(EcJwk(Ec, "crv-1", "P-999", "ES256"), "alg", "x5c", "x5t#S256");
        }

        // A symmetric key. A JWKS for public keys must not have such an
        // entry.
        private static Dictionary<string, object> OctJwk(string kid = OctKid)
        {
            return new Dictionary<string, object>
            {
                ["kty"] = "oct",
                ["kid"] = kid,
                ["k"] = Base64UrlEncoder.Encode(OctSecret),
            };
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
                "PS384" => input => Rsa.SignData(input, HashAlgorithmName.SHA384, RSASignaturePadding.Pss),
                "PS512" => input => Rsa.SignData(input, HashAlgorithmName.SHA512, RSASignaturePadding.Pss),
                "ES256" => input => Ec.SignData(input, HashAlgorithmName.SHA256),
                "ES384" => input => P384.SignData(input, HashAlgorithmName.SHA384),
                "ES512" => input => P521.SignData(input, HashAlgorithmName.SHA512),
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
                "ES512" => P521Kid,
                _ => RsaKid,
            };
            return CreateToken(algorithm, kid, Signer(algorithm));
        }

        // An HS256 token. The secret is the public key that `kid` names.
        private static string CreateHs256Token(string kid, bool pem)
        {
            return CreateMacToken("HS256", kid, PublicKeyBytes(kid, pem));
        }

        // The public key that `kid` names, as an attacker can get it.
        private static byte[] PublicKeyBytes(string kid, bool pem)
        {
            AsymmetricAlgorithm key = kid switch
            {
                RsaKid => Rsa,
                EcKid => Ec,
                P384Kid => P384,
                P521Kid => P521,
                _ => throw new ArgumentOutOfRangeException(nameof(kid)),
            };
            return pem
                ? Encoding.ASCII.GetBytes(key.ExportSubjectPublicKeyInfoPem())
                : key.ExportSubjectPublicKeyInfo();
        }

        // A token with a MAC of the secret.
        private static string CreateMacToken(string algorithm, string kid, byte[] secret)
        {
            return CreateToken(algorithm, kid, input => algorithm switch
            {
                "HS256" => HMACSHA256.HashData(secret, input),
                "HS384" => HMACSHA384.HashData(secret, input),
                "HS512" => HMACSHA512.HashData(secret, input),
                _ => throw new ArgumentOutOfRangeException(nameof(algorithm)),
            });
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
        /// A <see cref="JwksConfigurationRetriever"/> whose keys verify with
        /// a fixed key, and not with the key of the JWKS entry.
        /// </summary>
        private sealed class RetrieverWithVerifierKey : IConfigurationRetriever<OpenIdConnectConfiguration>
        {
            private readonly CryptoProviderFactory providers;

            public RetrieverWithVerifierKey(ECDsa key)
            {
                this.providers = new VerifierKeyProviders(new ECDsaSecurityKey(key));
            }

            public async Task<OpenIdConnectConfiguration> GetConfigurationAsync(
                string address,
                IDocumentRetriever retriever,
                CancellationToken cancel)
            {
                var config = await new JwksConfigurationRetriever().GetConfigurationAsync(address, retriever, cancel);
                foreach (var key in config.SigningKeys)
                {
                    key.CryptoProviderFactory = this.providers;
                }

                return config;
            }
        }

        /// <summary>
        /// A <see cref="CryptoProviderFactory"/> that makes each verifier
        /// for a fixed key.
        /// </summary>
        private sealed class VerifierKeyProviders : CryptoProviderFactory
        {
            private readonly SecurityKey key;

            public VerifierKeyProviders(SecurityKey key)
            {
                this.key = key;
                this.CacheSignatureProviders = false;
            }

            public override SignatureProvider CreateForVerifying(SecurityKey key, string algorithm)
            {
                return base.CreateForVerifying(this.key, algorithm);
            }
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

            // The exception that each read throws. Null: each read gives the
            // JSON.
            public Exception Error { get; set; }

            // A task that each read awaits before it completes.
            public Func<Task> Delay { get; set; }

            public int Reads => Volatile.Read(ref this.reads);

            public async Task<string> GetDocumentAsync(string address, CancellationToken cancel)
            {
                Interlocked.Increment(ref this.reads);
                if (this.Delay != null)
                {
                    await this.Delay();
                }

                if (this.Error != null)
                {
                    throw this.Error;
                }

                return this.Json;
            }
        }
    }
}
