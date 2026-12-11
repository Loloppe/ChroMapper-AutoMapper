# Experimental 0.3.1-beta test

Build and runtime tests are pending. Use a duplicate map.
- V2 legacy environment: Auto and V2 Basic produce visible basic events.
- V3 GLS environment: open Color Lighting; Auto and V3 GLS create color groups for actual group IDs. Check save/reload and preview.
- V3 legacy environment: Auto uses basic lights. Forced unsupported mode must fail before deleting objects.
- Check selection range, existing groups spanning selection boundaries, and single-note selections.
- For Audio, Map, V2 Light and GLS Light: record object counts, generate, press Ctrl+Z, compare original content, press Ctrl+Y, compare generated content. Try with UI closed too. The focus change is a candidate fix only; the native action implementation has not been verified against the user's Dev revision.
- GLS generates color only; Chroma, boost, rotation, translation and FX are not implemented in this mode. The existing legacy settings remain visible.
