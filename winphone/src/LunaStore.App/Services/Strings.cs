using Windows.ApplicationModel.Resources;
using Windows.ApplicationModel.Resources.Core;

namespace LunaStore.App.Services
{
    public static class Strings
    {
        static readonly object Gate = new object();
        static ResourceLoader _loader;
        static ResourceMap _map;
        static ResourceContext _context;
        static string _lang;

        public static void Reset()
        {
            lock (Gate)
            {
                _loader = null;
                _map = null;
                _context = null;
                _lang = null;
            }
        }

        static void Ensure()
        {
            var lang = App.EffectiveLocaleTag();
            lock (Gate)
            {
                if (_loader != null && string.Equals(_lang, lang, System.StringComparison.Ordinal)) return;
                _lang = lang;
                _loader = null;
                _map = null;
                _context = null;
                try { _loader = ResourceLoader.GetForCurrentView(); } catch { _loader = null; }
                try
                {
                    _context = new ResourceContext();
                    _context.QualifierValues["language"] = lang;
                }
                catch { _context = null; }
                try
                {
                    var root = ResourceManager.Current.MainResourceMap;
                    if (root != null && root.GetSubtree("Resources") != null) _map = root.GetSubtree("Resources");
                    else _map = root;
                }
                catch { _map = null; }
            }
        }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            try
            {
                Ensure();
                ResourceLoader loader;
                ResourceMap map;
                ResourceContext ctx;
                lock (Gate)
                {
                    loader = _loader;
                    map = _map;
                    ctx = _context;
                }

                var value = ReadLoader(loader, key);
                if (!string.IsNullOrEmpty(value)) return value;

                value = ReadMap(map, ctx, key);
                if (!string.IsNullOrEmpty(value)) return value;

                if (key.EndsWith(".Text") || key.EndsWith(".Content") || key.EndsWith(".Header") || key.EndsWith(".PlaceholderText"))
                {
                    return key;
                }

                foreach (var suffix in new[] { ".Text", ".Content", ".Header", ".PlaceholderText" })
                {
                    value = ReadLoader(loader, key + suffix);
                    if (!string.IsNullOrEmpty(value)) return value;
                    value = ReadMap(map, ctx, key + suffix);
                    if (!string.IsNullOrEmpty(value)) return value;
                }

                return key;
            }
            catch
            {
                return key;
            }
        }

        static string ReadLoader(ResourceLoader loader, string name)
        {
            if (loader == null) return string.Empty;
            foreach (var candidate in new[] { name, name.Replace('.', '/'), name.Replace('/', '.') })
            {
                try
                {
                    var value = loader.GetString(candidate);
                    if (!string.IsNullOrEmpty(value)) return value;
                }
                catch { }
            }
            return string.Empty;
        }

        static string ReadMap(ResourceMap map, ResourceContext ctx, string name)
        {
            if (map == null || ctx == null) return string.Empty;
            foreach (var candidate in new[] { name, name.Replace('/', '.'), name.Replace('.', '/') })
            {
                try
                {
                    var nr = map.GetValue(candidate, ctx);
                    if (nr != null)
                    {
                        var value = nr.ValueAsString;
                        if (!string.IsNullOrEmpty(value)) return value;
                    }
                }
                catch { }
            }
            return string.Empty;
        }
    }
}
