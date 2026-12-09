// @oagen-ignore-file
namespace WorkOS.WorkloadIdentity.GcpTests
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using WorkOSTests;
    using Xunit;

    /// <summary>
    /// The Google Cloud provider cases, WIF-GCP-01 to WIF-GCP-03, and the rest of the
    /// provider's contract. The metadata server is a server on a loopback port, reached
    /// through the provider's real HTTP client.
    /// </summary>
    public class GcpMetadataTest
    {
        private const string Audience = "urn:workos:client:client_123";

        // What the SDK passes to a provider: the audience that it derives from the client ID.
        private static readonly IdentityTokenContext Context = new IdentityTokenContext(Audience);

        [Fact]
        public async Task WIF_GCP_01_GetsTheIdentityUrlWithTheAudienceAndTheMetadataHeaderAndReturnsTheBody()
        {
            using var server = new LoopbackHttpServer(_ => new LoopbackResponse(200, "gcp-jwt\n"));

            var token = await GcpMetadata.Create(server.BaseUrl).GetTokenAsync(Context, CancellationToken.None);

            Assert.Equal("gcp-jwt", token);
            var request = Assert.Single(server.Requests);
            Assert.Equal("GET", request.Method);
            Assert.Equal("/computeMetadata/v1/instance/service-accounts/default/identity", request.Path);
            Assert.Equal("audience=urn%3Aworkos%3Aclient%3Aclient_123&format=full", request.Query);
            Assert.Equal("Google", request.Headers["Metadata-Flavor"]);
        }

        [Fact]
        public async Task WIF_GCP_02_ANon200OrEmptyBodyIsAnErrorAndNoRedirectIsFollowed()
        {
            // The metadata server answers 404.
            using var missing = new LoopbackHttpServer(_ => new LoopbackResponse(404, "Not Found"));
            var notFound = await Assert.ThrowsAsync<HttpRequestException>(
                () => GcpMetadata.Create(missing.BaseUrl).GetTokenAsync(Context, CancellationToken.None));
            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            Assert.Contains("404", notFound.Message);

            // It answers 200 with an empty body.
            using var empty = new LoopbackHttpServer(_ => new LoopbackResponse(200, string.Empty));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => GcpMetadata.Create(empty.BaseUrl).GetTokenAsync(Context, CancellationToken.None));

            // It answers 302 to a second server, which must receive nothing.
            using var second = new LoopbackHttpServer(_ => new LoopbackResponse(200, "redirected-jwt"));
            using var first = new LoopbackHttpServer(_ => LoopbackResponse.Redirect(302, second.BaseUrl + "/identity"));
            await Assert.ThrowsAsync<HttpRequestException>(
                () => GcpMetadata.Create(first.BaseUrl).GetTokenAsync(Context, CancellationToken.None));

            Assert.Single(first.Requests);
            Assert.Empty(second.Requests);
        }

        [Fact]
        public async Task ABodyOfOnlyWhitespaceIsAnError()
        {
            using var server = new LoopbackHttpServer(_ => new LoopbackResponse(200, " \n"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => GcpMetadata.Create(server.BaseUrl).GetTokenAsync(Context, CancellationToken.None));
        }

        [Fact]
        public async Task AnErrorNamesTheStatusAndNotTheBody()
        {
            using var server = new LoopbackHttpServer(_ => new LoopbackResponse(500, "SECRET-GCP-JWT"));

            var error = await Assert.ThrowsAsync<HttpRequestException>(
                () => GcpMetadata.Create(server.BaseUrl).GetTokenAsync(Context, CancellationToken.None));

            Assert.Contains("500", error.Message);
            Assert.DoesNotContain("SECRET-GCP-JWT", error.ToString());
        }

        [Fact]
        public void TheDefaultBaseUrlIsTheMetadataServer()
        {
            Assert.Equal("http://metadata.google.internal", GcpMetadata.DefaultBaseUrl);
        }

        [Fact]
        public void TheHttpClientGivesUpAfter10Seconds()
        {
            Assert.Equal(TimeSpan.FromSeconds(10), GcpMetadata.Http.Timeout);
        }

        [Fact]
        public async Task WIF_GCP_03_TheHttpClientNeverUsesAConfiguredProxy()
        {
            // The process-wide default proxy is what HTTP_PROXY or the system settings turn
            // into. Point it at a server that records whatever it receives.
            using var proxy = new LoopbackHttpServer(_ => new LoopbackResponse(200, "from-the-proxy"));
            using var metadata = new LoopbackHttpServer(_ => new LoopbackResponse(200, "gcp-jwt"));
            var original = HttpClient.DefaultProxy;
            HttpClient.DefaultProxy = new WebProxy(proxy.BaseUrl);
            try
            {
                // A client reads the default proxy on its first request, and the shared client
                // may already have made one. So this is a new client from the same factory.
                using var http = GcpMetadata.NewHttpClient();
                var body = await http.GetStringAsync(metadata.BaseUrl + "/identity");

                Assert.Equal("gcp-jwt", body);
                Assert.Single(metadata.Requests);
                Assert.Empty(proxy.Requests);
            }
            finally
            {
                HttpClient.DefaultProxy = original;
            }
        }

        [Fact]
        public async Task OneProviderRequestsTheAudienceOfEachContext()
        {
            using var server = new LoopbackHttpServer(_ => new LoopbackResponse(200, "gcp-jwt"));
            var provider = GcpMetadata.Create(server.BaseUrl);

            await provider.GetTokenAsync(new IdentityTokenContext("urn:workos:client:client_one"), CancellationToken.None);
            await provider.GetTokenAsync(new IdentityTokenContext("api://workos/audience two"), CancellationToken.None);

            Assert.Equal(2, server.Requests.Count);
            Assert.Equal("audience=urn%3Aworkos%3Aclient%3Aclient_one&format=full", server.Requests[0].Query);
            Assert.Equal("audience=api%3A%2F%2Fworkos%2Faudience%20two&format=full", server.Requests[1].Query);
        }

        [Fact]
        public async Task ACallWithoutAContextIsAnError()
        {
            using var server = new LoopbackHttpServer(_ => new LoopbackResponse(200, "gcp-jwt"));

            await Assert.ThrowsAsync<ArgumentNullException>(() => GcpMetadata.Create(server.BaseUrl).GetTokenAsync(null!, CancellationToken.None));
            Assert.Empty(server.Requests);
        }
    }
}
