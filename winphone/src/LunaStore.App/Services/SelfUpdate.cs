using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Windows.ApplicationModel;
using Windows.System;

namespace LunaStore.App.Services
{
    public static class SelfUpdate
    {
        public static async Task<SelfUpdateInfo> CheckAsync()
        {
            var client = new System.Net.Http.HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("LunaStore-WinPhone");
            var json = await client.GetStringAsync("https://api.github.com/repos/timinside/lunastoreClient/releases/latest");
            var obj = JObject.Parse(json);
            var tag = (obj["tag_name"] ?? string.Empty).ToString().TrimStart('v', 'V');
            var current = Package.Current.Id.Version;
            var currentText = current.Major + "." + current.Minor + "." + current.Build + "." + current.Revision;
            if (string.IsNullOrWhiteSpace(tag) || !IsNewer(tag, currentText))
            {
                return null;
            }

            var arch = Package.Current.Id.Architecture.ToString().ToLowerInvariant();
            var assets = obj["assets"] as JArray;
            string url = null;
            if (assets != null)
            {
                foreach (var asset in assets.OfType<JObject>())
                {
                    var name = (asset["name"] ?? string.Empty).ToString().ToLowerInvariant();
                    if (name.Contains(arch) && name.EndsWith(".appx"))
                    {
                        url = (asset["browser_download_url"] ?? string.Empty).ToString();
                        break;
                    }
                }
            }

            return new SelfUpdateInfo { Version = tag, Url = url };
        }

        static bool IsNewer(string remote, string local)
        {
            Version r;
            Version l;
            if (!Version.TryParse(Normalize(remote), out r)) return false;
            if (!Version.TryParse(Normalize(local), out l)) return true;
            return r > l;
        }

        static string Normalize(string value)
        {
            var parts = (value ?? string.Empty).Split('.');
            if (parts.Length == 3) return value + ".0";
            if (parts.Length == 2) return value + ".0.0";
            if (parts.Length == 1) return value + ".0.0.0";
            return value;
        }
    }

    public sealed class SelfUpdateInfo
    {
        public string Version { get; set; }
        public string Url { get; set; }
    }
}
