// MIT License

// Copyright (c) 2024 Loloppe

// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:

// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.

// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using AutoMapper.Core;
using AutoMapper.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoMapper
{
    /// <summary>
    /// Entry point loaded by ChroMapper's PluginLoader (ChroMapper Dev only).
    /// </summary>
    [Plugin("AutoMapper")]
    public class Plugin
    {
        internal const string Version = "0.3.5-beta";
        internal const string LogPrefix = "[AutoMapper] ";

        // Scene name of the map editor. Matching by name is more robust than a fixed build index.
        private const string MapperSceneName = "03_Mapper";

        private AutoMapperUI ui;

        [Init]
        private void Init()
        {
            SettingsStore.Load();
            ui = new AutoMapperUI();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Debug.Log($"{LogPrefix}v{Version} loaded. Settings: {SettingsStore.SettingsPath}");
        }

        [Exit]
        private void Exit()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SettingsStore.Save();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            ui.SetEditorActive(scene.name == MapperSceneName);
        }
    }
}
