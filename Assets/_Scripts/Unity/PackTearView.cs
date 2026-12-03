using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // Tearing a pack open, after Pokémon TCG Pocket: the pack zooms to the middle, the player swipes along its
    // top edge, a line of light follows the finger, and past the half the top strip rips off in a flash.
    // A plain tap tears it open on its own (the quick way).
    // The trick: the pack exists TWICE, each copy shown through a RectMask2D that cuts it at the tear line.
    // One copy shows only the top strip, the other the rest, so the strip can move on its own.
    public class PackTearView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const float TearY = 0.925f;                          // tear line, as a fraction of the pack height (below the crimp)
        private const float CompleteAt = 0.5f;                       // swiped this far = it tears the rest by itself
        private static readonly Vector2 PackSize = new Vector2(700, 1250);

        private RectTransform _root, _top, _body;
        private CanvasGroup _topGroup, _bodyGroup;
        private Image _line, _flash;
        private Canvas _canvas;
        private float _progress;           // 0 = closed, 1 = torn along the whole top edge
        private bool _dragging, _finish;

        // Runs the whole opening and ends when the pack is gone. spawn creates one full-size copy of the pack in a parent.
        public IEnumerator Run(Func<Transform, PackView> spawn)
        {
            _canvas = GetComponentInParent<Canvas>();
            _progress = 0f;
            _dragging = _finish = false;
            Build(spawn);

            // zoom in from the size it had in the carousel
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float s = Mathf.Lerp(0.8f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.3f));
                _root.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            _root.localScale = Vector3.one;

            // wait for the swipe: the progress falls back when the finger lets go too early
            while (!_finish)
            {
                if (!_dragging) _progress = Mathf.MoveTowards(_progress, 0f, 2f * Time.deltaTime);
                ApplyProgress();
                yield return null;
            }

            for (float p = _progress; p < 1f; p += Time.deltaTime * 4f) // let it tear along the rest of the edge
            {
                _progress = p;
                ApplyProgress();
                yield return null;
            }
            _progress = 1f;
            ApplyProgress();

            yield return Burst();
            Destroy(_root.gameObject);
        }

        private void Build(Func<Transform, PackView> spawn)
        {
            var go = new GameObject("Pack", typeof(RectTransform));
            go.layer = gameObject.layer;
            _root = (RectTransform)go.transform;
            _root.SetParent(transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = PackSize;

            _body = Cut("Body", 0f, TearY, spawn, 0f, 1f / TearY, out _bodyGroup);
            _top = Cut("Top", TearY, 1f, spawn, -TearY / (1f - TearY), 1f, out _topGroup);

            // the line of light along the tear
            var line = new GameObject("TearLine", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(_root, false);
            _line = line.GetComponent<Image>();
            _line.color = new Color(1f, 0.95f, 0.7f);
            _line.raycastTarget = false;

            // the flash when it rips open: a soft glow at the tear line
            var flash = new GameObject("Flash", typeof(RectTransform), typeof(Image));
            flash.transform.SetParent(_root, false);
            _flash = flash.GetComponent<Image>();
            _flash.sprite = CardView.GlowSprite();
            _flash.color = Color.clear;
            _flash.raycastTarget = false;
            var flashRect = _flash.rectTransform;
            flashRect.anchorMin = flashRect.anchorMax = new Vector2(0.5f, TearY);
            flashRect.sizeDelta = new Vector2(900, 500);

            ApplyProgress();
        }

        // A masked window onto the part of the pack between yMin and yMax (fractions of the pack height).
        // The pack copy inside is stretched so that it still covers the WHOLE pack, only the window decides what shows.
        private RectTransform Cut(string name, float yMin, float yMax, Func<Transform, PackView> spawn, float copyYMin, float copyYMax, out CanvasGroup group)
        {
            var window = new GameObject(name, typeof(RectTransform), typeof(RectMask2D), typeof(CanvasGroup));
            window.layer = gameObject.layer;
            var rect = (RectTransform)window.transform;
            rect.SetParent(_root, false);
            rect.anchorMin = new Vector2(0f, yMin);
            rect.anchorMax = new Vector2(1f, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            group = window.GetComponent<CanvasGroup>();

            var copy = (RectTransform)spawn(rect).transform;
            copy.anchorMin = new Vector2(0f, copyYMin);
            copy.anchorMax = new Vector2(1f, copyYMax);
            copy.offsetMin = copy.offsetMax = Vector2.zero;
            return rect;
        }

        // The strip lifts and tilts a little the further the tear goes; the light line grows from left to right.
        private void ApplyProgress()
        {
            var rect = _line.rectTransform;
            rect.anchorMin = new Vector2(0f, TearY);
            rect.anchorMax = new Vector2(_progress, TearY);
            rect.offsetMin = new Vector2(0f, -3f);
            rect.offsetMax = new Vector2(0f, 3f);
            _line.enabled = _progress > 0.01f;

            _top.anchoredPosition = new Vector2(0f, _progress * 16f);
            _top.localRotation = Quaternion.Euler(0f, 0f, -_progress * 4f);
        }

        // Strip flies off, flash, the rest of the pack swells and fades while the cards come out.
        private IEnumerator Burst()
        {
            const float seconds = 0.7f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                float ease = k * k; // starts slowly, then speeds up

                _top.anchoredPosition = new Vector2(0f, 16f + ease * 1100f);
                _top.localRotation = Quaternion.Euler(0f, 0f, -4f - ease * 30f);
                _topGroup.alpha = 1f - Mathf.Clamp01((k - 0.3f) / 0.7f);

                float flash = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI); // up and down once
                _flash.color = new Color(1f, 0.93f, 0.7f, flash);
                _flash.rectTransform.localScale = Vector3.one * (1f + k);
                _line.enabled = false;

                float body = 1f + 0.08f * Mathf.Clamp01(k / 0.4f);
                _body.localScale = new Vector3(body, body, 1f);
                _bodyGroup.alpha = 1f - Mathf.Clamp01((k - 0.35f) / 0.65f);
                yield return null;
            }
        }

        public void OnBeginDrag(PointerEventData e) => _dragging = true;

        public void OnDrag(PointerEventData e)
        {
            float scaleFactor = _canvas != null ? _canvas.scaleFactor : 1f; // screen pixels -> canvas pixels
            _progress = Mathf.Clamp01(_progress + e.delta.x / scaleFactor / PackSize.x); // only the sideways part counts
        }

        public void OnEndDrag(PointerEventData e)
        {
            _dragging = false;
            if (_progress >= CompleteAt) _finish = true;
        }

        // A click without dragging tears it open straight away.
        public void OnPointerClick(PointerEventData e) => _finish = true;
    }
}
