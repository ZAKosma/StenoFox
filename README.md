# StenoFox

Your personal offline stenographer. A lightweight Windows dictation and conversation utility with a discreet floating transcription bar.

![Floating bar design preview](preview.png)

*Illustrative preview; native Windows rendering requires testing.*

## Features

- Live dictation: English, Italian, Spanish, French, German, Portuguese (experimental)
- Optional multilingual Whisper final refinement (Small or Base Q5)
- Configurable shortcuts, text insertion and live transcript previews
- Speech model manager with verified downloads and offline imports
- Offline multilingual conversation transcription and English translation
- Speaker tags, editable speaker labels and two-input capture
- Personal dictionary, contacts, pronunciation training and word usage
- Searchable transcript history, recovery and optional local audio playback

## Windows installation

0.14.0 is an update to the existing complete 0.12.0/0.13.0 installation. Close StenoFox and extract the update into its folder. Preserve the native DLLs, existing English/Italian model directories, small-q5.bin and speaker model. Windows x64, .NET Framework 4.8 and a microphone are required. Whisper requires AVX2 and the matching x64 Visual C++ runtime. The preview is unsigned.

Use the tray **Speech models** menu to download a model or import its exact upstream ZIP/BIN, then activate it. Downloaded models are stored under %LOCALAPPDATA%\StenoFox\Models. Legacy installation model folders remain supported. Every managed import is checked against an exact byte count and pinned SHA-256, staged and atomically activated. Speech is not uploaded.

### Model selection

Choose the language and live model in Settings > Dictation. Portuguese is experimental: the upstream lightweight model has materially weaker reported accuracy, and our first synthetic fixture produced no transcript. The manager can install six lightweight models and an enhanced English model. Settings > Performance selects the optional Whisper Base Q5 final pass or the existing Small Q5. The original Small is still used for conversations. Base is a smaller, potentially faster alternative, not a guaranteed accuracy improvement.

| Live language | Model |
|---|---|
| English | vosk-model-small-en-us-0.15; vosk-model-en-us-0.22-lgraph |
| Italian | vosk-model-small-it-0.22 |
| Spanish | vosk-model-small-es-0.42 |
| French | vosk-model-small-fr-0.22 |
| German | vosk-model-small-de-0.15 |
| Portuguese | vosk-model-small-pt-0.3 |

Voice edits are language-dependent and work in buffered dictation. Settings lists the commands; say each command separately. Each language retains an independent pronunciation profile. Contacts and dictionary are shared.

Automatic insertion routes supported Notepad controls via native editor messages and otherwise uses Unicode. Unicode-only and clipboard-and-review modes are selectable under Advanced. Copy-only does not type into another application and retains the held draft for review. The adaptive silence threshold is a conservative RMS-based endpoint heuristic, not Silero VAD.

## Build

Obtain the matching complete 0.12.0 release package; copy NAudio.dll and the native Vosk/Whisper DLLs, small-q5.bin, model/ and vosk-model-spk-0.4/ alongside this source. Optional model packs can be installed via the application. Run Rebuild.cmd to compile the Windows x64 .NET Framework app and RebuildCheck.cmd to compile diagnostics. Use the matching Whisper ABI.

See Checks14.txt for regression results. Native Windows GUI/audio/DPAPI testing and long-running resource tests remain necessary. See earlier checks for previous milestones.

## Local data

Existing VoxKey/StenoFox installations retain settings and private data in the original Windows user paths. Audio storage is optional and off by default. Do not commit private transcripts, recordings, settings or credentials.

## Licenses

StenoFox is MIT-licensed. The Vosk models listed above are Apache 2.0. The existing release includes Vosk 0.3.38, Vosk speaker model 0.4, NAudio 1.10.0, and the pinned Whisper.net.Runtime 1.8.1 with multilingual Whisper Small Q5. The optional Whisper Base model is from the Whisper.cpp model repository. The original Whisper model and Whisper.cpp are MIT-licensed; see included notices.

- https://alphacephei.com/vosk/models
- https://huggingface.co/ggerganov/whisper.cpp
- https://github.com/openai/whisper
- https://github.com/sandrohanea/whisper.net
- https://www.nuget.org/packages/NAudio/1.10.0

Model catalog pins are in LanguageSupport.cs. Verify each upstream model license before expanding the catalog.
