## Build from source (Windows)

Install the .NET SDK (8 or newer), Windows PowerShell 5.1 or PowerShell 7, and a compatible ChroMapper Dev installation. Clone your fork or download the source. Open PowerShell at the repository root.

```powershell
$env:CHROMAPPER_DEV_DIR = 'D:\Path\To\ChroMapper Dev'
powershell.exe -ExecutionPolicy Bypass -File '.\Build-AutoMapper.ps1'
```

The configured directory must contain `chromapper/ChroMapper.exe` and `chromapper/ChroMapper_Data/Managed/Main.dll`. The build uses local editor assemblies; do not redistribute those assemblies. Output: `Builds/Dev/AutoMapper.dll`.

To build and install (close the editor first):

```powershell
powershell.exe -ExecutionPolicy Bypass -File '.\Build-AutoMapper.ps1' -Install
```

The installer backs up replaced copies of this fork outside the Plugins folder and refuses to overwrite a detected original/foreign DLL. Verify you selected the **Dev** installation; folder names alone cannot authenticate the editor version.

The root `Automapper.csproj` and `Automapper.sln` are the development entry points. The build script uses the root project.
