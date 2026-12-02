// @oagen-ignore-file
namespace WorkOSTests
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Security.Cryptography.X509Certificates;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.IdentityModel.Protocols;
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
            return algorithm == "ES256" ? EcJwk() : RsaJwk();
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
