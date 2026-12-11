using System;
using System.IO;
using System.Reflection;
using AutoMapper.Core;
using UnityEngine;

namespace AutoMapper.UI
{
    /// <summary>Registers the toolbar button and owns the AutoMapper window.</summary>
    internal class AutoMapperUI
    {
        private readonly AutoMapperWindow window = new AutoMapperWindow();
        private bool editorActive;

        internal AutoMapperUI()
        {
            ExtensionButtons.AddButton(LoadIcon(), "AutoMapper", ToggleWindow);
        }

        internal void SetEditorActive(bool active)
        {
            editorActive = active;
            // The window lives on the editor canvas and is destroyed together with the scene.
            window.Forget();
        }

        private void ToggleWindow()
        {
            if (!editorActive || !MapStatistics.IsMapLoaded) return;
            try
            {
                window.Toggle();
            }
            catch (Exception e)
            {
                Debug.LogError($"{Plugin.LogPrefix}Could not open window: {e}");
            }
        }

        private static Sprite LoadIcon()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("AutoMapper.Resources.Icon.png");
                if (stream == null) return null;
                using var memory = new MemoryStream();
                stream.CopyTo(memory);

                var texture = new Texture2D(2, 2);
                texture.LoadImage(memory.ToArray());
                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Plugin.LogPrefix}Could not load icon: {e.Message}");
                return null;
            }
        }
    }
}
