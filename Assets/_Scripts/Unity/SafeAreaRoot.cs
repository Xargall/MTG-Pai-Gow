using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// A full-size RectTransform under the canvas that shrinks to <c>Screen.safeArea</c> (notches, rounded corners, gesture bars).
    /// Things that must stay reachable (bars, buttons) hang on it; the backdrop stays on the canvas.
    /// Usage: <c>var root = SafeAreaRoot.Create(canvas.transform);</c>
    /// </summary>
    public class SafeAreaRoot : MonoBehaviour
    {
        /// <summary>Set this to test an inset in the editor (pixels, origin bottom-left); null uses Screen.safeArea.</summary>
        public Rect? OverrideArea;

        private Rect _applied;
        private Vector2Int _appliedScreen;

        /// <summary>Creates the root as the last child of the canvas.</summary>
        public static RectTransform Create(Transform canvas)
        {
            var go = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaRoot));
            go.transform.SetParent(canvas, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; // full screen until the first Update applies the safe area
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        // Every frame is cheap here (two comparisons), and it also catches rotation and window resizing.
        private void Update()
        {
            var area = OverrideArea ?? Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (area == _applied && size == _appliedScreen) return;
            _applied = area; _appliedScreen = size;
            var a = SafeArea.Anchors(area.x, area.y, area.width, area.height, size.x, size.y);
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(a.minX, a.minY);
            rect.anchorMax = new Vector2(a.maxX, a.maxY);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
