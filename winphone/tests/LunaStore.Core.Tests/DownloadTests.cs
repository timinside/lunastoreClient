using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace LunaStore.Core.Tests
{
    public sealed class DownloadTests
    {
        [Fact]
        public async Task Resolve_download_returns_cdn_location_for_api_redirect()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.Enqueue(request =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.Found);
                response.Headers.Location = new Uri("https://spire.lunastore.app/cdn/download?token=t1");
                return response;
            });
            using var client = new LunaStoreClient(store, handler);

            var uri = await client.ResolveDownloadAsync(5552);

            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v3/distributions/5552/download/", request.Uri.AbsolutePath);
            Assert.Equal("Bearer a1", request.Authorization);
            Assert.Equal("https://spire.lunastore.app/cdn/download?token=t1", uri.AbsoluteUri);
        }

        [Fact]
        public async Task Missing_download_throws_problem_exception()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""type"": ""about:blank"",
                ""title"": ""Not Found"",
                ""status"": 404,
                ""detail"": ""Not found."",
                ""code"": ""not_found""
            }", HttpStatusCode.NotFound);
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var exception = await Assert.ThrowsAsync<LunaStoreException>(
                () => client.ResolveDownloadAsync(1));

            Assert.Equal(404, exception.StatusCode);
            Assert.Equal("not_found", exception.Code);
        }
    }
}
