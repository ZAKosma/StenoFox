# StenoFox Windows installer (0.20.0)

This is installer tooling for the existing 0.20.0 application, not a new speech engine.

## Build the installer from a fresh clone

Windows 10/11 x64, .NET Framework 4.8 or later and Inno Setup 6.3+ are required on the build PC. A Windows PowerShell 5.1 session is sufficient. Install Inno Setup from the official download page (https://jrsoftware.org/isdl.php) or run:

    winget install --id JRSoftware.InnoSetup -e

From the repository root:

    powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Installer.ps1

The command's execution-policy override applies only to that process. Inspect the script before running it. If Inno is installed elsewhere, pass -InnoCompiler with the full path to ISCC.exe.

The output is builds/<version>-<timestamp>-<suffix>/StenoFox-0.20.0-Setup-x64.exe, its SHA256SUMS.txt and BUILD-PROVENANCE.txt. The build uses a clean temporary directory and removes it on completion/failure. Allow at least 3 GB free for build staging and downloads. No old StenoFox installation is required. Do not distribute private data or source-tree binaries from an existing portable install.

## What Setup does

- Installs the app, separate inference worker, diagnostic utility and pinned CPU runtimes in Program Files.
- Bundles English and Italian Vosk, Vosk speaker model, multilingual Whisper Small Q5 and Silero VAD, so default English/Italian dictation can start offline without visiting Speech models. Other languages can be downloaded in the app.
- Installs the Microsoft-signed x64 Visual C++ redistributable if needed by its installer. .NET Framework 4.8+ is already present on current Windows 11; older Windows 10 builds lacking it are prompted to install it first.
- Creates a Start menu shortcut, optional desktop shortcut, Windows Installed Apps entry and a normal uninstaller. Asks the user to quit a running instance and does not intentionally terminate active dictation. Offers to launch as the original user, not as administrator.
- Preserves local profile settings, transcript history, recordings, recovery and managed models on upgrade/uninstall. Portable installs are not moved or deleted. If you previously enabled startup from a portable path, review the startup setting after migration; the old portable startup entry is not automatically rewritten by the installer.
- No optional CUDA or Parakeet bundle; the CPU Whisper runtime needs its supported AVX/AVX2/FMA/F16C CPU and runtime environment.

English, Italian, Whisper and Silero downloads are hash-pinned. The speaker ZIP is fetched from the official Vosk HTTPS source and its actual SHA256 is recorded (not independently pinned by default). For a locked release build, pass -SpeakerModelSha256 with an independently verified hash. NuGet versions are pinned and actual package hashes recorded; the VC++ prerequisite is fetched from Microsoft's official link and its Authenticode signature checked.

The installer is unsigned until a publisher signs the output. This tooling has not been compiled or executed with Inno Setup on native Windows yet. Do not distribute as production-certified until tested in a clean Windows VM: install, offline first launch, dictation, translation, microphone, uninstall, reinstall/upgrade, shortcut and data-retention behavior. Test the signed distributable before public release.
