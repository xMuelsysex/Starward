# Research: Windows build and run verification

- Query: How to build and run the Starward WinUI/.NET repo from the current WSL workspace using Windows tooling.
- Scope: mixed
- Date: 2026-05-04

## Findings

### Task context

- The task explicitly requires Windows verification: compile on Windows and open the generated executable for visual/runtime inspection (`.pi/project/tasks/05-04-arknights-module-parity/prd.md:10`, `.pi/project/tasks/05-04-arknights-module-parity/prd.md:12`, `.pi/project/tasks/05-04-arknights-module-parity/prd.md:32`, `.pi/project/tasks/05-04-arknights-module-parity/prd.md:39`, `.pi/project/tasks/05-04-arknights-module-parity/prd.md:40`).

### Files found

- `Starward.slnx` - solution file listing the C# projects plus the native launcher project; maps Any CPU to x64 for `src/Starward/Starward.csproj` (`Starward.slnx:11`, `Starward.slnx:13`, `Starward.slnx:17`, `Starward.slnx:18`).
- `src/Starward/Starward.csproj` - main WinUI app project; targets `net10.0-windows10.0.26100.0`, enables WinUI, uses unpackaged output, and includes self-contained Windows App SDK (`src/Starward/Starward.csproj:3`, `src/Starward/Starward.csproj:4`, `src/Starward/Starward.csproj:12`, `src/Starward/Starward.csproj:14`, `src/Starward/Starward.csproj:16`, `src/Starward/Starward.csproj:17`).
- `src/Starward/Properties/PublishProfiles/win-x64.pubxml` - x64 file-system publish profile; sets `win-x64`, self-contained output, ReadyToRun for non-Debug, and trimming (`src/Starward/Properties/PublishProfiles/win-x64.pubxml:7`, `src/Starward/Properties/PublishProfiles/win-x64.pubxml:9`, `src/Starward/Properties/PublishProfiles/win-x64.pubxml:10`, `src/Starward/Properties/PublishProfiles/win-x64.pubxml:11`, `src/Starward/Properties/PublishProfiles/win-x64.pubxml:14`, `src/Starward/Properties/PublishProfiles/win-x64.pubxml:15`).
- `build.ps1` - project release build script; publishes `src/Starward`, then builds the native launcher with MSBuild and writes `version.ini` so launcher `Starward.exe` points to `app-<Version>\Starward.exe` (`build.ps1:10`, `build.ps1:11`, `build.ps1:14`, `build.ps1:17`, `build.ps1:18`, `build.ps1:20`, `build.ps1:22`).
- `src/Starward.Launcher/Starward.Launcher.cpp` - launcher reads `version.ini`, resolves the target app exe, or falls back to the newest `app-*` directory (`src/Starward.Launcher/Starward.Launcher.cpp:44`, `src/Starward.Launcher/Starward.Launcher.cpp:45`, `src/Starward.Launcher/Starward.Launcher.cpp:51`, `src/Starward.Launcher/Starward.Launcher.cpp:54`, `src/Starward.Launcher/Starward.Launcher.cpp:71`, `src/Starward.Launcher/Starward.Launcher.cpp:75`, `src/Starward.Launcher/Starward.Launcher.cpp:102`).
- `src/Starward/Program.cs` - custom WinUI entry point starts the app when no special CLI mode is passed (`src/Starward/Program.cs:27`, `src/Starward/Program.cs:34`, `src/Starward/Program.cs:39`, `src/Starward/Program.cs:51`, `src/Starward/Program.cs:72`, `src/Starward/Program.cs:73`, `src/Starward/Program.cs:77`).
- `src/Starward/AppConfig.Configuration.cs` - runtime config detects portable layout when the parent folder contains `Starward.exe`; direct project publish without the native launcher is not considered portable (`src/Starward/AppConfig.Configuration.cs:56`, `src/Starward/AppConfig.Configuration.cs:57`, `src/Starward/AppConfig.Configuration.cs:58`, `src/Starward/AppConfig.Configuration.cs:60`, `src/Starward/AppConfig.Configuration.cs:61`, `src/Starward/AppConfig.Configuration.cs:81`).
- `global.json` - pins .NET SDK version `10.0.103` (`global.json:2`, `global.json:3`).
- `.pi/project/spec/frontend/quality.md` - UI quality guidance says to build the affected project and manually open changed views when visual (`.pi/project/spec/frontend/quality.md:7`, `.pi/project/spec/frontend/quality.md:11`, `.pi/project/spec/frontend/quality.md:12`).
- `.pi/project/spec/backend/quality.md` - backend quality guidance says to use .NET build/test paths, not JavaScript tooling (`.pi/project/spec/backend/quality.md:7`, `.pi/project/spec/backend/quality.md:13`).
- `.pi/project/spec/shared/code-quality.md` - shared guidance confirms Starward is Windows-specific where appropriate and expects existing Windows APIs (`.pi/project/spec/shared/code-quality.md:58`, `.pi/project/spec/shared/code-quality.md:60`, `.pi/project/spec/shared/code-quality.md:66`).

