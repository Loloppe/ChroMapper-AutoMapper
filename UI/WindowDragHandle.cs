using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AutoMapper.UI
{
    /// <summary>
    /// Put on the title bar: dragging it with the left mouse button moves the whole window.
    /// The window is kept inside its parent canvas. Controls inside the window are unaffected
    /// because only the title bar receives these drag events.
    /// </summary>
    public sealed class WindowDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler,
        IPointerDownHandler
    {
        internal RectTransform Window;
        internal Action OnMoved;

        private Vector2 previousPointer;
        private bool dragging;

        public void OnPointerDown(PointerEventData eventData)
        {
            // Bring the window to the front when the title bar is clicked.
            if (Window != null) Window.SetAsLastSibling();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = false;
            if (Window == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (!(Window.parent is RectTransform parent)) return;

            dragging = RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position,
                eventData.pressEventCamera, out previousPointer);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || Window == null || eventData.button != PointerEventData.InputButton.Left) return;
            if (!(Window.parent is RectTransform parent)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, eventData.position,
                    eventData.pressEventCamera, out var currentPointer)) return;

            Window.anchoredPosition += currentPointer - previousPointer;
            previousPointer = currentPointer;
            ClampToParent(Window);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            OnMoved?.Invoke();
        }

        /// <summary>Keeps the whole window inside its parent rect (center anchor and pivot expected).</summary>
        internal static void ClampToParent(RectTransform window)
        {
            if (window == null || !(window.parent is RectTransform parent)) return;
            var bounds = parent.rect;
            var size = window.rect.size;
            var position = window.anchoredPosition;

            var maxX = Mathf.Max(0f, (bounds.width - size.x) / 2f);
            var maxY = Mathf.Max(0f, (bounds.height - size.y) / 2f);
            position.x = Mathf.Clamp(position.x, -maxX, maxX);
            position.y = Mathf.Clamp(position.y, -maxY, maxY);
            window.anchoredPosition = position;
        }
    }
}
