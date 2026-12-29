using Windows.ApplicationModel.Resources.Core;

namespace LunaStore.App.Services
{
    public static class Strings
    {
        static readonly object Gate = new object();
        static ResourceContext _context;
        static string _contextTag;
        static ResourceMap _map;

        public static void Reset()
        {
            lock (Gate)
            {
                _context = null;
                _contextTag = null;
            }
        }

        static ResourceContext Context()
        {
            var tag = App.EffectiveLocaleTag();
            lock (Gate)
            {
                if (_context != null && string.Equals(_contextTag, tag, System.StringComparison.Ordinal))
                {
                    return _context;
                }

                var ctx = new ResourceContext();
                try { ctx.QualifierValues["language"] = tag; } catch { }
                try { ctx.QualifierValues["Language"] = tag; } catch { }
                _context = ctx;
                _contextTag = tag;
                return _context;
            }
        }

        static ResourceMap Map()
        {
            lock (Gate)
            {
                if (_map == null)
                {
                    var root = ResourceManager.Current.MainResourceMap;
                    _map = root.ContainsKey("Resources") ? root.GetSubtree("Resources") : root;
                }
                return _map;
            }
        }

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            try
            {
                var ctx = Context();
                var map = Map();
                var value = Read(map, ctx, key);
                if (!string.IsNullOrEmpty(value)) return value;

                if (key.EndsWith(".Text") || key.EndsWith(".Content") || key.EndsWith(".Header") || key.EndsWith(".PlaceholderText"))
                {
                    return key;
                }

                foreach (var suffix in new[] { ".Text", ".Content", ".Header", ".PlaceholderText" })
                {
                    value = Read(map, ctx, key + suffix);
                    if (!string.IsNullOrEmpty(value)) return value;
                }

                return key;
            }
            catch
            {
                return key;
            }
        }

        static string Read(ResourceMap map, ResourceContext ctx, string name)
        {
            foreach (var candidate in new[] { name, name.Replace('/', '.'), name.Replace('.', '/') })
            {
                try
                {
                    var nr = map.GetValue(candidate, ctx);
                    if (nr != null)
                    {
                        var value = nr.Resolve(ctx).ValueAsString;
                        if (!string.IsNullOrEmpty(value)) return value;
                    }
                }
                catch { }
            }
            return string.Empty;
        }
    }
}
