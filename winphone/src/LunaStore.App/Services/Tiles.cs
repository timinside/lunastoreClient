using System;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LunaStore.App.Services
{
    public static class Tiles
    {
        public static void Update(string status)
        {
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.Clear();
                updater.EnableNotificationQueue(false);

                var text = string.IsNullOrWhiteSpace(status) ? PickMessage() : status;

                var wide = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);
                wide.GetElementsByTagName("text")[0].InnerText = "LunaStore";
                updater.Update(new TileNotification(wide));

                var wide2 = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text09);
                var wide2Texts = wide2.GetElementsByTagName("text");
                wide2Texts[0].InnerText = "LunaStore";
                wide2Texts[1].InnerText = text;
                updater.Update(new TileNotification(wide2));

                var square = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text02);
                var texts = square.GetElementsByTagName("text");
                texts[0].InnerText = "LunaStore";
                texts[1].InnerText = text;
                updater.Update(new TileNotification(square));
            }
            catch
            {
            }
        }

        static string PickMessage()
        {
            var lang = Settings.Language ?? System.Globalization.CultureInfo.CurrentUICulture.Name ?? string.Empty; var en = lang.StartsWith("en", StringComparison.OrdinalIgnoreCase);
            var messages = en
                ? new[]
                {
                    "your phone still has power =3",
                    "boring collection? fix it =1",
                    "the store is still with you =3",
                    "your phone is not trash =1",
                    "LunaStore is here =3"
                }
                : new[]
                {
                    "твой телефон всё ещё может =3",
                    "скучная коллекция? исправим =1",
                    "магазин приложений всё ещё с тобой =3",
                    "твой телефон - не мусорка =1",
                    "LunaStore на связи =3"
                };
            return messages[new Random().Next(messages.Length)];
        }
    }
}
