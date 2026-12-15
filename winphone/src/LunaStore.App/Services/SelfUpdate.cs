using System;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
using Windows.Security.Cryptography.Certificates;

namespace LunaStore.App.Services
{
    sealed class SelfUpdateInfo
    {
        public string Version { get; set; }
        public string Url { get; set; }
        public string Name { get; set; }
    }

    static class SelfUpdate
    {
        public const long AppId = 958;

        public static async Task<SelfUpdateInfo> CheckAsync()
        {
            var dists = await App.Client.GetAppDistributionsAsync(AppId, 100);
            var dist = dists.Results.Where(d => d.HasDownload).OrderByDescending(d => d.Id).FirstOrDefault();
            if (dist == null) return null;
            var current = Package.Current.Id.Version;
            var cur = current.Major + "." + current.Minor + "." + current.Build;
            var ver = (dist.Version ?? string.Empty).Trim().TrimStart('v', 'V');
            if (ver.Length > 0 && string.Equals(ver, cur, StringComparison.OrdinalIgnoreCase)) return null;
            var url = dist.DownloadUrl;
            if (string.IsNullOrWhiteSpace(url)) url = "https://lunastore.app/app.php?id=" + AppId;
            return new SelfUpdateInfo { Version = ver.Length > 0 ? ver : dist.Id.ToString(), Url = url, Name = "LunaStore" };
        }

        public static async Task<string> DownloadAndInstallAsync(string url, string method, string code, Action<string> status)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(Strings.Get("SelfUpdateNoAsset"));
            }

            await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
            return Strings.Get("SelfUpdateReady");
        }
        static async Task InstallByDevicePortalAsync(StorageFile file, string code)
        {
            var filter = new HttpBaseProtocolFilter();
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Expired);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.Untrusted);
            filter.IgnorableServerCertificateErrors.Add(ChainValidationResult.InvalidName);
            var client = new HttpClient(filter);
            var token = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes((code ?? string.Empty) + ":" + (code ?? string.Empty)));
            client.DefaultRequestHeaders.Authorization = new Windows.Web.Http.Headers.HttpCredentialsHeaderValue("Basic", token);
            var content = new HttpMultipartFormDataContent();
            var stream = await file.OpenReadAsync();
            content.Add(new HttpStreamContent(stream), "package", file.Name);
            var response = await client.PostAsync(new Uri("https://127.0.0.1/api/app/packagemanager/package"), content);
            var body = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(string.IsNullOrWhiteSpace(body) ? response.StatusCode.ToString() : body);
            }
        }
    }
}
