using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MtgPaiGow.Client
{
    // Dragging for anything on the canvas. The behaviour (stop the running motion, come to the front, follow the
    // pointer, glide home) is adapted from UiCard by ycarowr, MIT, see ThirdParty/UiCard-LICENSE.txt; the original moves
    // sprites in the world, this one moves RectTransforms. Grab offset and swelling follow CardHouse (CC0).
    [RequireComponent(typeof(CanvasGroup))]
    public class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private const float Swell = 1.06f, GlideSpeed = 14f;

        private CanvasGroup _group;
        private Vector2 _home, _grab;
        private bool _gliding, _dragging;

        /// <summary>The object is drawn above everything else inside this parent while it is dragged.</summary>
        public Transform Layer { get; set; }

        /// <summary>Asked before every drag; null means always.</summary>
        public Func<bool> Allowed;

        /// <summary>Let go at this screen position. Without a reaction the object glides back to where it came from.</summary>
        public event Action<Vector2, Camera> Dropped;

        public static CardDrag Add(GameObject go, Transform layer)
        {
            var drag = go.AddComponent<CardDrag>(); // brings the CanvasGroup along
            drag.Layer = layer;
            drag._group = go.GetComponent<CanvasGroup>();
            return drag;
        }

        private RectTransform Rect => (RectTransform)transform;

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || Allowed != null && !Allowed()) { e.pointerDrag = null; return; }
            if (!_gliding) _home = Rect.anchoredPosition;
            _gliding = false;
            _dragging = true;
            _grab = Rect.anchoredPosition - Local(e);
            _group.blocksRaycasts = false; // letting go must not count as a tap on the object itself
            Rect.localScale = Vector3.one * Swell;
            for (var t = transform; t != null && t != Layer; t = t.parent) t.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (_dragging) Rect.anchoredPosition = Local(e) + _grab;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_dragging) return;
            Release();
            _gliding = true;
            Dropped?.Invoke(e.position, e.pressEventCamera);
        }

        /// <summary>Moves into another place (it must stretch over its parent) and glides there from where it is now.</summary>
        public void GlideInto(RectTransform place)
        {
            var world = transform.position;
            transform.SetParent(place, false);
            Rect.offsetMin = Rect.offsetMax = Vector2.zero; // takes the size of the place
            transform.position = world;
            _home = Vector2.zero;
            _gliding = true;
        }

        private void Update()
        {
            if (!_gliding) return;
            Rect.anchoredPosition = Vector2.Lerp(Rect.anchoredPosition, _home, GlideSpeed * Time.deltaTime);
            if ((Rect.anchoredPosition - _home).sqrMagnitude > 1f) return;
            Rect.anchoredPosition = _home;
            _gliding = false;
        }

        // Switched off in the middle of a drag or glide (tab changed, new phase): back home at once.
        private void OnDisable()
        {
            if (_dragging || _gliding) Rect.anchoredPosition = _home;
            _gliding = false;
            if (_dragging) Release();
        }

        private void Release()
        {
            _dragging = false;
            _group.blocksRaycasts = true;
            Rect.localScale = Vector3.one;
        }

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform.parent, e.position, e.pressEventCamera, out var point);
            return point;
        }
    }
}
