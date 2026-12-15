using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace LunaStore.Core.Models
{
    public sealed class TokenPair
    {
        [JsonProperty("access")]
        public string Access { get; set; }

        [JsonProperty("refresh")]
        public string Refresh { get; set; }
    }

    public sealed class V3Me
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("avatar_url")]
        public string AvatarUrl { get; set; }

        [JsonProperty("is_developer")]
        public bool IsDeveloper { get; set; }
    }

    public sealed class Notification
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("content")]
        public string Content { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("created_at")]
        public DateTimeOffset? CreatedAt { get; set; }

        [JsonProperty("read_at")]
        public DateTimeOffset? ReadAt { get; set; }
    }

    public sealed class NotificationPage
    {
        [JsonProperty("count")]
        public int Count { get; set; }

        [JsonProperty("next")]
        public string Next { get; set; }

        [JsonProperty("previous")]
        public string Previous { get; set; }

        [JsonProperty("results")]
        public List<Notification> Results { get; set; } = new List<Notification>();

        [JsonProperty("unread_count")]
        public int UnreadCount { get; set; }
    }

    public sealed class LoginRequest
    {
        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("password")]
        public string Password { get; set; }

        [JsonProperty("totp_code")]
        public string TotpCode { get; set; }
    }

    public sealed class RefreshRequest
    {
        [JsonProperty("refresh")]
        public string Refresh { get; set; }
    }

    public sealed class ReviewWrite
    {
        [JsonProperty("rating")]
        public int Rating { get; set; }

        [JsonProperty("text")]
        public string Text { get; set; }
    }

    public sealed class CollectionWrite
    {
        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("is_public")]
        public bool IsPublic { get; set; }
    }
}
