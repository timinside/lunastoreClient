using Windows.Storage;

namespace LunaStore.App.Services
{
    public static class Settings
    {
        static ApplicationDataContainer Store => ApplicationData.Current.LocalSettings;

        public static string Platform
        {
            get => Store.Values.TryGetValue("platform", out var value) ? (string)value : "windows_10_mobile";
            set => Store.Values["platform"] = value;
        }

        public static string Language
        {
            get => Store.Values.TryGetValue("language", out var value) ? (string)value : string.Empty;
            set => Store.Values["language"] = value;
        }

        public static bool LanguageChosen
        {
            get => Store.Values.TryGetValue("language_chosen", out var value) && value is bool b && b;
            set => Store.Values["language_chosen"] = value;
        }

        public static bool InstalledScanCompleted
        {
            get => Store.Values.TryGetValue("installed_scan_completed", out var value) && value is bool b && b;
            set => Store.Values["installed_scan_completed"] = value;
        }

        public static string InstalledPackagesJson
        {
            get => Store.Values.TryGetValue("installed_packages_json", out var value) ? (string)value : string.Empty;
            set => Store.Values["installed_packages_json"] = value ?? string.Empty;
        }

        public static string LastCatalogCheck
        {
            get => Store.Values.TryGetValue("last_catalog_check", out var value) ? (string)value : string.Empty;
            set => Store.Values["last_catalog_check"] = value;
        }

        public static string TimeFormat
        {
            get => Store.Values.TryGetValue("time_format", out var value) ? (string)value : "system";
            set => Store.Values["time_format"] = value;
        }

        public static string Theme
        {
            get => Store.Values.TryGetValue("theme", out var value) ? (string)value : "system";
            set => Store.Values["theme"] = value;
        }

        public static string DownloadHistory
        {
            get => Store.Values.TryGetValue("downloads", out var value) ? (string)value : string.Empty;
            set => Store.Values["downloads"] = value;
        }

        public static bool AllowIncompatibleDownloads
        {
            get => !Store.Values.TryGetValue("allow_incompatible", out var value) || !(value is bool b) || b;
            set => Store.Values["allow_incompatible"] = value;
        }

        public static bool AutoClearCache
        {
            get => !Store.Values.TryGetValue("auto_clear_cache", out var value) || !(value is bool b) || b;
            set => Store.Values["auto_clear_cache"] = value;
        }

        public static bool DebugEnabled
        {
            get => Store.Values.TryGetValue("debug", out var value) && value is bool b && b;
            set => Store.Values["debug"] = value;
        }

        public static string LastDebug
        {
            get => Store.Values.TryGetValue("last_debug", out var value) ? (string)value : string.Empty;
            set => Store.Values["last_debug"] = value;
        }

        public static bool SelfUpdateEnabled
        {
            get => true;
            set { }
        }

        public static string InstallMethod
        {
            get => Store.Values.TryGetValue("install_method", out var value) ? (string)value : "launch";
            set => Store.Values["install_method"] = value;
        }

        public static string ForceUpdateMethod
        {
            get => Store.Values.TryGetValue("force_update_method", out var value) ? (string)value : "3";
            set => Store.Values["force_update_method"] = value;
        }

        public static int MaxConcurrentDownloads
        {
            get
            {
                if (Store.Values.TryGetValue("max_downloads", out var value))
                {
                    int n;
                    if (value is int i) n = i;
                    else if (int.TryParse(value.ToString(), out i)) n = i;
                    else n = 2;
                    if (n < 1) n = 1;
                    if (n > 5) n = 5;
                    return n;
                }
                return 2;
            }
            set
            {
                var n = value;
                if (n < 1) n = 1;
                if (n > 5) n = 5;
                Store.Values["max_downloads"] = n;
            }
        }

        public static string ProfileDisplayMode
        {
            get => Store.Values.TryGetValue("profile_display", out var value) ? (string)value : "avatar";
            set => Store.Values["profile_display"] = value;
        }

        public static bool CheckUpdatesOnLaunch
        {
            get => !Store.Values.TryGetValue("upd_launch", out var value) || !(value is bool b) || b;
            set => Store.Values["upd_launch"] = value;
        }

        public static int UpdateCheckIntervalHours
        {
            get => Store.Values.TryGetValue("upd_hours", out var value) && value is int n ? n : 12;
            set => Store.Values["upd_hours"] = value;
        }

        public static string LastUpdateCheckUtc
        {
            get => Store.Values.TryGetValue("upd_last", out var value) ? (string)value : string.Empty;
            set => Store.Values["upd_last"] = value;
        }

        public static int NotificationCheckIntervalMinutes
        {
            get => Store.Values.TryGetValue("notif_min", out var value) && value is int n ? n : 30;
            set => Store.Values["notif_min"] = value;
        }

        public static string NotifiedIds
        {
            get => Store.Values.TryGetValue("notif_ids", out var value) ? (string)value : string.Empty;
            set => Store.Values["notif_ids"] = value;
        }

        public static string DevicePortalUrl
        {
            get => Store.Values.TryGetValue("dp_url", out var value) ? (string)value : "http://127.0.0.1:10080";
            set => Store.Values["dp_url"] = value;
        }

        public static string DevicePortalPassword
        {
            get => Store.Values.TryGetValue("dp_pass", out var value) ? (string)value : string.Empty;
            set => Store.Values["dp_pass"] = value;
        }

        public static string ApiServer
        {
            get
            {
                var v = Store.Values.TryGetValue("api_server", out var value) ? (string)value : "api.lunastore.app";
                return string.IsNullOrWhiteSpace(v) ? "api.lunastore.app" : v.Trim();
            }
            set => Store.Values["api_server"] = string.IsNullOrWhiteSpace(value) ? "api.lunastore.app" : value.Trim();
        }

        public static string ApiBaseUrl => "https://" + ApiServer.TrimEnd('/');
    }
}