### Code patterns

- Main app publishing should target `src/Starward`, not the solution, when producing the runnable GUI app. The solution includes the native launcher, RPC, setup tooling, and support projects (`Starward.slnx:11`-`Starward.slnx:17`).
- The repo's own build script uses `dotnet publish src/Starward -c Release -r "win-$Architecture" -o "$Output/app-$Version" -p:Platform=$Architecture -p:Version=$Version` (`build.ps1:14`). Use `-Dev` when a DEV constant is desired (`build.ps1:10`, `build.ps1:11`).
- The full portable-style release layout is `build/Starward/Starward.exe` launcher plus `build/Starward/app-<Version>/Starward.exe` app and `build/Starward/version.ini` (`build.ps1:20`, `build.ps1:22`; launcher resolution at `src/Starward.Launcher/Starward.Launcher.cpp:44`-`src/Starward.Launcher/Starward.Launcher.cpp:57`).
- A simpler visual-inspection publish can skip the native launcher and open `src/Starward`'s published `Starward.exe` directly. That validates WinUI/XAML compile and runtime UI startup, but does not validate launcher/version.ini behavior.

### Windows tooling discovered from WSL

- Windows .NET SDK can be invoked directly from WSL as `/mnt/c/Program Files/dotnet/dotnet.exe`.
- `dotnet --info` reported SDK `10.0.103`, MSBuild `18.0.11+c2435c3e0`, Windows OS `10.0.26200`, RID `win-x64`, and installed .NET SDKs including `10.0.103` and `10.0.203`.
- `global.json` pins SDK `10.0.103`, and that SDK is installed, so the repo should select the pinned SDK.
- `vswhere.exe` exists at `/mnt/c/Program Files (x86)/Microsoft Visual Studio/Installer/vswhere.exe`.
- `vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\\**\\Bin\\MSBuild.exe'` returned `D:\vs2026\MSBuild\Current\Bin\MSBuild.exe`.
- `powershell.exe -NoProfile -Command "dotnet --info"` did not find bare `dotnet` in this environment's PowerShell PATH, although `cmd.exe /c where dotnet` found `C:\Program Files\dotnet\dotnet.exe`. Prefer explicit executable paths in automation.
- Invoking `cmd.exe` from the WSL repo emits a UNC working-directory warning because the cwd appears as `\\wsl.localhost\Ubuntu-24.04\code\github\Starward`; use direct `.exe` invocation from WSL or PowerShell with explicit paths instead of relying on `cmd.exe` cwd behavior.

### Practical commands

Recommended quick compile check from WSL:

```bash
"/mnt/c/Program Files/dotnet/dotnet.exe" build "src/Starward/Starward.csproj" -c Debug -r win-x64 -p:Platform=x64
```

Recommended runnable GUI publish from WSL:

```bash
"/mnt/c/Program Files/dotnet/dotnet.exe" publish "src/Starward" -c Debug -r win-x64 -p:Platform=x64 -p:DefineConstants=DEV -p:Version=1.0.0
```

Expected direct publish exe path from the project profile:

