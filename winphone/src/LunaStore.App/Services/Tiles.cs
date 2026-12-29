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

                var line1 = string.Empty;
                var line2 = string.Empty;

                if (queueActive)
                {
                    line1 = Strings.Get("TileDownloading");
                    line2 = queueWaiting > 0
                        ? string.Format(App.UiCulture, Strings.Get("TileMoreWaitingFormat"), queueWaiting)
                        : (!string.IsNullOrWhiteSpace(queueTitle) ? queueTitle : Strings.Get("TileDownloadActive"));
                }
                else if (updatesCount > 0)
                {
                    line1 = string.Format(App.UiCulture, Strings.Get("TileUpdatesFormat"), updatesCount);
                    line2 = Strings.Get("TileOpenApp");
                }
                else
                {
                    line1 = "LunaStore";
                    line2 = lastCheck.HasValue
                        ? string.Format(App.UiCulture, Strings.Get("TileCheckedFormat"), App.FormatDateTime(lastCheck.Value))
                        : Strings.Get("TileUpToDate");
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
