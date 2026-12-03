using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace MtgPaiGow.Client
{
    public static class ImageLoader
    {
        // The caller owns the returned texture and must Destroy() it when done:
        // Unity does not free textures created at runtime by itself.
        // shortcut: no disk cache for images yet, every call downloads again.
        public static async Task<Texture2D> LoadAsync(string url)
        {
            // nonReadable = true keeps the pixels on the GPU only, which halves the memory per card.
            using var request = UnityWebRequestTexture.GetTexture(url, true);
            request.SetRequestHeader("User-Agent", "MtgPaiGowLearning/0.1");
            request.timeout = 15;

            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Image request failed ({request.responseCode}): {request.error} [{url}]");

            return DownloadHandlerTexture.GetContent(request);
        }
    }
}
