# 0.3.5-beta release gate

Before publishing a binary:

- Build from a clean checkout using the documented environment variable. Record SDK version, exact ChroMapper Dev version/revision and build result.
- Test installation and backup, including an existing original DLL (installer should refuse it).
- Run the existing functional test plan on disposable maps, including confirmation, GLS transitions, boosts and BPM changes.
- Verify resizing from all corners, reset buttons in the scroll area, settings persistence and small-window layout.
- Switch through all 15 locales; check labels, tooltips, dropdowns, status messages, glyph availability and text clipping. Translations are not native-speaker reviewed. External exception text can remain English.
- Confirm only the intended DLL is installed; close/reopen editor and inspect logs.
- Publish AutoMapper.dll and applicable license notices in the binary release package; optionally provide SHA-256 checksum. Mark GitHub release as pre-release.
- Do not claim Stable support without testing it separately.

The source preparation is not proof of runtime compatibility. No new DLL is included in this source archive.
