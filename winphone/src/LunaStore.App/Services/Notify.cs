using System;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace LunaStore.App.Services
{
    public static class Notify
    {
        public static void Toast(string title, string body)
        {
            if (App.IsForeground) return;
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

        public static void NotificationToast(long id, string title, string body, string readLabel)
        {
            if (App.IsForeground) return;
            try
            {
                var t = System.Net.WebUtility.HtmlEncode(title ?? string.Empty);
                var b = System.Net.WebUtility.HtmlEncode(body ?? string.Empty);
                var r = System.Net.WebUtility.HtmlEncode(readLabel ?? "Read");
                var xml = new XmlDocument();
                xml.LoadXml("<toast launch=\"notif:" + id + "\"><visual><binding template=\"ToastGeneric\"><text>" + t + "</text><text>" + b + "</text></binding></visual><actions><action activationType=\"foreground\" arguments=\"notif-read:" + id + "\" content=\"" + r + "\"/></actions></toast>");
                var toast = new ToastNotification(xml) { Tag = "n" + id, Group = "lunastore" };
                ToastNotificationManager.CreateToastNotifier().Show(toast);
            }
            catch
            {
            }
        }
    }
}
