# StenoFox

**Your personal offline stenographer.** A lightweight Windows dictation and conversation utility with a discreet floating transcription bar.

![Floating bar design preview](preview.png)

*Illustrative preview. Native Windows rendering has not yet been verified.*

## Features

- Live English and Italian dictation and optional Whisper final refinement
- Configurable shortcuts, insertion and live transcript previews
- Offline multilingual conversation transcription and English translation
- Speaker tags, editable speaker labels and two-input capture
- Personal dictionary, contacts, pronunciation training and word usage
- Searchable transcript history, recovery and optional local audio playback

## Download

The Windows x64 preview build (0.13.0) is distributed as an update to the complete 0.12.0 release ZIP. Keep the existing runtime libraries and models. Extract the 0.13.0 update into the same folder while StenoFox is closed. Extract the archive into a permanent folder, launch StenoFox.exe, and follow setup. F8 is the default dictation key.

Windows 64-bit with .NET Framework 4.8 and a working microphone is required. Whisper features require AVX2 and the x64 Visual C++ runtime. The preview build is unsigned.

## Italian dictation

Choose Italiano in Settings > Dictation or the tray language menu. The model folder must be named `model-it` alongside the executable. Live dictation and optional Whisper final refinement stay in Italian; conversation translation continues to translate to English. For buffered or hold-to-talk dictation, say “a capo”, “nuovo paragrafo” or “cancella ultima frase” separately when voice editing is enabled. Pronunciation profiles are language-specific. The dictionary and contacts remain shared. English remains the default for existing users.

## Build from source

On Windows, obtain the matching complete 0.12.0 release package. Copy its DLLs, `small-q5.bin`, `model/` `model-it/` and `vosk-model-spk-0.4/` alongside this source. Keep the versions matched because the native Whisper bindings depend on the runtime ABI.

Run `Rebuild.cmd` to compile StenoFox.exe. Run `RebuildCheck.cmd` to compile the optional Windows diagnostic. The scripts use the installed 64-bit .NET Framework compiler. Do not run tests marked as Linux fixtures on Windows without adapting their fixture paths.

See Checks12.txt for prior regression results and Checks13.txt for the Italian update checks. Windows GUI, audio-device behavior and Windows data protection still require native testing.

## Local data

Existing VoxKey installations retain their data and settings under the original Windows user paths. Audio storage is optional and off by default. Do not commit local transcripts, recordings, personal settings or credentials.

## Third-party components

The matching release contains Vosk 0.3.38, the small English Vosk 0.15 model, the Vosk 0.4 speaker model, NAudio 1.10.0, and Whisper.net.Runtime 1.8.1 with the multilingual small Q5_1 Whisper model. Relevant third-party license notices accompany the source and release. Check the upstream distribution terms before publishing release binaries.

- [Vosk](https://www.nuget.org/packages/Vosk/0.3.38)
- [Vosk models](https://alphacephei.com/vosk/models)
- [NAudio](https://www.nuget.org/packages/NAudio/1.10.0)
- [Whisper runtime](https://www.nuget.org/packages/Whisper.net.Runtime/1.8.1)
- [Whisper model](https://huggingface.co/ggerganov/whisper.cpp/blob/main/ggml-small-q5_1.bin)

StenoFox is MIT-licensed. The Italian small Vosk model (0.22) is distributed under Apache 2.0; see Apache-2.0.txt. The included third-party license texts concern their respective components.
