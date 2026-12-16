using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LunaStore.Core.Models;
using Newtonsoft.Json;

namespace LunaStore.Core
{
    public sealed class LunaStoreClient : IDisposable
    {
        public const string DefaultBaseUrl = "https://api.lunastore.app";

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore,
        };

        private readonly HttpClient _http;
        private readonly ITokenStore _tokens;
        private readonly SemaphoreSlim _refreshLock = new SemaphoreSlim(1, 1);
        private readonly Uri _baseUri;

        public LunaStoreClient(ITokenStore tokens = null, HttpMessageHandler handler = null, string baseUrl = DefaultBaseUrl)
        {
            _tokens = tokens ?? new NullTokenStore();
            _baseUri = new Uri((baseUrl ?? DefaultBaseUrl).TrimEnd('/') + "/");
            var ownsHandler = handler == null;
            var httpHandler = handler ?? new HttpClientHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            _http = new HttpClient(httpHandler, ownsHandler)
            {
                Timeout = TimeSpan.FromSeconds(30),
            };
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/problem+json"));
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("LunaStoreWinPhone/0.1");
        }

        public bool IsAuthenticated => !string.IsNullOrEmpty(_tokens.AccessToken);

        public string Language { get; set; }

        public Task<Health> GetHealthAsync(CancellationToken cancellationToken = default)
        {
            return SendAsync<Health>(HttpMethod.Get, "/v3/health/", null, false, cancellationToken);
        }

        public Task<Page<V3Platform>> GetPlatformsAsync(int limit = 100, int offset = 0, CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Platform>>(HttpMethod.Get, WithQuery("/v3/platforms/", query), null, false, cancellationToken);
        }

