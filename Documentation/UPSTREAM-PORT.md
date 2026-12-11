# CM14 port: upstream review guide

Version 0.3.5-beta; build, installation and manual regression tests completed on ChroMapper v0.14.1000 Dev for Windows. Based on fork commit `16d73af` and upstream `a92b21f`.

| Original location | CM14 location | Purpose |
|---|---|---|
| Automapper.cs | Automapper.cs | Plugin lifecycle; generation orchestration remains in Core/MappingActions.cs |
| Items/ | Items/ | Original helpers and options |
| Methods/ | Methods/ | Original generators and new GLS color generator |
| Onset/ | Onset/ | Original and enhanced detection, audio from loaded AudioClip |
| UI/UI.cs | UI/AutoMapperUI.cs and UI/AutoMapperWindow.cs | Toolbar and resizable window |
| Automapper.csproj | Automapper.csproj | SDK-style project referencing installed CM14 assemblies |

Core holds shared settings, localization, statistics and editor operations. No vendored NAudio/NVorbis dependencies are restored. Keep CM13 on its existing upstream branch; propose a separate CM14 branch. No changes to generation logic are intended in this restructuring. Plugin class and assembly identity, icon resource logical name and settings location are retained.

Validation: build from clean checkout, install on CM14, repeat audio/map/lighting and UI regression tests. CM13 compatibility is not claimed. Review third-party license provenance before an upstream submission.


## Validation Results

- Build: passed, zero errors.
- Two deprecated Unity API warnings remain.
- Installation and backup: passed.
- Manual editor regression tests: 14/14 passed.
- Localization: 133 keys with 15 values each.
- ChroMapper 0.13 compatibility: not tested.

## Proposed Upstream Integration

Keep the existing CM13 implementation available.
Introduce the CM14 port on a separate upstream branch,
subject to the upstream maintainer's approval.
No replacement of the existing stable release is proposed.
