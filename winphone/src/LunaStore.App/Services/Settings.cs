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

        public static string DownloadHistory
        {
            get => Store.Values.TryGetValue("downloads", out var value) ? (string)value : string.Empty;
            set => Store.Values["downloads"] = value;
        }
    }
}
