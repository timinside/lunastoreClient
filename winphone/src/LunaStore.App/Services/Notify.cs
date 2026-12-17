using System;
using System.Diagnostics;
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
            catch (Exception ex)
            {
                Debug.WriteLine("Notify.Toast: " + ex);
            }
        }

        public static void ActionToast(long id, string title, string body)
        {
            if (App.IsForeground) return;
            try
            {
                var t = System.Security.SecurityElement.Escape(title ?? string.Empty);
                var b = System.Security.SecurityElement.Escape(body ?? string.Empty);
                var r = System.Security.SecurityElement.Escape(Strings.Get("MarkReadAction"));
                var xml = new XmlDocument();
                xml.LoadXml("<toast launch=\"notif:" + id + "\"><visual><binding template=\"ToastGeneric\"><text>" + t + "</text><text>" + b + "</text></binding></visual><actions><action activationType=\"foreground\" arguments=\"notif-read:" + id + "\" content=\"" + r + "\"/></actions></toast>");
                var toast = new ToastNotification(xml) { Tag = "n" + id, Group = "lunastore" };
                ToastNotificationManager.CreateToastNotifier().Show(toast);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Notify.ActionToast: " + ex);
            }
        }
    }
}
