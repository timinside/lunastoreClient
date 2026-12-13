using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using LunaStore.Core.Models;
using Xunit;

namespace LunaStore.Core.Tests
{
    public sealed class CatalogTests
    {
        [Fact]
        public async Task Apps_query_contains_filters_and_parses_page()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""count"": 2,
                ""next"": ""https://api.lunastore.app/v3/apps/?limit=20&offset=60"",
                ""previous"": null,
                ""results"": [
                    {
                        ""id"": 867,
                        ""title"": ""PES 2012"",
                        ""description"": ""Football"",
                        ""price"": 0,
                        ""version"": ""1.1"",
                        ""icon_url"": null,
                        ""user"": { ""id"": 37, ""username"": ""Starik1500"", ""avatar_url"": null },
                        ""platforms"": [ { ""id"": 8, ""code"": ""windows_10_mobile"", ""name"": ""Windows 10 Mobile"" } ],
                        ""categories"": [ { ""id"": 1, ""name"": ""Games"", ""description"": ""d"", ""icon_url"": null, ""banner_url"": null } ],
                        ""rating"": 4.5,
                        ""reviews_count"": 2,
                        ""allow_reviews"": true,
                        ""in_collection"": false,
                        ""is_liked"": true,
                        ""collection_ids"": [ 5 ],
                        ""screenshot_urls"": [ ""https://spire.lunastore.app/1.png"" ]
                    }
                ]
            }");
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var page = await client.GetAppsAsync(new AppQuery
            {
                Q = "pes 2012",
                Category = 1,
                Author = 37,
                Platform = "windows_10_mobile",
                FreeOnly = true,
                Limit = 20,
                Offset = 40,
            });

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/v3/apps/", request.Uri.AbsolutePath);
            Assert.Contains("q=pes%202012", request.Uri.Query);
            Assert.Contains("category=1", request.Uri.Query);
            Assert.Contains("author=37", request.Uri.Query);
            Assert.Contains("platform=windows_10_mobile", request.Uri.Query);
            Assert.Contains("is_free=true", request.Uri.Query);
            Assert.Contains("limit=20", request.Uri.Query);
            Assert.Contains("offset=40", request.Uri.Query);
            Assert.Null(request.Authorization);

            Assert.Equal(2, page.Count);
            Assert.Equal("https://api.lunastore.app/v3/apps/?limit=20&offset=60", page.Next);
            var app = Assert.Single(page.Results);
            Assert.Equal(867, app.Id);
            Assert.Equal("PES 2012", app.Title);
            Assert.Equal("Starik1500", app.User.Username);
            Assert.Equal("windows_10_mobile", app.Platforms[0].Code);
            Assert.Equal("Games", app.Categories[0].Name);
            Assert.True(app.IsLiked);
            Assert.Equal(5, Assert.Single(app.CollectionIds));
            Assert.Single(app.ScreenshotUrls);
        }

        [Fact]
        public async Task Error_response_becomes_problem_exception_with_retry_after()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""type"": ""about:blank"",
                ""title"": ""Too Many Requests"",
                ""status"": 429,
                ""detail"": ""Too many requests."",
                ""code"": ""throttled""
            }", (HttpStatusCode)429, TimeSpan.FromSeconds(35));
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var exception = await Assert.ThrowsAsync<LunaStoreException>(
                () => client.GetAppsAsync(new AppQuery()));

            Assert.Equal(429, exception.StatusCode);
            Assert.Equal("throttled", exception.Code);
            Assert.Equal("Too many requests.", exception.Message);
            Assert.Equal(TimeSpan.FromSeconds(35), exception.RetryAfter);
        }

        [Fact]
        public async Task Suggestions_are_parsed()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""apps"": [ { ""id"": 867, ""title"": ""PES"", ""icon_url"": null } ],
                ""users"": [ { ""id"": 37, ""username"": ""Starik1500"", ""avatar_url"": null } ]
            }");
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var result = await client.GetSuggestionsAsync("pes");

            Assert.Equal("/v3/search/suggestions/", Assert.Single(handler.Requests).Uri.AbsolutePath);
            Assert.Contains("q=pes", handler.Requests[0].Uri.Query);
            Assert.Equal("PES", Assert.Single(result.Apps).Title);
            Assert.Equal("Starik1500", Assert.Single(result.Users).Username);
        }

        [Fact]
        public async Task Like_uses_put_and_returns_membership()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""collection_id"": 5,
                ""app_id"": 867,
                ""in_collection"": true,
                ""is_liked"": true,
                ""collection_ids"": [ 5 ]
            }");
            using var client = new LunaStoreClient(store, handler);

            var membership = await client.LikeAsync(867);

            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal("/v3/me/likes/867/", request.Uri.AbsolutePath);
            Assert.Equal("Bearer a1", request.Authorization);
            Assert.True(membership.IsLiked);
            Assert.Equal(5, membership.CollectionId);
        }

        [Fact]
        public async Task Next_page_uses_absolute_url_and_token()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""count"": 0,
                ""next"": null,
                ""previous"": null,
                ""results"": []
            }");
            using var client = new LunaStoreClient(store, handler);

            await client.GetPageAsync<V3Platform>("https://api.lunastore.app/v3/platforms/?limit=2&offset=2");

            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v3/platforms/", request.Uri.AbsolutePath);
            Assert.Equal("?limit=2&offset=2", request.Uri.Query);
            Assert.Equal("Bearer a1", request.Authorization);
        }
    }
}
