using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Windows.Storage;

namespace LunaStore.App.Services
{
    public sealed class Downloader
    {
        readonly HttpClient _http = new HttpClient();

        public async Task<StorageFile> DownloadAsync(long distributionId, string title, IProgress<double> progress)
        {
            var uri = await App.Client.ResolveDownloadAsync(distributionId);
            using (var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                var name = response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = title + ".appx";
                }

                name = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
                var file = await CreateFileAsync(name);
                var total = response.Content.Headers.ContentLength ?? -1;
                using (var source = await response.Content.ReadAsStreamAsync())
                using (var target = await file.OpenStreamForWriteAsync())
                {
                    target.SetLength(0);
                    var buffer = new byte[81920];
                    long done = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        await target.WriteAsync(buffer, 0, read);
                        done += read;
                        if (total > 0)
                        {
                            progress?.Report((double)done / total);
                        }
                    }
                }

                return file;
            }
        }

        static async Task<StorageFile> CreateFileAsync(string name)
        {
            try
            {
                return await DownloadsFolder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            }
            catch
            {
                return await ApplicationData.Current.LocalFolder.CreateFileAsync(name, CreationCollisionOption.GenerateUniqueName);
            }
        }
    }
}
