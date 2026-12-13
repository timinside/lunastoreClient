using System.Collections.Generic;
using Newtonsoft.Json;

namespace LunaStore.Core.Models
{
    public sealed class Page<T>
    {
        [JsonProperty("count")]
        public int Count { get; set; }

        [JsonProperty("next")]
        public string Next { get; set; }

        [JsonProperty("previous")]
        public string Previous { get; set; }

        [JsonProperty("results")]
        public List<T> Results { get; set; } = new List<T>();
    }

    public sealed class V3Problem
    {
        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("status")]
        public int Status { get; set; }

        [JsonProperty("detail")]
        public string Detail { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("errors")]
        public List<ProblemError> Errors { get; set; }
    }

    public sealed class ProblemError
    {
        [JsonProperty("path")]
        public string Path { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }
    }

    public sealed class Health
    {
        [JsonProperty("status")]
        public string Status { get; set; }
    }
}
