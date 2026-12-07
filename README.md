# Windows Repair Tool

A small Windows app that puts the built-in Windows repair commands (SFC, DISM and CHKDSK) behind one-click buttons, with live progress bars and a log you can copy or save.

> **AI disclosure:** This project was fully coded by AI. Every line of code and this README were written by AI tools, with a human choosing the features and testing it.

## Get the app

There are no published GitHub releases yet. Use one of these options:

### Build from source (Windows)

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). From the repository root:

```powershell
.\tools\gate.ps1
```

That runs format checks, build, tests, and `dotnet publish`. The executable is `publish/WindowsRepairTool.exe`.

Or publish only:

```powershell
dotnet publish src/WindowsRepairTool.csproj -c Release -p:DebugType=none -o publish
```

The project targets `net8.0-windows` WinForms, `win-x64`, self-contained, single file. No separate .NET runtime is required on the machine where you run the exe. `app.manifest` requests administrator elevation (UAC).

Building the solution on Linux or macOS works for tests thanks to `EnableWindowsTargeting`, but you need Windows to produce `WindowsRepairTool.exe`.

### Download from CI

On every push and pull request, the **build-windows** job in [Actions](https://github.com/SpudStateUSA/windows-repair-tool/actions) uploads **`WindowsRepairTool-win-x64`** as a workflow artifact (the built `WindowsRepairTool.exe`). Open the latest successful run on your branch, scroll to **Artifacts**, and download the zip.

CI also maintains **draft** releases tagged for automation only; those are not public distribution builds.

Windows SmartScreen may warn about an unsigned app. Click **More info → Run anyway** if you trust the binary you built or downloaded.

## Requirements

- Windows 10 or Windows 11, 64-bit (x64)
- Administrator rights. The app asks for elevation (UAC) on launch.
- Internet access only for DISM RestoreHealth, which may download clean files from Windows Update

## What each button does

The app only starts Microsoft's own tools from `C:\Windows\System32`. One command runs at a time.

| Button | Command it runs | What it does | Changes anything? |
| --- | --- | --- | --- |
| SFC Scan | `sfc /scannow` | Scans protected system files and repairs damaged ones from the local store | Yes, repairs files |
| DISM CheckHealth | `dism /Online /Cleanup-Image /CheckHealth` | Quick check of whether the Windows image is already flagged as corrupted | No |
| DISM ScanHealth | `dism /Online /Cleanup-Image /ScanHealth` | Deeper scan of the component store for corruption | No |
| DISM RestoreHealth | `dism /Online /Cleanup-Image /RestoreHealth` | Repairs the component store, downloading files from Windows Update if needed | Yes |
| CHKDSK C: Scan | `chkdsk C: /scan` | Online, read-only file system check of drive C:. No reboot | No |
| Component Cleanup | `dism /Online /Cleanup-Image /StartComponentCleanup` | Removes superseded update files from WinSxS to free space | Yes |

**Suggested order if something is wrong:** DISM RestoreHealth first, then SFC Scan.

### Other features

- A progress bar and status per command, read from the tool's own percentage output
- Exit status per command: green for success, orange for cancelled, red for failure or issues found. Each finished command shows a short plain-English reason, a suggested next step when needed, and the raw exit or SFC result code in smaller text. DISM's exit code 3010 shows as a restart-needed success.
- A live log, with Copy log, Save log… and Clear log buttons
- Links that open the CBS log (`C:\Windows\Logs\CBS\CBS.log`, written by SFC) and the DISM log (`C:\Windows\Logs\DISM\dism.log`) in Notepad
- Cancel stops the running command (with a warning for repairs), and closing the window while a command runs asks first
- Handles the different output encodings of these tools (UTF-16 from SFC, the OEM code page from DISM and CHKDSK) and their carriage-return progress lines

It does not collect or send any data.

## Layout review screenshots (manual, scaled display)

CI publishes **four** honest 96 DPI PNGs (minimum window 860×640 and client 980×760, restart + failure outcomes). GitHub-hosted runners are 96 DPI only, so **120% and 144% PNGs are not captured in CI**. Instead:

- Automated **layout/bounds tests** cover 120/144 DPI without BitBlt PNGs.
- On a Windows machine at your real display scaling, export the full matrix:

```powershell
.\tools\Export-ReviewScreenshots.ps1 -OutputDirectory .\review-shots
```

Or after `dotnet publish`:

```text
.\publish\WindowsRepairTool.exe --review-screenshots C:\path\to\outdir
```

This uses fake outcomes only (no repair commands run). Administrator is **not** needed for `--review-screenshots`.

## Build from source (details)

```text
git clone https://github.com/SpudStateUSA/windows-repair-tool
cd windows-repair-tool
.\tools\gate.ps1
```

See [Get the app](#get-the-app) for publish flags and output location.

## Project layout

```
src/
  Program.cs                  entry point
  MainForm.cs                 the window, the command list and the process runner
  ErrorExplainer.cs           maps exit codes and SFC output to plain-English outcomes
  WindowsRepairTool.csproj    build settings
  app.manifest                asks for administrator rights
  app.ico, app-icon.png       icon
tests/
  ErrorExplainerTests.cs      unit tests for outcome mappings
```

## Disclaimer

This software is provided **as is**, without warranty of any kind. You use it **at your own risk**. It runs SFC, DISM, and CHKDSK **as administrator** and can alter system files and the component store—**back up important data and create a restore point** before use.

This project is **not affiliated with, endorsed by, or sponsored by Microsoft Corporation**. **Windows** is a trademark of Microsoft Corporation.

## License

Released under the [MIT License](LICENSE) (Copyright (c) 2026 Jeremy Peterson).