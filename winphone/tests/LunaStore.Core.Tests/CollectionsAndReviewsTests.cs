using System;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using LunaStore.Core.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace LunaStore.Core.Tests
{
    public sealed class CollectionsAndReviewsTests
    {
        [Fact]
        public async Task Add_and_remove_collection_app_use_documented_routes_and_parse_membership()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""collection_id"": 12,
                ""app_id"": 403,
                ""in_collection"": true,
                ""is_liked"": true,
                ""collection_ids"": [ 12, 37 ]
            }");
            handler.EnqueueJson(@"{
                ""collection_id"": 12,
                ""app_id"": 403,
                ""in_collection"": true,
                ""is_liked"": false,
                ""collection_ids"": [ 37 ]
            }");
            using var client = new LunaStoreClient(store, handler);

            var added = await client.AddCollectionAppAsync(12, 403);
            var removed = await client.RemoveCollectionAppAsync(12, 403);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Equal(HttpMethod.Put, handler.Requests[0].Method);
            Assert.Equal("/v3/collections/12/apps/403/", handler.Requests[0].Uri.AbsolutePath);
            Assert.Equal("Bearer a1", handler.Requests[0].Authorization);
            Assert.Null(handler.Requests[0].Body);

            Assert.Equal(HttpMethod.Delete, handler.Requests[1].Method);
            Assert.Equal("/v3/collections/12/apps/403/", handler.Requests[1].Uri.AbsolutePath);

            Assert.True(added.IsLiked);
            Assert.Equal(2, added.CollectionIds.Count);
            Assert.False(removed.IsLiked);
            Assert.True(removed.InCollection);
            Assert.Equal(37, Assert.Single(removed.CollectionIds));
        }

        [Fact]
        public async Task Remove_collection_app_handles_empty_204_response()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueStatus(HttpStatusCode.NoContent);
            using var client = new LunaStoreClient(store, handler);

            var removed = await client.RemoveCollectionAppAsync(12, 403);

            Assert.Null(removed);
        }

        [Fact]
        public async Task Collections_list_omits_user_id_when_not_passed_and_sends_it_when_set()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{ ""count"": 0, ""next"": null, ""previous"": null, ""results"": [] }");
            handler.EnqueueJson(@"{ ""count"": 0, ""next"": null, ""previous"": null, ""results"": [] }");
            using var client = new LunaStoreClient(store, handler);

            await client.GetCollectionsAsync();
            await client.GetCollectionsAsync(42, 10, 5);

            Assert.DoesNotContain("user_id", handler.Requests[0].Uri.Query);
            Assert.Contains("user_id=42", handler.Requests[1].Uri.Query);
            Assert.Contains("limit=10", handler.Requests[1].Uri.Query);
            Assert.Contains("offset=5", handler.Requests[1].Uri.Query);
        }

        [Fact]
        public async Task Reviews_support_filtering_ordering_pagination_and_delete()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""count"": 1,
                ""next"": null,
                ""previous"": null,
                ""results"": [ {
                    ""id"": 54,
                    ""app_id"": 403,
                    ""user"": { ""id"": 2, ""username"": ""xp_user"" },
                    ""rating"": 5,
                    ""text"": ""Works"",
                    ""status"": ""approved"",
                    ""developer_reply"": ""Thanks!"",
                    ""developer_reply_at"": ""2026-01-16T09:30:00Z"",
                    ""developer_reply_by"": { ""id"": 1, ""username"": ""myslivets"" }
                } ]
            }");
            handler.EnqueueStatus(HttpStatusCode.NoContent);
            using var client = new LunaStoreClient(store, handler);

            var page = await client.GetAppReviewsAsync(403, "-rating", 5, 10, 20);
            await client.DeleteReviewAsync(403);

            var reviewsUri = handler.Requests[0].Uri;
            Assert.Equal("/v3/apps/403/reviews/", reviewsUri.AbsolutePath);
            Assert.Contains("ordering=-rating", reviewsUri.Query);
            Assert.Contains("rating=5", reviewsUri.Query);
            Assert.Contains("limit=10", reviewsUri.Query);
            Assert.Contains("offset=20", reviewsUri.Query);

            Assert.Equal(HttpMethod.Delete, handler.Requests[1].Method);
            Assert.Equal("/v3/apps/403/reviews/me/", handler.Requests[1].Uri.AbsolutePath);

            var review = Assert.Single(page.Results);
            Assert.Equal("Thanks!", review.DeveloperReply);
            Assert.Equal("myslivets", review.DeveloperReplyBy.Username);
            Assert.Equal("approved", review.Status);
        }

        [Fact]
        public async Task Upsert_review_validates_rating_and_length_before_sending()
        {
            var handler = new FakeHttpHandler();
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.UpsertReviewAsync(1, 0));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.UpsertReviewAsync(1, 6));
            await Assert.ThrowsAsync<ArgumentException>(() => client.UpsertReviewAsync(1, 5, new string('x', 2001)));
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task Distributions_pass_language_and_parse_dependencies_and_pfn()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""count"": 1,
                ""next"": null,
                ""previous"": null,
                ""results"": [ {
                    ""id"": 17,
                    ""app"": 403,
                    ""version"": ""1.2"",
                    ""download_url"": ""https://api.lunastore.app/v3/distributions/17/download/"",
                    ""has_download"": true,
                    ""package_family_name"": ""Example.App_8wekyb3d8bbwe"",
                    ""language"": ""ru"",
                    ""is_default"": true,
                    ""lunabox_manifest"": { ""package"": ""test"" },
                    ""dependencies"": [ {
                        ""id"": 12,
                        ""app"": 210,
                        ""app_title"": ""Microsoft.VCLibs.140.00"",
                        ""version"": ""14.0.30704.0"",
                        ""package_family_name"": ""Microsoft.VCLibs.140.00_8wekyb3d8bbwe"",
                        ""download_url"": ""https://api.lunastore.app/v3/distributions/12/download/"",
                        ""has_download"": true,
                        ""platforms"": [ { ""id"": 3, ""code"": ""windows_10_mobile"", ""name"": ""Windows 10 Mobile"" } ]
                    } ]
                } ]
            }");
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var page = await client.GetAppDistributionsAsync(403, 100, 0, "ru");

            Assert.Equal("/v3/apps/403/distributions/", Assert.Single(handler.Requests).Uri.AbsolutePath);
            Assert.Contains("language=ru", handler.Requests[0].Uri.Query);
            Assert.Contains("limit=100", handler.Requests[0].Uri.Query);

            var d = Assert.Single(page.Results);
            Assert.Equal("Example.App_8wekyb3d8bbwe", d.PackageFamilyName);
            Assert.Equal("ru", d.Language);
            Assert.True(d.IsDefault);
            Assert.NotNull(d.LunaboxManifest);
            Assert.Equal("test", d.LunaboxManifest.Value<string>("package"));
            var dep = Assert.Single(d.Dependencies);
            Assert.Equal(12, dep.Id);
            Assert.Equal(210, dep.App);
            Assert.Equal("Microsoft.VCLibs.140.00", dep.AppTitle);
            Assert.True(dep.HasDownload);
            Assert.Equal("windows_10_mobile", dep.Platforms[0].Code);
        }

        [Fact]
        public async Task Addons_and_distribution_details_use_documented_routes()
        {
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{ ""count"": 1, ""next"": null, ""previous"": null, ""results"": [ { ""id"": 900, ""title"": ""Addon"", ""parent_app_id"": 403 } ] }");
            handler.EnqueueJson(@"{ ""id"": 17, ""version"": ""1.2"", ""has_download"": false, ""download_url"": null }");
            using var client = new LunaStoreClient(new InMemoryTokenStore(), handler);

            var addons = await client.GetAppAddonsAsync(403, 50, 10);
            var dist = await client.GetDistributionAsync(17);

            Assert.Equal("/v3/apps/403/addons/", handler.Requests[0].Uri.AbsolutePath);
            Assert.Contains("limit=50", handler.Requests[0].Uri.Query);
            Assert.Contains("offset=10", handler.Requests[0].Uri.Query);
            Assert.Equal(403, Assert.Single(addons.Results).ParentAppId);

            Assert.Equal("/v3/distributions/17/", handler.Requests[1].Uri.AbsolutePath);
            Assert.Equal("1.2", dist.Version);
            Assert.False(dist.HasDownload);
        }

        [Fact]
        public async Task Notifications_support_page_limit_and_unread_count()
        {
            var store = new InMemoryTokenStore();
            store.Seed("a1", null);
            var handler = new FakeHttpHandler();
            handler.EnqueueJson(@"{
                ""count"": 25,
                ""next"": ""https://api.lunastore.app/v3/me/notifications/?page=2&limit=10"",
                ""previous"": null,
                ""results"": [ { ""id"": 68, ""title"": ""Published"", ""content"": ""Luna"", ""type"": ""success"", ""read_at"": null } ],
                ""unread_count"": 7
            }");
            handler.EnqueueStatus(HttpStatusCode.NoContent);
            using var client = new LunaStoreClient(store, handler);

            var page = await client.GetNotificationsAsync(2, 10);
            await client.MarkAllNotificationsReadAsync();

            Assert.Equal("/v3/me/notifications/", handler.Requests[0].Uri.AbsolutePath);
            Assert.Contains("page=2", handler.Requests[0].Uri.Query);
            Assert.Contains("limit=10", handler.Requests[0].Uri.Query);
            Assert.Equal(25, page.Count);
            Assert.Equal(7, page.UnreadCount);
            Assert.Null(page.Results[0].ReadAt);

            Assert.Equal(HttpMethod.Post, handler.Requests[1].Method);
            Assert.Equal("/v3/me/notifications/mark-all-read/", handler.Requests[1].Uri.AbsolutePath);
            Assert.Null(handler.Requests[1].Body);
        }
    }
}
