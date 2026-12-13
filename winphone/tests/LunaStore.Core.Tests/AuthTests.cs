using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Xunit;

namespace LunaStore.Core.Tests
{
    public sealed class AuthTests
    {
        [Fact]
        public async Task Login_posts_credentials_and_saves_tokens()
        {
            var store = new InMemoryTokenStore();
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{ ""access"": ""a1"", ""refresh"": ""r1"" }");
            using var client = new LunaStoreClient(store, handler);

            var pair = await client.LoginAsync("user", "pass", "123456");

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/v3/auth/token/", request.Uri.AbsolutePath);
            Assert.Null(request.Authorization);
            var body = JObject.Parse(request.Body);
            Assert.Equal("user", body.Value<string>("username"));
            Assert.Equal("pass", body.Value<string>("password"));
            Assert.Equal("123456", body.Value<string>("totp_code"));
            Assert.Equal("a1", pair.Access);
            Assert.Equal("a1", store.AccessToken);
            Assert.Equal("r1", store.RefreshToken);
        }

        [Fact]
        public async Task Unauthorized_request_refreshes_and_retries()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", "r1");
            var handler = new FakeHttpHandler();
            handler.EnqueueStatus(HttpStatusCode.Unauthorized);
            handler.EnqueueJson(@"{ ""access"": ""a2"", ""refresh"": ""r2"" }");
            handler.EnqueueJson(@"{ ""id"": 1, ""username"": ""me"", ""description"": null, ""avatar_url"": null, ""is_developer"": false }");
            using var client = new LunaStoreClient(store, handler);

            var me = await client.GetMeAsync();

            Assert.Equal(3, handler.Requests.Count);
            Assert.Equal("Bearer a1", handler.Requests[0].Authorization);
            Assert.Equal("/v3/auth/token/refresh/", handler.Requests[1].Uri.AbsolutePath);
            Assert.Null(handler.Requests[1].Authorization);
            Assert.Equal("r1", JObject.Parse(handler.Requests[1].Body).Value<string>("refresh"));
            Assert.Equal("Bearer a2", handler.Requests[2].Authorization);
            Assert.Equal("me", me.Username);
            Assert.Equal("a2", store.AccessToken);
            Assert.Equal("r2", store.RefreshToken);
        }

        [Fact]
        public async Task Failed_refresh_clears_tokens_and_rejects_required_call()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", "r1");
            var handler = new FakeHttpHandler();
            handler.EnqueueStatus(HttpStatusCode.Unauthorized);
            handler.EnqueueJson(@"{
                ""type"": ""about:blank"",
                ""title"": ""Unauthorized"",
                ""status"": 401,
                ""detail"": ""Invalid refresh token."",
                ""code"": ""token_not_valid""
            }", HttpStatusCode.Unauthorized);
            handler.EnqueueJson(@"{
                ""type"": ""about:blank"",
                ""title"": ""Unauthorized"",
                ""status"": 401,
                ""detail"": ""Authentication required."",
                ""code"": ""not_authenticated""
            }", HttpStatusCode.Unauthorized);
            using var client = new LunaStoreClient(store, handler);

            var exception = await Assert.ThrowsAsync<LunaStoreException>(() => client.GetMeAsync());

            Assert.Equal(401, exception.StatusCode);
            Assert.Null(store.AccessToken);
            Assert.Null(store.RefreshToken);
        }

        [Fact]
        public async Task Logout_revokes_refresh_token_and_clears_local_session()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", "r1");
            var handler = new FakeHttpHandler();
            handler.Enqueue(request => new HttpResponseMessage(HttpStatusCode.NoContent));
            using var client = new LunaStoreClient(store, handler);

            await client.LogoutAsync();

            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v3/auth/token/revoke/", request.Uri.AbsolutePath);
            Assert.Equal("r1", JObject.Parse(request.Body).Value<string>("refresh"));
            Assert.Null(store.AccessToken);
            Assert.Null(store.RefreshToken);
        }
    }
}
