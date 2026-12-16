using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Management.Deployment;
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

            if (method == "3")
            {
                return await InstallByPackageManagerAsync(url, status);
            }

            await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
            return Strings.Get("SelfUpdateReady");
        }

        static async Task<string> InstallByPackageManagerAsync(string url, Action<string> status)
        {
            var file = await DownloadPackageAsync(url);
            var pm = new PackageManager();
            var op = pm.AddPackageAsync(new Uri(file.Path), null, DeploymentOptions.None);
            var result = await op;
            if (string.IsNullOrEmpty(result.ErrorText)) return Strings.Get("SelfUpdateInstalled");
            throw new Exception(FormatInstallError(result.ErrorText, result.ExtendedErrorCode));
        }

        static async Task<StorageFile> DownloadPackageAsync(string url)
        {
            var client = new System.Net.Http.HttpClient();
            var bytes = await client.GetByteArrayAsync(url);
            var name = Path.GetFileName(new Uri(url).LocalPath);
            if (string.IsNullOrWhiteSpace(name) || !name.Contains(".")) name = "update.appx";
            var folder = ApplicationData.Current.TemporaryFolder;
            var file = await folder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            await FileIO.WriteBytesAsync(file, bytes);
            return file;
        }

        static string FormatInstallError(string errorText, Exception extended)
        {
            var text = (errorText ?? string.Empty).Trim();
            var names = new List<string>();
            foreach (Match m in Regex.Matches(text, "\"([^\"]+)\""))
            {
                var v = m.Groups[1].Value;
                if (v.IndexOf("VCLibs", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf(".NET", StringComparison.OrdinalIgnoreCase) >= 0 || v.IndexOf("Framework", StringComparison.OrdinalIgnoreCase) >= 0 || v.EndsWith(".appx", StringComparison.OrdinalIgnoreCase) || v.EndsWith(".appxbundle", StringComparison.OrdinalIgnoreCase))
                    names.Add(v);
            }
            if (names.Count > 0)
            {
                var missing = new List<string>();
                var pm = new PackageManager();
                foreach (var n in names.Distinct())
                {
                    bool installed = false;
                    try
                    {
                        var found = pm.FindPackagesForUser(string.Empty, n);
                        installed = found != null && found.Any();
                    }
                    catch { }
                    if (!installed) missing.Add(n);
                }
                if (missing.Count > 0)
                    return "Install failed: " + string.Join(", ", missing) + (missing.Count == 1 ? " is not installed in system." : " are not installed in system.");
            }
            if (text.Length == 0 && extended != null) text = extended.Message;
            return text.Length > 0 ? text : "Install failed.";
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
