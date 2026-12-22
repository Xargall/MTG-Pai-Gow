using System;
using System.Collections;
using UnityEngine;

namespace MtgPaiGow.Client
{
    // Draws a pack once into a RenderTexture. The tear view cuts that picture into two meshes (body and strip) that can
    // bend and have a ragged edge, which the old "pack twice behind a RectMask2D" trick could not do.
    // The pack is built in a throw-away canvas far outside the screen, seen by a throw-away camera; both are gone afterwards.
    public static class PackSnapshot
    {
        /// <summary>Renders one pack of the given size (canvas pixels). The caller owns the texture and must Release and Destroy it.</summary>
        public static IEnumerator Render(Func<Transform, PackView> spawn, Vector2Int size, Action<RenderTexture> done)
        {
            int ui = LayerMask.NameToLayer("UI");

            var camGo = new GameObject("PackSnapshotCamera") { layer = ui };
            camGo.transform.position = new Vector3(20000f, 0f, -10f); // nowhere near anything else
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false; // rendered by hand, once
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f); // transparent around the ragged ends
            cam.cullingMask = 1 << ui;
            cam.allowHDR = false;
            cam.allowMSAA = true; // the texture below is 4x multisampled: smooth ragged ends

            // sRGB, like the screen: the pack must look the same on the texture as it did in the carousel
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;

            var canvasGo = new GameObject("PackSnapshotCanvas", typeof(RectTransform), typeof(Canvas)) { layer = ui };
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;

            var view = spawn(canvasGo.transform);
            var rect = (RectTransform)view.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            SetLayer(view.transform, ui);

            // The canvas only takes its place in front of the camera after a frame or two, and TextMeshPro builds its meshes later still.
            // So render again until the middle of the pack (the art) is really there; at most 12 frames.
            for (int attempt = 0; attempt < 12; attempt++)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                if (MiddleIsDrawn(rt)) break;
            }

            // The multisampled texture loses its picture together with the camera, so copy it into a plain one that stays.
            var result = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            result.Create();
            Graphics.Blit(rt, result);

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(canvasGo);
            UnityEngine.Object.Destroy(camGo);
            done(result);
        }

        // Reads one pixel from the middle: the pack is opaque there, an empty texture is fully transparent.
        private static bool MiddleIsDrawn(RenderTexture rt)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            pixel.ReadPixels(new Rect(rt.width / 2, rt.height / 2, 1, 1), 0, 0);
            RenderTexture.active = previous;
            float alpha = pixel.GetPixel(0, 0).a;
            UnityEngine.Object.Destroy(pixel);
            return alpha > 0.5f;
        }

        private static void SetLayer(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root) SetLayer(child, layer);
        }
    }
}
