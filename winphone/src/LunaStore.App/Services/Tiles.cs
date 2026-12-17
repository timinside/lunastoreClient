using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LunaStore.App.Services
{
    public sealed class AppTileItem
    {
        public string Title { get; set; }
        public string Version { get; set; }
    }

    public static class Tiles
    {
        static readonly object _gate = new object();
        static List<AppTileItem> _catalog = new List<AppTileItem>();
        static DateTimeOffset? _lastCheck;
        static int _lastUpdates;
        static List<string> _lastUpdateNames = new List<string>();

        public static void SetCatalog(IEnumerable<AppTileItem> items)
        {
            lock (_gate)
            {
                _catalog = (items ?? new List<AppTileItem>()).Where(x => x != null && !string.IsNullOrWhiteSpace(x.Title)).Take(10).ToList();
            }
        }

        public static void RememberCheck(int updates, IEnumerable<string> names, DateTimeOffset when)
        {
            lock (_gate)
            {
                _lastUpdates = updates;
                _lastUpdateNames = (names ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Take(2).ToList();
                _lastCheck = when;
            }
        }

        public static void RememberCatalogChecked(DateTimeOffset when)
        {
            lock (_gate)
            {
                _lastCheck = when;
            }
        }

        public static void RestoreLastCheck()
        {
            try
            {
                DateTimeOffset t;
                if (DateTimeOffset.TryParse(Settings.LastCatalogCheck ?? string.Empty, out t))
                {
                    lock (_gate) { if (_lastCheck == null) _lastCheck = t; }
                }
            }
            catch { }
        }

        public static void Refresh(bool queueActive, string queueTitle, int queueWaiting)
        {
            List<AppTileItem> cat;
            DateTimeOffset? lc;
            int u;
            List<string> names;
            lock (_gate)
            {
                cat = _catalog.ToList();
                lc = _lastCheck;
                u = _lastUpdates;
                names = _lastUpdateNames.ToList();
            }
            Update(u, names, queueActive, queueTitle, queueWaiting, cat, lc);
        }

        public static void Update(int updatesCount, IReadOnlyList<string> updateNames, bool queueActive, string queueTitle, int queueWaiting, IReadOnlyList<AppTileItem> catalogItems, DateTimeOffset? lastCheck)
        {
            try
            {
                UpdateBadge(updatesCount);
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.EnableNotificationQueue(false);
                updater.Clear();

                var lang = (Settings.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name ?? string.Empty).StartsWith("en", StringComparison.OrdinalIgnoreCase);
                var line1 = string.Empty;
                var line2 = string.Empty;

                if (queueActive)
                {
                    line1 = lang ? "Downloading..." : "\u0417\u0430\u0433\u0440\u0443\u0437\u043A\u0430...";
                    line2 = queueWaiting > 0
                        ? (lang ? (queueWaiting + " more waiting") : ("\u0415\u0449\u0451 \u0432 \u043E\u0447\u0435\u0440\u0435\u0434\u0438: " + queueWaiting))
                        : (lang ? "Current download is active" : "\u0418\u0434\u0451\u0442 \u0442\u0435\u043A\u0443\u0449\u0430\u044F \u0437\u0430\u0433\u0440\u0443\u0437\u043A\u0430");
                }
                else if (updatesCount > 0)
                {
                    line1 = lang ? ("Updates: " + updatesCount) : ("\u041E\u0431\u043D\u043E\u0432\u043B\u0435\u043D\u0438\u044F: " + updatesCount);
                    line2 = lang ? "Open LunaStore" : "\u041E\u0442\u043A\u0440\u043E\u0439 LunaStore";
                }
                else
                {
                    line1 = lang ? "LunaStore" : "LunaStore";
                    line2 = lastCheck.HasValue
                        ? ((lang ? "Checked: " : "\u041F\u0440\u043E\u0432\u0435\u0440\u0435\u043D\u043E: ") + FormatTime(lastCheck.Value))
                        : (lang ? "Everything is up to date" : "\u0412\u0441\u0451 \u0430\u043A\u0442\u0443\u0430\u043B\u044C\u043D\u043E");
                }

                var doc = new XmlDocument();
                doc.LoadXml(BuildCard(line1, line2));
                var n = new TileNotification(doc);
                n.ExpirationTime = DateTimeOffset.Now.AddHours(12);
                updater.Update(n);
            }
            catch
            {
            }
        }

        static void UpdateBadge(int updatesCount)
        {
            try
            {
                var updater = BadgeUpdateManager.CreateBadgeUpdaterForApplication();
                if (updatesCount > 0)
                {
                    var doc = new XmlDocument();
                    doc.LoadXml("<badge value=\"" + Math.Min(updatesCount, 99) + "\"/>");
                    updater.Update(new BadgeNotification(doc));
                }
                else
                {
                    updater.Clear();
                }
            }
            catch
            {
            }
        }

        static string BuildCard(string line1, string line2)
        {
            var l1 = Safe(line1);
            var l2 = Safe(line2);
            return "<tile><visual>"
                + "<binding template=\"TileMedium\" branding=\"nameAndLogo\">"
                + "<text hint-wrap=\"true\">" + l1 + "</text>"
                + "<text hint-style=\"captionSubtle\" hint-wrap=\"true\">" + l2 + "</text>"
                + "</binding>"
                + "<binding template=\"TileWide\" branding=\"nameAndLogo\">"
                + "<text hint-style=\"base\" hint-wrap=\"true\">" + l1 + "</text>"
                + "<text hint-style=\"captionSubtle\" hint-wrap=\"true\">" + l2 + "</text>"
                + "</binding>"
                + "</visual></tile>";
        }

        static string FormatTime(DateTimeOffset value)
        {
            var dt = value.ToLocalTime();
            var f = Settings.TimeFormat ?? "system";
            if (f == "24") return dt.ToString("dd.MM.yyyy HH:mm");
            if (f == "12") return dt.ToString("dd.MM.yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
            return dt.ToString("g");
        }

        static string Safe(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var s = value.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            return System.Net.WebUtility.HtmlEncode(s);
        }

        public static void ClearBadge()
        {
            try { BadgeUpdateManager.CreateBadgeUpdaterForApplication().Clear(); } catch { }
        }
    }
}
