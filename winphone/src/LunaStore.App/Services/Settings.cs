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
            get => Store.Values.TryGetValue("allow_incompatible", out var value) && value is bool b && b;
            set => Store.Values["allow_incompatible"] = value;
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
            get => Store.Values.TryGetValue("self_update", out var value) && value is bool b && b;
            set => Store.Values["self_update"] = value;
        }

        public static string InstallMethod
        {
            get => Store.Values.TryGetValue("install_method", out var value) ? (string)value : "launch";
            set => Store.Values["install_method"] = value;
        }

        public static string ForceUpdateMethod
        {
            get => Store.Values.TryGetValue("force_update_method", out var value) ? (string)value : "4";
            set => Store.Values["force_update_method"] = value;
        }

        public static string ProfileDisplayMode
        {
            get => Store.Values.TryGetValue("profile_display", out var value) ? (string)value : "dynamic";
            set => Store.Values["profile_display"] = value;
        }
    }
}
