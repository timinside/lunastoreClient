using System;
using LunaStore.Core.Models;

namespace LunaStore.Core
{
    public sealed class LunaStoreException : Exception
    {
        public LunaStoreException(int statusCode, V3Problem problem, string responseBody, TimeSpan? retryAfter)
            : base(problem?.Detail ?? problem?.Title ?? "LunaStore request failed.")
        {
            StatusCode = statusCode;
            Problem = problem;
            ResponseBody = responseBody;
            RetryAfter = retryAfter;
        }

        public int StatusCode { get; }

        public string Code => Problem?.Code;

        public V3Problem Problem { get; }

        public string ResponseBody { get; }

        public TimeSpan? RetryAfter { get; }
    }
}
