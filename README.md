# StenoFox

**Your personal offline stenographer.** A lightweight Windows dictation and conversation utility with a discreet floating transcription bar.

![Floating bar design preview](preview.png)

*Illustrative preview. Native Windows rendering has not yet been verified.*

## Features

- Live English dictation and optional Whisper final refinement
- Configurable shortcuts, insertion and live transcript previews
- Offline multilingual conversation transcription and English translation
- Speaker tags, editable speaker labels and two-input capture
- Personal dictionary, contacts, pronunciation training and word usage
- Searchable transcript history, recovery and optional local audio playback

## Download

The Windows x64 preview build (0.12.0) is distributed as a complete release ZIP. It includes the speech models and runtime libraries needed for offline transcription. Extract the archive into a permanent folder, launch StenoFox.exe, and follow setup. F8 is the default dictation key.

Windows 64-bit with .NET Framework 4.8 and a working microphone is required. Whisper features require AVX2 and the x64 Visual C++ runtime. The preview build is unsigned.

## Build from source

On Windows, obtain the matching complete 0.12.0 release package. Copy its DLLs, `small-q5.bin`, `model/` and `vosk-model-spk-0.4/` alongside this source. Keep the versions matched because the native Whisper bindings depend on the runtime ABI.

Run `Rebuild.cmd` to compile StenoFox.exe. Run `RebuildCheck.cmd` to compile the optional Windows diagnostic. The scripts use the installed 64-bit .NET Framework compiler. Do not run tests marked as Linux fixtures on Windows without adapting their fixture paths.

See Checks12.txt for the latest automated regression results. Windows GUI, audio-device behavior and Windows data protection still require native testing.

## Local data

Existing VoxKey installations retain their data and settings under the original Windows user paths. Audio storage is optional and off by default. Do not commit local transcripts, recordings, personal settings or credentials.

## Third-party components

The matching release contains Vosk 0.3.38, the small English Vosk 0.15 model, the Vosk 0.4 speaker model, NAudio 1.10.0, and Whisper.net.Runtime 1.8.1 with the multilingual small Q5_1 Whisper model. Relevant third-party license notices accompany the source and release. Check the upstream distribution terms before publishing release binaries.

- [Vosk](https://www.nuget.org/packages/Vosk/0.3.38)
- [Vosk models](https://alphacephei.com/vosk/models)
- [NAudio](https://www.nuget.org/packages/NAudio/1.10.0)
- [Whisper runtime](https://www.nuget.org/packages/Whisper.net.Runtime/1.8.1)
- [Whisper model](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-small-q5_1.bin)

StenoFox's own project license has not yet been selected. The included license texts concern third-party components.
