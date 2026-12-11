# AutoMapper 0.2.1 – UI and localization

- Replaces fixed-position classic controls with scrollable, separate sections and aligned labels and fields. Opaque background, bounded labels, wrapping, and independent checkbox graphics prevent the original overlap mechanism.
- Follows Unity Localization's selected ChroMapper locale. English, German, French and Spanish translations for the main UI, statistics labels and most tooltips; unsupported locales and untranslated messages fall back to English. Language changes rebuild the UI when idle, including on reopening.
- Mapping algorithms, settings storage and undo logic remain unchanged.
- Source-only release: no new DLL compiled. The environment lacks .NET SDK and the ChroMapper Dev managed assemblies. Old generated output and historical archives excluded to avoid accidental installation of a stale DLL.

## Build and test on Windows
1. Extract into a new folder or merge source files into your existing project (back up first).
2. Run `./Build-AutoMapper.ps1 -Install` in PowerShell, using your configured ChroMapper Dev installation.
3. Open the plugin in the editor; verify scrolling, labels, inputs, toggles, and footer at different resolutions.
4. Change ChroMapper language to German, French, Spanish and English; check UI and statistics. Test other locales for English fallback.
5. On a disposable map, test Audio, Map and Light, undo, settings persistence and language changes during audio analysis.

Runtime and compilation have not been verified.