```text
src/Starward/bin/Debug/net10.0-windows10.0.26100.0/win-x64/publish/Starward.exe
```

Open the direct publish for visual inspection from WSL:

```bash
EXE_WIN="$(wslpath -w "src/Starward/bin/Debug/net10.0-windows10.0.26100.0/win-x64/publish/Starward.exe")"
powershell.exe -NoProfile -Command "Start-Process -FilePath '$EXE_WIN'"
```

Recommended full release-layout publish from WSL, including native launcher:

```bash
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$(wslpath -w "build.ps1")" -Architecture x64 -Version 1.0.0 -Output "$(wslpath -w "build/Starward")" -Dev
```

Expected full release-layout exe paths:

```text
build/Starward/Starward.exe
build/Starward/app-1.0.0/Starward.exe
```

Open the launcher for release-layout inspection:

```bash
LAUNCHER_WIN="$(wslpath -w "build/Starward/Starward.exe")"
powershell.exe -NoProfile -Command "Start-Process -FilePath '$LAUNCHER_WIN'"
```

If the build script cannot find MSBuild because this machine uses `D:\vs2026`, resolve it with `vswhere` and call the launcher build explicitly:

```bash
MSBUILD_WIN="$("/mnt/c/Program Files (x86)/Microsoft Visual Studio/Installer/vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\\**\\Bin\\MSBuild.exe' | tr -d '\r')"
powershell.exe -NoProfile -Command "& '$MSBUILD_WIN' '$(wslpath -w "src/Starward.Launcher")' '-property:Configuration=Release;Platform=x64;OutDir=$(wslpath -w "build/Starward")\\'"
```

### External references

- Microsoft WSL documentation says Windows and Linux commands can be mixed in WSL, and Windows tools can be run from Linux by invoking the `.exe` name; Windows executables run this way use the active Windows user and generally retain the WSL working directory. Source: <https://learn.microsoft.com/en-us/windows/wsl/filesystems> lines 55-60 and 106-116.
- Microsoft WSL documentation recommends storing files in the WSL filesystem for Linux command-line performance, and shows `explorer.exe .` / `powershell.exe /c start .` for viewing WSL directories from Windows. Source: <https://learn.microsoft.com/en-us/windows/wsl/filesystems> lines 36-48.
- Microsoft .NET CLI documentation says `dotnet publish` compiles the app and dependencies into a deployment-ready folder, accepts `-r|--runtime`, maps `-c`/`-o` to MSBuild properties, supports `-p` MSBuild properties, and can use `.pubxml` publish profiles. Source: <https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-publish> lines 37-59, 66-84, and 215-217.

### Related specs

- `.pi/project/spec/frontend/index.md`
- `.pi/project/spec/frontend/quality.md`
- `.pi/project/spec/backend/index.md`
- `.pi/project/spec/backend/quality.md`
- `.pi/project/spec/shared/index.md`
- `.pi/project/spec/shared/code-quality.md`
- `.trellis/workflow.md`

## Caveats / Not Found

- No build or publish command was executed during this research because the researcher role is limited to writing under the task `research/` directory; builds would create `bin/`, `obj/`, or `build/` outputs outside the allowed write area.
- The current Trellis active-task resolver reports no active task. The caller explicitly supplied `.pi/project/tasks/05-04-arknights-module-parity/` as the output task directory, so this artifact was written there.
- Bare `dotnet` was not available in the observed PowerShell PATH. Use `/mnt/c/Program Files/dotnet/dotnet.exe` from WSL or `C:\Program Files\dotnet\dotnet.exe` from Windows commands.
- `build.ps1` appends only Visual Studio Community paths under `C:\Program Files\Microsoft Visual Studio\2022` and `C:\Program Files\Microsoft Visual Studio\18`; this machine's discovered MSBuild path is `D:\vs2026\MSBuild\Current\Bin\MSBuild.exe`, so the script may need a PATH adjustment or an explicit launcher MSBuild call in this environment.
- The direct project publish path validates the app exe, but not the native launcher. Use the full `build.ps1` release layout when launcher parity matters.
