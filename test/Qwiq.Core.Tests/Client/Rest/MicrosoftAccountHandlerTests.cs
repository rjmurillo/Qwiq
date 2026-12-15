using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Qwiq.Client.Rest
{
    [TestClass]
    public class MicrosoftAccountHandlerTests
    {
        private const string Header = "X-VSS-ForceMsaPassThrough";

        [DataTestMethod]
        [DataRow("https://dev.azure.com/example/_apis/wit/workitems", null, "true")]
        [DataRow("https://example.visualstudio.com/_apis/wit/workitems", null, "true")]
        [DataRow("https://dev.azure.com/example/", "false", "false")]
        [DataRow("https://server.example.org/tfs/DefaultCollection", null, null)]
        [DataRow("https://otherdev.azure.com/example/", null, null)]
        [DataRow("https://example.visualstudio.com.example.org/", null, null)]
        [DataRow("http://dev.azure.com/example/", null, null)]
        public async Task Sends_account_header_only_to_hosted_services(string url, string? existing, string? expected)
        {
            using var handler = new TfsConnectionFactory.MicrosoftAccountHandler { InnerHandler = new ResponseHandler() };
            using var client = new HttpClient(handler);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (existing != null)
            {
                request.Headers.Add(Header, existing);
            }

            using var response = await client.SendAsync(request);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.AreEqual(expected, request.Headers.TryGetValues(Header, out var values) ? values.Single() : null);
        }

        private sealed class ResponseHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
            }
        }
    }
}
