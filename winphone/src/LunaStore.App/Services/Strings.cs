using Windows.ApplicationModel.Resources;

namespace LunaStore.App.Services
{
    public static class Strings
    {
        public static string Get(string key)
        {
            try
            {
                var loader = ResourceLoader.GetForCurrentView();
                var value = loader.GetString(key);
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }

                if (key.EndsWith(".Text") || key.EndsWith(".Content") || key.EndsWith(".Header"))
                {
                    return key;
                }

                value = loader.GetString(key + ".Text");
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }

                value = loader.GetString(key + ".Content");
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }

                value = loader.GetString(key + ".Header");
                return string.IsNullOrEmpty(value) ? key : value;
            }
            catch
            {
                return key;
            }
        }
    }
}
