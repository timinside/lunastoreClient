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
                updater.EnableNotificationQueue(true);
                updater.Clear();

                var lang = (Settings.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name ?? string.Empty).StartsWith("en", StringComparison.OrdinalIgnoreCase);
                var cards = new List<string>();
                cards.Add(BuildUpdatesCard(updatesCount, updateNames, lastCheck, lang));
                if (queueActive)
                {
                    var exp = DateTimeOffset.Now.AddMinutes(30);
                    cards.Add(BuildCard(queueTitleLine(queueTitle, queueWaiting, lang), queueStatusLine(queueWaiting, lang), lang, exp));
                }
                if (catalogItems != null && cards.Count < 5)
                {
                    var list = catalogItems.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Title)).ToList();
                    for (var i = 0; cards.Count < 5 && i < 3; i++)
                    {
                        var line1 = PickHeading(lang, i, list.Count, lastCheck, updatesCount);
                        var line2 = lang ? "Open LunaStore" : "Открой LunaStore";
                        cards.Add(BuildCard(line1, line2, lang, DateTimeOffset.Now.AddHours(12)));
                    }
                }

                foreach (var xml in cards.Take(5))
                {
                    var doc = new XmlDocument();
                    doc.LoadXml(xml);
                    updater.Update(new TileNotification(doc));
                }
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

                        static string BuildUpdatesCard(int updatesCount, IReadOnlyList<string> updateNames, DateTimeOffset? lastCheck, bool en)
        {
            string line1;
            string line2;
            if (updatesCount > 0)
            {
                line1 = en ? ("Updates: " + updatesCount) : ("Обновления: " + updatesCount);
                line2 = en ? "Open LunaStore" : "Открой LunaStore";
            }
            else
            {
                line1 = en ? "Everything is up to date" : "Всё актуально";
                line2 = lastCheck.HasValue ? ((en ? "Checked: " : "Проверено: ") + FormatTime(lastCheck.Value)) : (en ? "Open LunaStore" : "Открой LunaStore");
            }
            return BuildCard(line1, line2, en, DateTimeOffset.Now.AddHours(6));
        }

        static string queueTitleLine(string queueTitle, int queueWaiting, bool en)
        {
            return en ? "Downloading..." : "Загрузка...";
        }

        static string queueStatusLine(int queueWaiting, bool en)
        {
            if (queueWaiting > 0) return en ? (queueWaiting + " more waiting") : ("Ещё в очереди: " + queueWaiting);
            return en ? "Current download is active" : "Идёт текущая загрузка";
        }

        static string PickHeading(bool en, int index, int catalogCount, DateTimeOffset? lastCheck, int updatesCount)
        {
            var pool = en
                ? new[]
                {
                    "your phone still has power =3",
                    catalogCount > 0 ? ("In catalog now: " + catalogCount + " apps") : "LunaStore is here =3",
                    lastCheck.HasValue ? ("Last check: " + FormatTime(lastCheck.Value)) : "the store is still with you =3",
                    updatesCount > 0 ? ("Updates waiting: " + updatesCount) : "everything is up to date",
                    "your phone is not trash =1",
                    "boring collection? fix it =1"
                }
                : new[]
                {
                    "твой телефон ещё жив =3",
                    catalogCount > 0 ? ("Сейчас в каталоге: " + catalogCount) : "LunaStore на связи =3",
                    lastCheck.HasValue ? ("Проверка: " + FormatTime(lastCheck.Value)) : "магазин всё ещё с тобой =3",
                    updatesCount > 0 ? ("Ждут обновления: " + updatesCount) : "всё актуально =3",
                    "твой телефон - не мусорка =1",
                    "скучная коллекция? исправь =1"
                };
            return pool[Math.Abs(index) % pool.Length];
        }
static string PickHeading(bool en, int index, int catalogCount, DateTimeOffset? lastCheck, int updatesCount)
        {
            var pool = en
                ? new[]
                {
                    "your phone still has power =3",
                    catalogCount > 0 ? ("In catalog now: " + catalogCount + " apps") : "LunaStore is here =3",
                    lastCheck.HasValue ? ("Last check: " + FormatTime(lastCheck.Value)) : "the store is still with you =3",
                    updatesCount > 0 ? ("Updates waiting: " + updatesCount) : "everything is up to date",
                    "your phone is not trash =1",
                    "boring collection? fix it =1"
                }
                : new[]
                {
                    "твой телефон ещё жив =3",
                    catalogCount > 0 ? ("Сейчас в каталоге: " + catalogCount) : "LunaStore на связи =3",
                    lastCheck.HasValue ? ("Проверка: " + FormatTime(lastCheck.Value)) : "магазин всё ещё с тобой =3",
                    updatesCount > 0 ? ("Ждут обновления: " + updatesCount) : "всё актуально =3",
                    "твой телефон — не мусорка =1",
                    "скучная коллекция? исправь =1"
                };
            return pool[Math.Abs(index) % pool.Length];
        }

        static string BuildCard(string line1, string line2, bool en, DateTimeOffset expiration)
        {
            var l1 = Safe(line1);
            var l2 = Safe(line2);
            var exp = expiration.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
            return "<tile><visual branding=\"nameAndLogo\" displayName=\"LunaStore&#174;\">"
                + "<binding template=\"TileMedium\">"
                + "<text hint-wrap=\"true\">" + l1 + "</text>"
                + "<text hint-style=\"captionSubtle\" hint-wrap=\"true\">" + l2 + "</text>"
                + "</binding>"
                + "<binding template=\"TileWide\">"
                + "<text hint-style=\"base\" hint-wrap=\"true\">" + l1 + "</text>"
                + "<text hint-style=\"captionSubtle\" hint-wrap=\"true\">" + l2 + "</text>"
                + "</binding>"
                + "<binding template=\"TileLarge\">"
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
            s = System.Net.WebUtility.HtmlEncode(s);
            return s;
        }

        public static void ClearBadge()
        {
            try { BadgeUpdateManager.CreateBadgeUpdaterForApplication().Clear(); } catch { }
        }
    }
}


