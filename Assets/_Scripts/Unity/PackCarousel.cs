using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The pack selection like in Pokémon TCG Pocket: the packs sit on an invisible RING seen from the side.
    // The pack in front is biggest; the further round the ring, the smaller, higher up, darker and more turned.
    // Swipe (or tap a side pack) to rotate the ring, tap the front pack to choose it.
    // The ring is faked in 2D: each pack gets an angle, and sin/cos of that angle give sideways offset and depth.
    public class PackCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const float AngleStep = 0.685f;       // radians between two neighbours (about 40 degrees)
        private const float RadiusX = 800f;          // how far the ring is spread sideways (canvas pixels)
        private const float PerspectiveStrength = 2.2f; // higher = back packs shrink faster
        private const float LiftPerDepth = 170f;     // back packs sit higher, as if seen from slightly above
        private const float MaxTurnDegrees = 38f;    // side packs are turned towards the centre
        private const float ReflectionRange = 1.6f;  // only packs closer than this to the front get a reflection (saves drawing)
        private const float VisibleRange = 4.6f;      // packs further away than this many places are hidden
        private const float MaxX = 700f;            // packs further out than this (canvas pixels from the middle) are hidden
        private const float BackScale = 0.26f;       // smallest size, for the packs on the far side
        private const float PixelsPerPack = 320f;    // dragging this far moves the ring by one pack
        private static readonly Vector2 PackSize = new Vector2(560, 1000);

        [SerializeField] private UiTheme theme;

        private Image _spotlight, _shadow; // light behind the front pack (in its foil colour) and a soft shadow under it
        private string _setCode, _setName;
        private IReadOnlyList<Card> _featured;
        private readonly List<PackView> _packs = new List<PackView>();
        private readonly List<PackView> _reflections = new List<PackView>(); // mirrored, dimmed copies on the "floor", one per pack
        private RectTransform _floor;                                         // clips the reflections to a strip under the packs (RectMask2D)
        private GradientGraphic _floorFade;                                   // hides the reflections more and more towards the bottom
        private const float FloatGap = 100f;     // air between a pack and its reflection, so the packs seem to hover
        private const float FloorTop = -300f;    // top of the strip: above the front pack's base, so the higher side packs can reflect too
        private const float FloorHeight = 800f;
        private float _position;   // which pack is in front, as a fractional index; rotates smoothly
        private float _target;     // where _position is heading
        private bool _dragging;
        private Canvas _canvas;

        // Raised when the player taps the front pack.
        public event Action<int> PackChosen;

        // Packs can be turned over: a flipped pack shows its back from the front side of the ring (and its front from behind).
        private readonly List<bool> _flipped = new List<bool>();
        private int _flipIndex = -1;       // the pack that is turning right now, or -1
        private float _flipClock;          // 0..1 = how far it has turned (half = edge-on, where the faces swap)
        private bool _flipHeld;            // the finger is still on it and drives the turn
        private float _flipTarget;         // after letting go it settles at 0 (back to where it was) or 1 (turned over)
        private const float FlipSeconds = 0.25f;  // the settling after letting go
        private const float TurnDistance = 360f;   // a sideways swipe this long (canvas pixels) turns the pack all the way

        public bool IsFlipped(int i) => _flipped[i];

        public int SelectedIndex => Mod(Mathf.RoundToInt(_position), _packs.Count);

        // featured: one card per pack, its art is the key art of that pack.
        public void Setup(string setCode, string setName, IReadOnlyList<Card> featured)
        {
            foreach (var pack in _packs) Destroy(pack.gameObject);
            foreach (var reflection in _reflections) Destroy(reflection.gameObject);
            _packs.Clear();
            _reflections.Clear();
            _flipped.Clear();
            _flipIndex = -1;
            _canvas = GetComponentInParent<Canvas>();
            _setCode = setCode;
            _setName = setName;
            _featured = featured;
            if (_floor == null) BuildFloor();

            for (int i = 0; i < featured.Count; i++)
            {
                var go = new GameObject("Pack " + (i + 1), typeof(RectTransform));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(transform, false);
                rect.sizeDelta = PackSize;

                _packs.Add(CreatePack(go, i, null));
                _flipped.Add(false);
                _reflections.Add(CreateReflection(i));
            }
            if (_spotlight == null)
            {
                _spotlight = Decor("Spotlight", new Vector2(1900, 2100), new Vector2(0, 90));
                _shadow = Decor("Shadow", new Vector2(700, 150), new Vector2(0, -510));
                _shadow.color = new Color(0f, 0f, 0f, 0.35f);
                _spotlight.transform.SetAsFirstSibling();
                _shadow.transform.SetSiblingIndex(1);
            }
            _position = _target = 0f;
            Layout();
        }

        private Image Decor(string name, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.sprite = theme.softGlow;
            image.raycastTarget = false; // the carousel's own Image must receive the swipes
            return image;
        }

        // A mirror image of pack i: flipped upside down, dimmed and see-through. Shares the art of the real pack.
        private PackView CreateReflection(int i)
        {
            var go = new GameObject("Reflection " + (i + 1), typeof(RectTransform), typeof(CanvasGroup));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_floor, false);
            rect.sizeDelta = PackSize;
            go.GetComponent<CanvasGroup>().alpha = 0.3f;
            var view = go.AddComponent<PackView>();
            view.Setup(_setCode, _setName, _featured[i], _packs[i]);
            ApplyFoilColors(view, i);
            view.AnimateShine = false;
            view.SetDim(0.3f);
            view.HideTexts();
            go.SetActive(false);
            return view;
        }

        // The floor: a strip right under the packs that clips the reflections, with a gradient on top of them that fades them
        // out (from clear to the background colour). Both live in the strip, so nothing leaks below it.
        private void BuildFloor()
        {
            var go = new GameObject("Floor", typeof(RectTransform), typeof(RectMask2D));
            go.layer = gameObject.layer;
            _floor = (RectTransform)go.transform;
            _floor.SetParent(transform, false);
            _floor.sizeDelta = new Vector2(1400, FloorHeight);
            _floor.anchoredPosition = new Vector2(0, FloorTop - FloorHeight * 0.5f);

            var fadeGo = new GameObject("Fade", typeof(RectTransform), typeof(GradientGraphic));
            fadeGo.layer = gameObject.layer;
            var fadeRect = (RectTransform)fadeGo.transform;
            fadeRect.SetParent(_floor, false);
            fadeRect.anchorMin = Vector2.zero;
            fadeRect.anchorMax = Vector2.one;
            fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
            _floorFade = fadeGo.GetComponent<GradientGraphic>();
            var floor = UiStyle.BackgroundBottom;
            _floorFade.SetColors(new Color(floor.r, floor.g, floor.b, 0f), new Color(floor.r, floor.g, floor.b, 1f));
            _floorFade.raycastTarget = false;
        }

        // Vivid foil like the Pocket packs: saturated and bright at the crimp, deeper further down. Starts at violet and goes round the wheel.
        private void ApplyFoilColors(PackView view, int i)
        {
            float hue = Mathf.Repeat(0.75f + i / (float)_featured.Count, 1f);
            view.SetFoilColors(Color.HSVToRGB(hue, 0.7f, 1f), Color.HSVToRGB(hue, 0.9f, 0.55f));
        }

        private Color FoilHue(int i) => Color.HSVToRGB(Mathf.Repeat(0.75f + Mathf.Repeat(i, _packs.Count) / _packs.Count, 1f), 0.6f, 1f); // same hue as the pack's foil

        // Fills a GameObject with the pack number i. Every pack gets its own foil colour: hues spread round the colour wheel.
        private PackView CreatePack(GameObject go, int i, PackView artSource)
        {
            var view = go.AddComponent<PackView>();
            view.Setup(_setCode, _setName, _featured[i], artSource);
            ApplyFoilColors(view, i);
            view.SetGloss(theme.packGloss);
            return view;
        }

        // An identical, separate copy of pack i (for the tear-open view). The caller sizes it by anchors.
        public PackView SpawnCopy(int i, Transform parent)
        {
            var go = new GameObject("Pack copy", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            var view = CreatePack(go, i, _packs[i]);
            view.AnimateShine = false; // two halves must not shine out of step
            view.ShowBack(_flipped[i]);
            return view;
        }

        private void Update()
        {
            if (_packs.Count == 0) return;
            bool calm = GameSettings.ReduceMotion; // no gliding and no turning animation: a tap or swipe lands at once (a finger still moves the ring itself)
            if (_flipIndex >= 0 && !_flipHeld)
            {
                _flipClock = calm ? _flipTarget : Mathf.MoveTowards(_flipClock, _flipTarget, Time.deltaTime / FlipSeconds);
                if (Mathf.Approximately(_flipClock, _flipTarget))
                {
                    if (_flipTarget > 0.5f) _flipped[_flipIndex] = !_flipped[_flipIndex]; // the new face stays when the turn is over
                    _flipIndex = -1;
                }
            }
            if (_dragging) _target = _position;
            else _position = calm ? _target : Mathf.Lerp(_position, _target, 1f - Mathf.Exp(-12f * Time.deltaTime)); // eases out, frame-rate independent
            Layout();
        }

        // Places every pack from its angle on the ring. d = how many places it is from the front (negative = left).
        private void Layout()
        {
            int n = _packs.Count;
            var order = new List<(float depth, int index)>(n);
            int front = SelectedIndex;

            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Repeat(i - _position + n / 2f, n) - n / 2f; // shortest way round the ring
                var pack = _packs[i];
                float angle = d * AngleStep;
                float x = Mathf.Sin(angle) * RadiusX;
                bool visible = Mathf.Abs(d) < VisibleRange && Mathf.Abs(x) < MaxX; // packs far out at the side are off screen anyway
                if (pack.gameObject.activeSelf != visible) pack.gameObject.SetActive(visible);
                if (!visible)
                {
                    if (_reflections[i].gameObject.activeSelf) _reflections[i].gameObject.SetActive(false); // no reflection of a hidden pack
                    continue;
                }

                float depth = Mathf.Cos(angle);                   // 1 = in front, 0 = at the side of the ring, below 0 = on the far side
                bool behind = depth < 0f;                         // on the far side the pack shows its back
                bool showBack = (behind != _flipped[i]) != (i == _flipIndex && _flipClock >= 0.5f); // past the edge-on point the other face shows
                pack.ShowBack(showBack);
                float turn = i == _flipIndex ? Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(_flipClock * Mathf.PI))) : 1f; // narrow while turning over
                float scale = Mathf.Max(BackScale, 1f / (1f + PerspectiveStrength * (1f - depth))); // perspective: farther = smaller, but not tiny
                // the side packs sit higher than the front one; the ones behind come back down to the same height as the front, like in Pocket
                float lift = behind ? Mathf.Lerp(LiftPerDepth, 0f, -depth) : (1f - depth) * LiftPerDepth;

                var rect = (RectTransform)pack.transform;
                rect.anchoredPosition = new Vector2(x, lift);
                rect.localScale = new Vector3(scale * turn, scale, 1f);
                rect.localRotation = Quaternion.Euler(0f, Mathf.Sin(angle) * MaxTurnDegrees, 0f);

                pack.SetDim(Mathf.Min(Mathf.Abs(d) * 0.6f, 0.7f)); // by places from the front (depth barely changes for the first neighbours) // the neighbours step back so the front pack is the one to look at; never fully dark
                pack.AnimateShine = i == front;
                order.Add((depth, i));

                // The mirror image sits just under the pack's base: flipped, the same size and turn.
                var mirror = _reflections[i];
                bool reflect = Mathf.Abs(d) < ReflectionRange;
                if (mirror.gameObject.activeSelf != reflect) mirror.gameObject.SetActive(reflect);
                if (reflect)
                {
                    var mirrorRect = (RectTransform)mirror.transform;
                    float halfHeight = PackSize.y * 0.5f * scale;
                    mirrorRect.anchoredPosition = new Vector2(rect.anchoredPosition.x, rect.anchoredPosition.y - 2f * halfHeight - FloatGap * scale) - _floor.anchoredPosition; // the strip is the parent
                    mirrorRect.localScale = new Vector3(scale * turn, -scale, 1f);
                    mirror.ShowBack(showBack);
                    mirrorRect.localRotation = rect.localRotation;
                    mirror.SetDim(Mathf.Clamp01(0.3f + Mathf.Abs(d) * 0.8f)); // only the front pack keeps a visible reflection
                }
            }

            // The light takes the colour of the pack in front, and blends smoothly while the ring turns.
            int lower = Mathf.FloorToInt(_position);
            var hue = Color.Lerp(FoilHue(Mod(lower, n)), FoilHue(Mod(lower + 1, n)), _position - lower);
            hue.a = 0.8f;
            _spotlight.color = hue;

            // Draw order: the two decor images, then the floor strip (reflections, fade on top), then the packs.
            // Smaller depth first, so the front pack is drawn on top of the others.
            order.Sort((a, b) => a.depth.CompareTo(b.depth));
            int slot = 0;
            foreach (var entry in order) _reflections[entry.index].transform.SetSiblingIndex(slot++);
            _floorFade.transform.SetAsLastSibling();
            _floor.SetSiblingIndex(2);
            slot = 3;
            foreach (var entry in order) _packs[entry.index].transform.SetSiblingIndex(slot++);
        }

        private Vector2 _dragTotal;
        private bool _turning;   // this drag started on the front pack: it turns the pack instead of the ring

        public void OnBeginDrag(PointerEventData e)
        {
            _dragTotal = Vector2.zero;
            _turning = false;
            if (_packs.Count > 0 && _flipIndex < 0)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.pressPosition, e.pressEventCamera, out var local);
                _turning = Mathf.Abs(local.x) < PackSize.x * 0.45f;
            }
            if (_turning)
            {
                _target = Mathf.Round(_position);
                _flipIndex = SelectedIndex;
                _flipClock = 0f;
                _flipHeld = true;
            }
            else _dragging = true;
        }

        public void OnDrag(PointerEventData e)
        {
            float scaleFactor = _canvas != null ? _canvas.scaleFactor : 1f; // screen pixels -> canvas pixels
            _dragTotal += e.delta / scaleFactor;
            if (_turning) _flipClock = Mathf.Clamp01(Mathf.Abs(_dragTotal.x) / TurnDistance); // the pack follows the finger
            else _position -= e.delta.x / scaleFactor / PixelsPerPack;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_turning)
            {
                _flipHeld = false;
                _flipTarget = _flipClock >= 0.5f ? 1f : 0f; // past the half it turns over, otherwise it falls back
                _turning = false;
                return;
            }
            _dragging = false;
            _target = Mathf.Round(_position); // settle on the nearest pack
        }

        // A click (a press without dragging): the front pack is chosen, a side pack turns the ring one step.
        // At a low frame rate a quick swipe can start, move and end inside ONE frame: Unity then reports a click instead of a drag.
        // A click that moved clearly is treated as the swipe it was, otherwise swiping over the pack would open it.
        public void OnPointerClick(PointerEventData e)
        {
            if (_packs.Count == 0 || e.dragging || _flipIndex >= 0) return; // a real drag was handled by the drag methods already

            float scaleFactor = _canvas != null ? _canvas.scaleFactor : 1f;
            float moved = (e.position.x - e.pressPosition.x) / scaleFactor; // canvas pixels, sideways
            if (Mathf.Abs(moved) > ClickSlop) { SwipeInOneFrame(e, moved); return; }

            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var local);
            if (Mathf.Abs(local.x) < PackSize.x * 0.45f) PackChosen?.Invoke(SelectedIndex);
            else _target = Mathf.Round(_position) + Mathf.Sign(local.x);
        }

        private const float ClickSlop = 30f; // a click that moved further than this (canvas pixels) was a swipe

        private void SwipeInOneFrame(PointerEventData e, float moved)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.pressPosition, e.pressEventCamera, out var start);
            _target = Mathf.Round(_position);
            if (Mathf.Abs(start.x) < PackSize.x * 0.45f)
            {
                _flipIndex = SelectedIndex; // started on the front pack: turn it over
                _flipClock = 0f;
                _flipHeld = false;
                _flipTarget = 1f;
            }
            else _target -= Mathf.Sign(moved); // started beside it: move the ring one place
        }

        private static int Mod(int value, int n) => ((value % n) + n) % n;
    }
}