        public Task<V3Platform> GetPlatformAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3Platform>(HttpMethod.Get, IdPath("/v3/platforms/", id), null, false, cancellationToken);
        }

        public Task<Page<V3Category>> GetCategoriesAsync(int limit = 20, int offset = 0, CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Category>>(HttpMethod.Get, WithQuery("/v3/categories/", query), null, false, cancellationToken);
        }

        public Task<V3Category> GetCategoryAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3Category>(HttpMethod.Get, IdPath("/v3/categories/", id), null, false, cancellationToken);
        }

        public Task<Page<V3Application>> GetCategoryAppsAsync(
            long categoryId,
            string platform = null,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(platform))
            {
                query["platform"] = platform;
            }
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Application>>(
                HttpMethod.Get,
                WithQuery(IdPath("/v3/categories/", categoryId) + "apps/", query),
                null,
                false,
                cancellationToken);
        }

        public Task<Page<V3Application>> GetAppsAsync(AppQuery query, CancellationToken cancellationToken = default)
        {
            query = query ?? new AppQuery();
            var values = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(query.Q))
            {
                values["q"] = query.Q;
            }
            if (query.Category.HasValue)
            {
                values["category"] = query.Category.Value.ToString(CultureInfo.InvariantCulture);
            }
            if (query.Author.HasValue)
            {
                values["author"] = query.Author.Value.ToString(CultureInfo.InvariantCulture);
            }
            if (!string.IsNullOrEmpty(query.Platform))
            {
                values["platform"] = query.Platform;
            }
            if (query.FreeOnly)
            {
                values["is_free"] = "true";
            }
            if (query.IncludePrivate)
            {
                values["include_private"] = "true";
            }
            AddLimitOffset(values, query.Limit, query.Offset);
            return SendAsync<Page<V3Application>>(HttpMethod.Get, WithQuery("/v3/apps/", values), null, false, cancellationToken);
        }

        public Task<V3Application> GetAppAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3Application>(HttpMethod.Get, IdPath("/v3/apps/", id), null, false, cancellationToken);
        }

        public Task<Page<V3Distribution>> GetAppDistributionsAsync(
            long appId,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Distribution>>(
                HttpMethod.Get,
                WithQuery(IdPath("/v3/apps/", appId) + "distributions/", query),
                null,
                false,
                cancellationToken);
        }

        public Task<Page<V3Review>> GetAppReviewsAsync(
            long appId,
            string ordering = null,
            int? rating = null,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(ordering))
            {
                query["ordering"] = ordering;
            }
            if (rating.HasValue)
            {
                query["rating"] = rating.Value.ToString(CultureInfo.InvariantCulture);
            }
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Review>>(
                HttpMethod.Get,
                WithQuery(IdPath("/v3/apps/", appId) + "reviews/", query),
                null,
                false,
                cancellationToken);
        }

        public Task<Suggestion> GetSuggestionsAsync(
            string query,
            string type = "all",
            int limit = 8,
            CancellationToken cancellationToken = default)
        {
            var values = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(query))
            {
                values["q"] = query;
            }
            if (!string.IsNullOrEmpty(type))
            {
                values["type"] = type;
            }
            if (limit > 0)
            {
                values["limit"] = limit.ToString(CultureInfo.InvariantCulture);
            }
            return SendAsync<Suggestion>(HttpMethod.Get, WithQuery("/v3/search/suggestions/", values), null, false, cancellationToken);
        }

        public Task<Page<V3User>> GetUsersAsync(
            string query = null,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var values = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(query))
            {
                values["q"] = query;
            }
            AddLimitOffset(values, limit, offset);
            return SendAsync<Page<V3User>>(HttpMethod.Get, WithQuery("/v3/users/", values), null, false, cancellationToken);
        }

        public Task<V3User> GetUserAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3User>(HttpMethod.Get, IdPath("/v3/users/", id), null, false, cancellationToken);
        }

        public Task<Page<V3Review>> GetUserReviewsAsync(long userId, int limit = 20, int offset = 0, CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Review>>(HttpMethod.Get, WithQuery(IdPath("/v3/users/", userId) + "reviews/", query), null, false, cancellationToken);
        }

        public Task<Page<V3Review>> GetMyReviewsAsync(int limit = 20, int offset = 0, CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Review>>(HttpMethod.Get, WithQuery("/v3/me/reviews/", query), null, true, cancellationToken);
        }

        public Task<V3Me> GetMeAsync(CancellationToken cancellationToken = default)
        {
            return SendAsync<V3Me>(HttpMethod.Get, "/v3/me/", null, true, cancellationToken);
        }

        public Task<Page<V3Collection>> GetCollectionsAsync(
            long? userId = null,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            if (userId.HasValue)
            {
                query["user_id"] = userId.Value.ToString(CultureInfo.InvariantCulture);
            }
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Collection>>(HttpMethod.Get, WithQuery("/v3/collections/", query), null, true, cancellationToken);
        }

        public Task<V3Collection> GetCollectionAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3Collection>(HttpMethod.Get, IdPath("/v3/collections/", id), null, true, cancellationToken);
        }

        public Task<V3Collection> CreateCollectionAsync(string title, string description, bool isPublic, CancellationToken cancellationToken = default)
        {
            var request = new CollectionWrite
            {
                Title = title,
                Description = description,
                IsPublic = isPublic
            };
            return SendAsync<V3Collection>(HttpMethod.Post, "/v3/collections/", request, true, cancellationToken);
        }

        public Task<Page<V3Application>> GetCollectionAppsAsync(
            long collectionId,
            int limit = 20,
            int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            AddLimitOffset(query, limit, offset);
            return SendAsync<Page<V3Application>>(
                HttpMethod.Get,
                WithQuery(IdPath("/v3/collections/", collectionId) + "apps/", query),
                null,
                true,
                cancellationToken);
        }

        public Task<V3CollectionMembership> AddCollectionAppAsync(
            long collectionId,
            long appId,
            CancellationToken cancellationToken = default)
        {
            return SendAsync<V3CollectionMembership>(
                HttpMethod.Put,
                IdPath("/v3/collections/", collectionId) + "apps/" + appId.ToString(CultureInfo.InvariantCulture) + "/",
                null,
                true,
                cancellationToken);
        }

        public Task RemoveCollectionAppAsync(long collectionId, long appId, CancellationToken cancellationToken = default)
        {
            return SendAsync(
                HttpMethod.Delete,
                IdPath("/v3/collections/", collectionId) + "apps/" + appId.ToString(CultureInfo.InvariantCulture) + "/",
                null,
                true,
                cancellationToken);
        }

        public Task<V3CollectionMembership> LikeAsync(long appId, CancellationToken cancellationToken = default)
        {
            return SendAsync<V3CollectionMembership>(
                HttpMethod.Put,
                IdPath("/v3/me/likes/", appId),
                null,
                true,
                cancellationToken);
        }

        public Task UnlikeAsync(long appId, CancellationToken cancellationToken = default)
        {
            return SendAsync(HttpMethod.Delete, IdPath("/v3/me/likes/", appId), null, true, cancellationToken);
        }

        public async Task<TokenPair> LoginAsync(
            string username,
            string password,
            string totpCode = null,
            CancellationToken cancellationToken = default)
        {
            var request = new LoginRequest
            {
                Username = username,
                Password = password,
                TotpCode = totpCode,
            };
            var pair = await SendPublicAsync<TokenPair>(HttpMethod.Post, "/v3/auth/token/", request, cancellationToken).ConfigureAwait(false);
            if (pair == null || string.IsNullOrEmpty(pair.Access) || string.IsNullOrEmpty(pair.Refresh))
            {
                throw new InvalidOperationException("The token endpoint returned an empty token pair.");
            }
            _tokens.Save(pair.Access, pair.Refresh);
            return pair;
        }

        public async Task<TokenPair> RefreshAsync(CancellationToken cancellationToken = default)
        {
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await RefreshLockedAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        public async Task LogoutAsync(CancellationToken cancellationToken = default)
        {
            var refresh = _tokens.RefreshToken;
            try
            {
                if (!string.IsNullOrEmpty(refresh))
                {
                    await SendPublicAsync(
                        HttpMethod.Post,
                        "/v3/auth/token/revoke/",
                        new RefreshRequest { Refresh = refresh },
                        cancellationToken).ConfigureAwait(false);
                }
            }
            catch (LunaStoreException)
            {
            }
            catch (HttpRequestException)
            {
            }
            finally
            {
                _tokens.Clear();
            }
        }

        public Task<NotificationPage> GetNotificationsAsync(
            int page = 1,
            int limit = 20,
            CancellationToken cancellationToken = default)
        {
            var query = new Dictionary<string, string>();
            if (page > 0)
            {
                query["page"] = page.ToString(CultureInfo.InvariantCulture);
            }
            if (limit > 0)
            {
                query["limit"] = limit.ToString(CultureInfo.InvariantCulture);
            }
            return SendAsync<NotificationPage>(HttpMethod.Get, WithQuery("/v3/me/notifications/", query), null, true, cancellationToken);
        }

        public Task MarkAllNotificationsReadAsync(CancellationToken cancellationToken = default)
        {
            return SendAsync(HttpMethod.Post, "/v3/me/notifications/mark-all-read/", null, true, cancellationToken);
        }

        public Task MarkNotificationReadAsync(long id, CancellationToken cancellationToken = default)
        {
            return SendAsync(HttpMethod.Post, IdPath("/v3/me/notifications/", id) + "read/", null, true, cancellationToken);
        }

        public Task<V3User> UpdateMeAsync(string username, string description, string website, string telegram, string discord, string openVk, CancellationToken cancellationToken = default)
        {
            var request = new ProfileWrite
            {
                Username = username,
                Description = description,
                Website = website,
                Telegram = telegram,
                Discord = discord,
                OpenVk = openVk
            };
            return SendAsync<V3User>(new HttpMethod("PATCH"), "/v3/me/", request, true, cancellationToken);
        }

        public Task<V3Review> UpsertReviewAsync(
            long appId,
            int rating,
            string text = null,
            CancellationToken cancellationToken = default)
        {
            var request = new ReviewWrite
            {
                Rating = rating,
                Text = text,
            };
            return SendAsync<V3Review>(
                HttpMethod.Put,
                IdPath("/v3/apps/", appId) + "reviews/me/",
                request,
                true,
                cancellationToken);
        }

        public Task DeleteReviewAsync(long appId, CancellationToken cancellationToken = default)
        {
            return SendAsync(
                HttpMethod.Delete,
                IdPath("/v3/apps/", appId) + "reviews/me/",
                null,
                true,
                cancellationToken);
        }

        public async Task<Uri> ResolveDownloadAsync(long distributionId, CancellationToken cancellationToken = default)
        {
            var path = IdPath("/v3/distributions/", distributionId) + "download/";
            var response = await SendRawAsync(HttpMethod.Get, path, null, true, cancellationToken).ConfigureAwait(false);
            using (response)
            {
                if (IsRedirect(response.StatusCode) && response.Headers.Location != null)
                {
                    var location = response.Headers.Location;
                    return location.IsAbsoluteUri ? location : new Uri(_baseUri, location);
                }
                if (response.IsSuccessStatusCode)
                {
                    return BuildUri(path);
                }
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                throw CreateException(response, text);
            }
        }

        public Task<Page<T>> GetPageAsync<T>(string url, CancellationToken cancellationToken = default)
        {
            return SendAsync<Page<T>>(HttpMethod.Get, url, null, false, cancellationToken);
        }

        public void Dispose()
        {
            _http.Dispose();
            _refreshLock.Dispose();
        }

        private async Task<TokenPair> RefreshLockedAsync(CancellationToken cancellationToken)
        {
            var refresh = _tokens.RefreshToken;
            if (string.IsNullOrEmpty(refresh))
            {
                throw new InvalidOperationException("No refresh token is available.");
            }
            TokenPair pair;
            try
            {
                pair = await SendPublicAsync<TokenPair>(
                    HttpMethod.Post,
                    "/v3/auth/token/refresh/",
                    new RefreshRequest { Refresh = refresh },
                    cancellationToken).ConfigureAwait(false);
            }
            catch (LunaStoreException)
            {
                _tokens.Clear();
                throw;
            }
            if (pair == null || string.IsNullOrEmpty(pair.Access) || string.IsNullOrEmpty(pair.Refresh))
            {
                _tokens.Clear();
                throw new InvalidOperationException("The token endpoint returned an empty token pair.");
            }
            _tokens.Save(pair.Access, pair.Refresh);
            return pair;
        }

        private async Task<bool> TryRefreshAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(_tokens.RefreshToken))
            {
                return false;
            }
            try
            {
                await RefreshAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (LunaStoreException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private async Task<HttpResponseMessage> SendRawAsync(
            HttpMethod method,
            string pathOrUrl,
            object body,
            bool authRequired,
            CancellationToken cancellationToken)
        {
            var hadToken = !string.IsNullOrEmpty(_tokens.AccessToken);
            var response = await ExecuteAsync(method, pathOrUrl, body, hadToken, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                return response;
            }

            if (string.IsNullOrEmpty(_tokens.RefreshToken))
            {
                if (authRequired)
                {
                    var problemText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var problem = CreateException(response, problemText);
                    response.Dispose();
                    throw problem;
                }
                if (hadToken)
                {
                    response.Dispose();
                    return await ExecuteAsync(method, pathOrUrl, body, false, cancellationToken).ConfigureAwait(false);
                }
                return response;
            }

            response.Dispose();
            if (await TryRefreshAsync(cancellationToken).ConfigureAwait(false))
            {
                return await ExecuteAsync(method, pathOrUrl, body, true, cancellationToken).ConfigureAwait(false);
            }

            response = await ExecuteAsync(method, pathOrUrl, body, false, cancellationToken).ConfigureAwait(false);
            if (authRequired && response.StatusCode == HttpStatusCode.Unauthorized)
            {
                var problemText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                var problem = CreateException(response, problemText);
                response.Dispose();
                throw problem;
            }
            return response;
        }

        private async Task<T> SendAsync<T>(
            HttpMethod method,
            string pathOrUrl,
            object body,
            bool authRequired,
            CancellationToken cancellationToken)
        {
            var response = await SendRawAsync(method, pathOrUrl, body, authRequired, cancellationToken).ConfigureAwait(false);
            using (response)
            {
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw CreateException(response, text);
                }
                if (string.IsNullOrEmpty(text))
                {
                    return default(T);
                }
                return JsonConvert.DeserializeObject<T>(text, JsonSettings);
            }
        }

        private async Task SendAsync(
            HttpMethod method,
            string pathOrUrl,
            object body,
            bool authRequired,
            CancellationToken cancellationToken)
        {
            var response = await SendRawAsync(method, pathOrUrl, body, authRequired, cancellationToken).ConfigureAwait(false);
            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                throw CreateException(response, text);
            }
        }

        private async Task<T> SendPublicAsync<T>(
            HttpMethod method,
            string pathOrUrl,
            object body,
            CancellationToken cancellationToken)
        {
            var response = await ExecuteAsync(method, pathOrUrl, body, false, cancellationToken).ConfigureAwait(false);
            using (response)
            {
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    throw CreateException(response, text);
                }
                if (string.IsNullOrEmpty(text))
                {
                    return default(T);
                }
                return JsonConvert.DeserializeObject<T>(text, JsonSettings);
            }
        }

        private async Task SendPublicAsync(
            HttpMethod method,
            string pathOrUrl,
            object body,
            CancellationToken cancellationToken)
        {
            var response = await ExecuteAsync(method, pathOrUrl, body, false, cancellationToken).ConfigureAwait(false);
            using (response)
            {
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
                var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                throw CreateException(response, text);
            }
        }

        private async Task<HttpResponseMessage> ExecuteAsync(
            HttpMethod method,
            string pathOrUrl,
            object body,
            bool includeAuth,
            CancellationToken cancellationToken)
        {
            var uri = BuildUri(pathOrUrl);
            var request = new HttpRequestMessage(method, uri);
            if (!string.IsNullOrWhiteSpace(Language))
            {
                request.Headers.TryAddWithoutValidation("Accept-Language", Language);
            }
            if (includeAuth
                && !string.IsNullOrEmpty(_tokens.AccessToken)
                && string.Equals(
                    uri.GetComponents(UriComponents.SchemeAndServer, UriFormat.Unescaped),
                    _baseUri.GetComponents(UriComponents.SchemeAndServer, UriFormat.Unescaped),
                    StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokens.AccessToken);
            }
            if (body != null)
            {
                var json = JsonConvert.SerializeObject(body, JsonSettings);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }
            try
            {
                return await _http
                    .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                request.Dispose();
            }
        }

        private Uri BuildUri(string pathOrUrl)
        {
            if (Uri.TryCreate(pathOrUrl, UriKind.Absolute, out var absolute))
            {
                return absolute;
            }
            return new Uri(_baseUri, pathOrUrl);
        }

        private static bool IsRedirect(HttpStatusCode statusCode)
        {
            return statusCode == HttpStatusCode.MovedPermanently
                || statusCode == HttpStatusCode.Found
                || statusCode == HttpStatusCode.SeeOther
                || statusCode == HttpStatusCode.TemporaryRedirect
                || (int)statusCode == 308;
        }

        private static string IdPath(string prefix, long id)
        {
            return prefix + id.ToString(CultureInfo.InvariantCulture) + "/";
        }

        private static void AddLimitOffset(Dictionary<string, string> query, int limit, int offset)
        {
            if (limit > 0)
            {
                query["limit"] = limit.ToString(CultureInfo.InvariantCulture);
            }
            if (offset > 0)
            {
                query["offset"] = offset.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static string WithQuery(string path, Dictionary<string, string> values)
        {
            if (values == null || values.Count == 0)
            {
                return path;
            }
            var builder = new StringBuilder(path);
            var separator = '?';
            foreach (var pair in values)
            {
                if (string.IsNullOrEmpty(pair.Value))
                {
                    continue;
                }
                builder.Append(separator);
                builder.Append(Uri.EscapeDataString(pair.Key));
                builder.Append('=');
                builder.Append(Uri.EscapeDataString(pair.Value));
                separator = '&';
            }
            return builder.ToString();
        }

        private static LunaStoreException CreateException(HttpResponseMessage response, string responseBody)
        {
            V3Problem problem = null;
            if (!string.IsNullOrEmpty(responseBody))
            {
                try
                {
                    problem = JsonConvert.DeserializeObject<V3Problem>(responseBody, JsonSettings);
                }
                catch (JsonException)
                {
                }
            }
            TimeSpan? retryAfter = null;
            var retryHeader = response.Headers.RetryAfter;
            if (retryHeader != null)
            {
                if (retryHeader.Delta.HasValue)
                {
                    retryAfter = retryHeader.Delta;
                }
                else if (retryHeader.Date.HasValue)
                {
                    var delta = retryHeader.Date.Value - DateTimeOffset.UtcNow;
                    retryAfter = delta > TimeSpan.Zero ? delta : TimeSpan.Zero;
                }
            }
            return new LunaStoreException((int)response.StatusCode, problem, responseBody, retryAfter);
        }

        private sealed class NullTokenStore : ITokenStore
        {
            public string AccessToken => null;

            public string RefreshToken => null;

            public void Save(string access, string refresh)
            {
            }

            public void Clear()
            {
            }
        }
    }
}
