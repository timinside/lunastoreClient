using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using LunaStore.Core.Models;
using Windows.ApplicationModel.Background;
using Windows.UI.Xaml;

namespace LunaStore.App.Services
{
    public static class NotificationPoller
    {
        const string TaskName = "LunaStoreNotifications";
        static DispatcherTimer _timer;
        static bool _busy;

        public static async Task StartAsync()
        {
            Stop();
            await RegisterAsync();
            var mins = Settings.NotificationCheckIntervalMinutes;
            if (mins <= 0) return;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(mins) };
            _timer.Tick += async (s, e) => await CheckAsync();
            _timer.Start();
        }

        public static void Start()
        {
            _ = StartAsync();
        }

        public static async Task RegisterAsync()
        {
            try
            {
                foreach (var task in BackgroundTaskRegistration.AllTasks.Values)
                {
                    if (task.Name == TaskName) task.Unregister(true);
                }
                var mins = Settings.NotificationCheckIntervalMinutes;
                if (mins <= 0) return;
                await BackgroundExecutionManager.RequestAccessAsync();
                var builder = new BackgroundTaskBuilder { Name = TaskName };
                builder.SetTrigger(new TimeTrigger((uint)Math.Min(Math.Max(mins, 15), 120), false));
                builder.Register();
            }
            catch
            {
            }
        }

        public static async Task RunBackgroundAsync(IBackgroundTaskInstance instance)
        {
            var deferral = instance.GetDeferral();
            try
            {
                await CheckAsync();
            }
            finally
            {
                deferral.Complete();
            }
        }

        public static void Stop()
        {
            if (_timer != null) { _timer.Stop(); _timer = null; }
        }

        public static async Task CheckAsync()
        {
            if (_busy || !App.Client.IsAuthenticated) return;
            _busy = true;
            try
            {
                var page = await App.Client.GetNotificationsAsync(1, 20);
                var seen = LoadSeen();
                var changed = false;
                var items = (page.Results ?? new List<Notification>()).Where(n => n != null && n.ReadAt == null).OrderBy(n => n.Id).ToList();
                foreach (var n in items)
                {
                    var id = n.Id.ToString();
                    if (seen.Contains(id)) continue;
                    Notify.NotificationToast(n.Id, string.IsNullOrWhiteSpace(n.Title) ? "LunaStore" : n.Title, n.Content ?? string.Empty, Strings.Get("NotificationReadAction"));
                    seen.Add(id);
                    changed = true;
                }
                if (seen.Count > 200) seen = seen.Skip(seen.Count - 200).ToList();
                if (changed) SaveSeen(seen);
            }
            catch
            {
            }
            finally
            {
                _busy = false;
            }
        }

        public static async Task MarkReadAsync(long id)
        {
            MarkSeen(id);
            try
            {
                await App.Client.MarkNotificationReadAsync(id);
            }
            catch
            {
            }
        }

        static List<string> LoadSeen()
        {
            var raw = Settings.NotifiedIds ?? string.Empty;
            return raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        }

        static void SaveSeen(List<string> ids)
        {
            Settings.NotifiedIds = string.Join(",", ids);
        }

        public static void MarkSeen(long id)
        {
            var seen = LoadSeen();
            var s = id.ToString();
            if (seen.Contains(s)) return;
            seen.Add(s);
            if (seen.Count > 200) seen = seen.Skip(seen.Count - 200).ToList();
            SaveSeen(seen);
        }
    }
}
