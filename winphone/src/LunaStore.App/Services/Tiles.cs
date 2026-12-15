using System;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LunaStore.App.Services
{
    public static class Tiles
    {
        public static void Update()
        {
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication();
                updater.Clear();
                updater.EnableNotificationQueue(false);

                var wide = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);
                wide.GetElementsByTagName("text")[0].InnerText = "LunaStore - " + Strings.Get("CatalogTab.Header");
                updater.Update(new TileNotification(wide));

                var square = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text02);
                var texts = square.GetElementsByTagName("text");
                texts[0].InnerText = "LunaStore";
                texts[1].InnerText = Strings.Get("CatalogTab.Header");
                updater.Update(new TileNotification(square));
            }
            catch
            {
            }
        }
    }
}
