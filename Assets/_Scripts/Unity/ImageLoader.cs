using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MtgPaiGow.Client
{
    public static class ImageLoader
    {
        // The caller owns the returned texture and must Destroy() it when done:
        // Unity does not free textures created at runtime by itself.
        //
        // The downloaded file is kept on disk, named after a hash of the URL. Scryfall puts a version
        // number in the URL, so an updated image gets a new URL and therefore a new cache entry.
        // Trim (at the start of the app) keeps the folder in bounds.
        public static async Task<Texture2D> LoadAsync(string url, string cacheDirectory = null)
        {
            cacheDirectory ??= Path.Combine(Application.persistentDataPath, "images");
            var path = Path.Combine(cacheDirectory, Hash(url) + ".img");

            if (File.Exists(path))
            {
                var cached = Decode(File.ReadAllBytes(path));
                if (cached != null)
                {
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow); // "last used", for Trim
                    return cached;
                }
                File.Delete(path); // unreadable (half-written?): fall through and download again
            }

            var bytes = await DownloadAsync(url);
            var texture = Decode(bytes) ?? throw new Exception($"Not a valid image: {url}");

            Directory.CreateDirectory(cacheDirectory);
            File.WriteAllBytes(path, bytes); // only valid images reach the disk
            return texture;
        }

        public const long MaxCacheBytes = 500L * 1024 * 1024;

        /// <summary>Deletes the pictures used longest ago until the folder holds at most this much.
        /// Usage: <c>ImageLoader.Trim(ImageLoader.MaxCacheBytes);</c></summary>
        // shortcut: only runs at the start, a long session may go past the limit until the next one.
        public static void Trim(long maxBytes, string cacheDirectory = null)
        {
            cacheDirectory ??= Path.Combine(Application.persistentDataPath, "images");
            if (!Directory.Exists(cacheDirectory)) return;
            var files = new DirectoryInfo(cacheDirectory).GetFiles("*.img");
            Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc)); // newest first
            long size = 0;
            foreach (var file in files)
                if ((size += file.Length) > maxBytes) file.Delete();
        }

        private static async Task<byte[]> DownloadAsync(string url)
        {
            using var request = UnityWebRequest.Get(url);
            request.SetRequestHeader("User-Agent", "MtgPaiGowLearning/0.1");
            request.timeout = 15;

            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Image request failed ({request.responseCode}): {request.error} [{url}]");

            return request.downloadHandler.data;
        }

        // markNonReadable = true keeps the pixels on the GPU only, which halves the memory per card.
        private static Texture2D Decode(byte[] bytes)
        {
            var texture = new Texture2D(2, 2);
            if (texture.LoadImage(bytes, true)) return texture;
            // Destroy is forbidden outside Play Mode (the tests run there), DestroyImmediate is the editor variant.
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
            return null;
        }

        private static string Hash(string url)
        {
            using var sha = SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(url))).Replace("-", "");
        }
    }
}
