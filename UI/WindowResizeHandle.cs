using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AutoMapper.UI
{
    public sealed class WindowResizeHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal RectTransform Window;
        internal Vector2 Corner;
        internal Vector2 Minimum;
        internal Action OnResized;
        private Vector2 startPointer, startSize, startPosition;
        private bool dragging;

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = false;
            if (e.button != PointerEventData.InputButton.Left || Window == null || !(Window.parent is RectTransform parent)) return;
            dragging = RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out startPointer);
            startSize = Window.rect.size;
            startPosition = Window.anchoredPosition;
            Window.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || Window == null || !(Window.parent is RectTransform parent)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var pointer)) return;
            var delta = Vector2.Scale(pointer - startPointer, Corner);
            var opposite = startPosition - Vector2.Scale(startSize * 0.5f, Corner);
            var max = parent.rect.size * 0.5f - Vector2.Scale(opposite, Corner);
            max = Vector2.Max(Vector2.one, max);
            var size = new Vector2(Mathf.Clamp(startSize.x + delta.x, Mathf.Min(Minimum.x, max.x), max.x),
                Mathf.Clamp(startSize.y + delta.y, Mathf.Min(Minimum.y, max.y), max.y));
            Window.sizeDelta = size;
            Window.anchoredPosition = opposite + Vector2.Scale(size * 0.5f, Corner);
            WindowDragHandle.ClampToParent(Window);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging) return;
            dragging = false;
            OnResized?.Invoke();
        }
    }
}
