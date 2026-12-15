using System;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LunaStore.App.Services
{
    public static class Notify
    {
        public static void Toast(string title, string body)
        {
            try
            {
                var xml = ToastNotificationManager.GetTemplateContent(ToastTemplateType.ToastText02);
                var texts = xml.GetElementsByTagName("text");
                texts[0].AppendChild(xml.CreateTextNode(title ?? string.Empty));
                texts[1].AppendChild(xml.CreateTextNode(body ?? string.Empty));
                ToastNotificationManager.CreateToastNotifier().Show(new ToastNotification(xml));
            }
            catch
            {
            }
        }
    }
}
