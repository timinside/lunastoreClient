using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace LunaStore.Core.Tests
{
    internal sealed class FakeHttpHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses =
            new Queue<Func<HttpRequestMessage, HttpResponseMessage>>();

        public List<RequestRecord> Requests { get; } = new List<RequestRecord>();

        public void Enqueue(Func<HttpRequestMessage, HttpResponseMessage> response)
        {
            _responses.Enqueue(response);
        }

        public void EnqueueJson(
            string json,
            HttpStatusCode status = HttpStatusCode.OK,
            TimeSpan? retryAfter = null)
        {
            Enqueue(request =>
            {
                var response = new HttpResponseMessage(status)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
                if (retryAfter.HasValue)
                {
                    response.Headers.RetryAfter = new RetryConditionHeaderValue(retryAfter.Value);
                }
                return response;
            });
        }

        public void EnqueueStatus(HttpStatusCode status)
        {
            Enqueue(request => new HttpResponseMessage(status));
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var body = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var authorization = request.Headers.Authorization;
            Requests.Add(new RequestRecord(
                request.Method,
                request.RequestUri,
                authorization == null ? null : authorization.Scheme + " " + authorization.Parameter,
                body));
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("No response queued for " + request.RequestUri);
            }
            return _responses.Dequeue()(request);
        }
    }

    internal sealed class RequestRecord
    {
        public RequestRecord(HttpMethod method, Uri uri, string authorization, string body)
        {
            Method = method;
            Uri = uri;
            Authorization = authorization;
            Body = body;
        }

        public HttpMethod Method { get; }

        public Uri Uri { get; }

        public string Authorization { get; }

        public string Body { get; }
    }

    internal sealed class InMemoryTokenStore : ITokenStore
    {
        public string AccessToken { get; private set; }

        public string RefreshToken { get; private set; }

        public void Save(string access, string refresh)
        {
            AccessToken = access;
            RefreshToken = refresh;
        }

        public void Clear()
        {
            AccessToken = null;
            RefreshToken = null;
        }

        public void Seed(string access, string refresh)
        {
            AccessToken = access;
            RefreshToken = refresh;
        }
    }
}
