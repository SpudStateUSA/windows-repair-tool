# Windows Repair Tool

A small Windows app that puts the built-in Windows repair commands (SFC, DISM and CHKDSK) behind one-click buttons, with live progress bars and a log you can copy or save.

> **AI disclosure:** This project was fully coded by AI. Every line of code and this README were written by AI tools, with a human choosing the features and testing it.

> [!WARNING]
> This tool runs Windows system repair commands **as administrator**. They can change system files and the component store. **Create a restore point first** (Start → "Create a restore point") and back up anything important. Use it at your own risk; there is no warranty (see [LICENSE](LICENSE)).

## Download

Get `WindowsRepairTool.exe` from the [latest release](https://github.com/jeremyp15/windows-repair-tool/releases/latest). It is a single self-contained file: nothing to install, and no .NET runtime needed.

SHA-256 (v1.0.0):

```
2edecadcfc85f2cf82803e123025de70fdc6287c60981f4cdd9e668f518098de  WindowsRepairTool.exe
```

Check it in PowerShell with `Get-FileHash .\WindowsRepairTool.exe -Algorithm SHA256`.

Windows SmartScreen may warn about an unsigned app. Click **More info → Run anyway** if you trust the download.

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

This uses fake outcomes only (no repair commands run). Requires administrator is **not** needed for `--review-screenshots`.

## Build from source

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Building works on Windows, and also on Linux or macOS thanks to `EnableWindowsTargeting`.

```
git clone https://github.com/jeremyp15/windows-repair-tool
cd windows-repair-tool/src
dotnet publish -c Release -p:DebugType=none -o ../publish
```

The project file already sets the release settings: `net8.0-windows` WinForms, `win-x64`, self-contained, single file with native libraries included and compression on. The output is `publish/WindowsRepairTool.exe`. `app.manifest` sets `requireAdministrator`.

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

## License

[MIT](LICENSE)
