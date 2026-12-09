using System;
using UnityEngine;

namespace AutoMapper.UI
{
    /// <summary>
    /// Shows/hides the window directly and reacts to canvas size changes (resolution / window size),
    /// so the window never ends up outside the visible area.
    /// Public because Unity instantiates MonoBehaviours by type.
    /// </summary>
    public sealed class WindowBehaviour : MonoBehaviour
    {
        internal CanvasGroup Group;
        internal Action OnCanvasResized;
        internal Action OnTick;

        private bool showing;
        private Vector2 lastParentSize;

        internal bool IsShowing => showing;

        internal void Show()
        {
            showing = true;
            gameObject.SetActive(true);
            Group.blocksRaycasts = true;
            Group.interactable = true;
            Group.alpha = 1f;
        }

        internal void Hide()
        {
            showing = false;
            Group.blocksRaycasts = false;
            Group.interactable = false;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            OnTick?.Invoke();
            if (transform.parent is RectTransform parent && parent.rect.size != lastParentSize)
            {
                lastParentSize = parent.rect.size;
                OnCanvasResized?.Invoke();
            }
        }
    }
}
