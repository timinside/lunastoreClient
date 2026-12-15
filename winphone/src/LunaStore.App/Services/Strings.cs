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
                var value = Read(loader, key);
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }

                if (key.EndsWith(".Text") || key.EndsWith(".Content") || key.EndsWith(".Header") || key.EndsWith(".PlaceholderText"))
                {
                    return key;
                }

                foreach (var suffix in new[] { "/Text", "/Content", "/Header", ".Text", ".Content", ".Header" })
                {
                    value = Read(loader, key + suffix);
                    if (!string.IsNullOrEmpty(value))
                    {
                        return value;
                    }
                }

                return key;
            }
            catch
            {
                return key;
            }
        }

        static string Read(ResourceLoader loader, string name)
        {
            var value = loader.GetString(name);
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }

            var slash = name.Replace('.', '/');
            if (slash != name)
            {
                value = loader.GetString(slash);
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }
            }

            return string.Empty;
        }
    }
}
