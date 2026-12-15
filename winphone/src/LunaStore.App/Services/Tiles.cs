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

                var square = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text02);
                var squareTexts = square.GetElementsByTagName("text");
                squareTexts[0].InnerText = "LunaStore";
                squareTexts[1].InnerText = "Windows 10 Mobile";
                updater.Update(new TileNotification(square));

                var wide = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text03);
                wide.GetElementsByTagName("text")[0].InnerText = "LunaStore";
                updater.Update(new TileNotification(wide));
            }
            catch
            {
            }
        }
    }
}
