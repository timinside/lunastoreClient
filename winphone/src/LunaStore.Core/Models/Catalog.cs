using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LunaStore.Core.Models
{
    public sealed class V3Platform
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public sealed class V3Category
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("description_en")]
        public string DescriptionEn { get; set; }

        [JsonProperty("icon_url")]
        public string IconUrl { get; set; }

        [JsonProperty("banner_url")]
        public string BannerUrl { get; set; }
    }

    public sealed class V3User
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("telegram")]
        public string Telegram { get; set; }

        [JsonProperty("discord")]
        public string Discord { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("description_en")]
        public string DescriptionEn { get; set; }

        [JsonProperty("website")]
        public string Website { get; set; }

        [JsonProperty("openvk")]
        public string OpenVk { get; set; }

        [JsonProperty("avatar_url")]
        public string AvatarUrl { get; set; }

        [JsonProperty("is_developer")]
        public bool IsDeveloper { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }
    }

    public sealed class V3Application
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("is_private")]
        public bool IsPrivate { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("description_en")]
        public string DescriptionEn { get; set; }

        [JsonProperty("original_author")]
        public string OriginalAuthor { get; set; }

        [JsonProperty("slogan")]
        public string Slogan { get; set; }

        [JsonProperty("slogan_en")]
        public string SloganEn { get; set; }

        [JsonProperty("price")]
        public int? Price { get; set; }

        [JsonProperty("requirements")]
        public string Requirements { get; set; }

        [JsonProperty("requirements_en")]
        public string RequirementsEn { get; set; }

        [JsonProperty("screenshot_urls")]
        public List<string> ScreenshotUrls { get; set; } = new List<string>();

        [JsonProperty("developer_site")]
        public string DeveloperSite { get; set; }

        [JsonProperty("icon_url")]
        public string IconUrl { get; set; }

        [JsonProperty("user")]
        public V3User User { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("platforms")]
        public List<V3Platform> Platforms { get; set; } = new List<V3Platform>();

        [JsonProperty("categories")]
        public List<V3Category> Categories { get; set; } = new List<V3Category>();

        [JsonProperty("rating")]
        public double Rating { get; set; }

        [JsonProperty("reviews_count")]
        public int ReviewsCount { get; set; }

        [JsonProperty("allow_reviews")]
        public bool AllowReviews { get; set; }

        [JsonProperty("is_demo")]
        public bool IsDemo { get; set; }

        [JsonProperty("is_under_dmca")]
        public bool IsUnderDmca { get; set; }

        [JsonProperty("has_addons")]
        public bool HasAddons { get; set; }

        [JsonProperty("parent_app_id")]
        public long? ParentAppId { get; set; }

        [JsonProperty("is_official_publisher")]
        public bool IsOfficialPublisher { get; set; }

        [JsonProperty("is_official")]
        public bool IsOfficial { get; set; }

        [JsonProperty("in_collection")]
        public bool InCollection { get; set; }

        [JsonProperty("is_liked")]
        public bool IsLiked { get; set; }

        [JsonProperty("collection_ids")]
        public List<long> CollectionIds { get; set; } = new List<long>();
    }

    public sealed class V3Distribution
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("app")]
        public long App { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("download_url")]
        public string DownloadUrl { get; set; }

        [JsonProperty("has_download")]
        public bool HasDownload { get; set; }

        [JsonProperty("published")]
        public DateTimeOffset? Published { get; set; }

        [JsonProperty("platform")]
        public V3Platform Platform { get; set; }

        [JsonProperty("platforms")]
        public List<V3Platform> Platforms { get; set; } = new List<V3Platform>();

        [JsonProperty("changelog")]
        public string Changelog { get; set; }

        [JsonProperty("release_description")]
        public string ReleaseDescription { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }

        [JsonProperty("package_family_name")]
        public string PackageFamilyName { get; set; }

        [JsonProperty("dependencies")]
        public List<V3DistributionDependency> Dependencies { get; set; } = new List<V3DistributionDependency>();

        [JsonProperty("lunabox_manifest")]
        public JToken LunaboxManifest { get; set; }

        [JsonProperty("language")]
        public string Language { get; set; }

        [JsonProperty("is_default")]
        public bool IsDefault { get; set; }
    }

    public sealed class V3DistributionDependency
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("app")]
        public long App { get; set; }

        [JsonProperty("app_title")]
        public string AppTitle { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("package_family_name")]
        public string PackageFamilyName { get; set; }

        [JsonProperty("download_url")]
        public string DownloadUrl { get; set; }

        [JsonProperty("has_download")]
        public bool HasDownload { get; set; }

        [JsonProperty("platforms")]
        public List<V3Platform> Platforms { get; set; } = new List<V3Platform>();
    }

    public sealed class V3Review
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("app_id")]
        public long AppId { get; set; }

        [JsonProperty("user")]
        public V3User User { get; set; }

        [JsonProperty("rating")]
        public int Rating { get; set; }

        [JsonProperty("text")]
        public string Text { get; set; }

        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("developer_reply")]
        public string DeveloperReply { get; set; }

        [JsonProperty("developer_reply_at")]
        public DateTimeOffset? DeveloperReplyAt { get; set; }

        [JsonProperty("developer_reply_by")]
        public V3User DeveloperReplyBy { get; set; }

        [JsonProperty("created_at")]
        public DateTimeOffset? CreatedAt { get; set; }

        [JsonProperty("updated_at")]
        public DateTimeOffset? UpdatedAt { get; set; }
    }

    public sealed class V3Collection
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("description_en")]
        public string DescriptionEn { get; set; }

        [JsonProperty("owner")]
        public V3User Owner { get; set; }

        [JsonProperty("is_system")]
        public bool IsSystem { get; set; }

        [JsonProperty("is_public")]
        public bool IsPublic { get; set; }

        [JsonProperty("created_at")]
        public DateTimeOffset? CreatedAt { get; set; }

        [JsonProperty("updated_at")]
        public DateTimeOffset? UpdatedAt { get; set; }

        [JsonProperty("items_count")]
        public int ItemsCount { get; set; }

        [JsonProperty("mosaic_icons")]
        public List<string> MosaicIcons { get; set; } = new List<string>();
    }

    public sealed class V3CollectionMembership
    {
        [JsonProperty("collection_id")]
        public long? CollectionId { get; set; }

        [JsonProperty("app_id")]
        public long AppId { get; set; }

        [JsonProperty("in_collection")]
        public bool InCollection { get; set; }

        [JsonProperty("is_liked")]
        public bool IsLiked { get; set; }

        [JsonProperty("collection_ids")]
        public List<long> CollectionIds { get; set; } = new List<long>();
    }

    public sealed class Suggestion
    {
        [JsonProperty("apps")]
        public List<AppSuggestion> Apps { get; set; } = new List<AppSuggestion>();

        [JsonProperty("users")]
        public List<UserSuggestion> Users { get; set; } = new List<UserSuggestion>();
    }

    public sealed class AppSuggestion
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("icon_url")]
        public string IconUrl { get; set; }
    }

    public sealed class UserSuggestion
    {
        [JsonProperty("id")]
        public long Id { get; set; }

        [JsonProperty("username")]
        public string Username { get; set; }

        [JsonProperty("avatar_url")]
        public string AvatarUrl { get; set; }
    }
}
