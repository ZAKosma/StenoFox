# StenoFox

Your personal offline stenographer. A lightweight Windows dictation and conversation utility with a discreet floating transcription bar.

![Floating bar design preview](preview.png)

*Illustrative preview; native Windows rendering requires testing.*

## Features

- Live dictation: English, Italian, Spanish, French, German, Portuguese (experimental)
- Optional multilingual final refinement (Whisper Small/Base Q5 or Parakeet V3 INT8)
- Configurable shortcuts, text insertion and live transcript previews
- Speech model manager with verified downloads and offline imports
- Offline multilingual conversation transcription and English translation
- Speaker tags, editable speaker labels and two-input capture
- Personal dictionary, contacts, pronunciation training and word usage
- Searchable transcript history, recovery and optional local audio playback

## Windows installation

For a fresh Windows installer build, see [INSTALL-WINDOWS.md](INSTALL-WINDOWS.md). Run `Build-Installer.ps1` after installing Inno Setup; no previous portable installation is needed. The resulting setup executable includes CPU dependencies and default models.

0.20.0 is an unsigned release candidate for an existing complete 0.19.0 installation. Quit StenoFox, extract the update into a **separate folder**, then run Update.cmd and select the existing application directory. The helper verifies payload hashes, backs up originals and stages replacements. Rollback.cmd restores the most recent backup; Uninstall.cmd conservatively removes executables while retaining data and models. See INSTALL-0.20.0.txt. The worker protocol and archive formats are unchanged. Windows x64/.NET Framework 4.8 required. Native Windows validation remains pending.

Tray > Diagnostics shows local event categories (no transcript or audio), process memory and handles. Events are bounded to two rotating files; copy/clear controls are explicit. Run WindowsCheck.exe with a cycle count from 1 to 500 (default 50) for local insertion, protected storage and repeated dialog tests.

Use the tray **Speech models** menu to download a model or import its exact upstream ZIP/BIN, then activate it. Downloaded models are stored under %LOCALAPPDATA%\StenoFox\Models. Legacy installation model folders remain supported. Every managed import is checked against an exact byte count and pinned SHA-256, staged and atomically activated. Speech is not uploaded.

### Model selection

Choose the language and live model in Settings > Dictation. Portuguese is experimental: the upstream lightweight model has materially weaker reported accuracy, and our first synthetic fixture produced no transcript. The manager can install six lightweight models and an enhanced English model. Settings > Performance selects the optional Whisper Base Q5 final pass or the existing Small Q5. Choose Small or Base separately for conversations in Performance. Base is a smaller, potentially faster alternative, not a guaranteed accuracy improvement.

| Live language | Model |
|---|---|
| English | vosk-model-small-en-us-0.15; vosk-model-en-us-0.22-lgraph |
| Italian | vosk-model-small-it-0.22 |
| Spanish | vosk-model-small-es-0.42 |
| French | vosk-model-small-fr-0.22 |
| German | vosk-model-small-de-0.15 |
| Portuguese | vosk-model-small-pt-0.3 |

Voice edits are language-dependent and work in buffered dictation. Settings lists the commands; say each command separately. Each language retains an independent pronunciation profile. Contacts and dictionary are shared.

Automatic insertion routes supported Notepad controls via native editor messages and otherwise uses Unicode. Unicode-only and clipboard-and-review modes are selectable under Advanced. Copy-only does not type into another application and retains the held draft for review. The optional Silero neural VAD uses Sherpa-ONNX on CPU. Enable it in Advanced. Dictation still sends every frame to Vosk; conversation segmentation uses the selected detector. Missing model or managed initialization failures fall back to RMS.

## Productivity intelligence

Tray > Productivity profiles & shortcuts allows per-executable output,
formatting, final-pass and replacement overrides without changing global
settings. Exact finalized single-line voice shortcuts preserve literal text.
Profiles and shortcuts use the existing protected personal-data archive.
Library Notes offers editable extractive notes and candidate actions in four
templates, with optional AI generation through a locally installed Ollama
server. The application does not download an AI model, allows no remote endpoint,
proxy or redirect, and asks before sending text to the local server. Disable
Ollama's cloud features and use a local model; server configuration is external.
See [Ollama API](https://docs.ollama.com/api/generate) and
[local-only configuration](https://docs.ollama.com/faq).
Save notes as a separate library entry, or explicitly export unencrypted TXT.
Search supports quoted phrases and field filters for title, language, speaker,
linked/mentioned contact, type and audio presence.

## Conversation intelligence

Choose System audio to capture the Windows default playback endpoint using WASAPI,
or Mic + system audio for separate local and remote-source tracks. The latter
labels Speaker 1 as microphone and Speaker 2 as system audio, not individual remote
participants. Use headphones and confirm permission; everything on that endpoint
can be captured. Choose the default device before starting. Capture remains local.
Opt-in recording stores the two existing PCM tracks; playback mixes them. Silence
gaps are estimated from a monotonic clock, so precise hardware synchronization is
not guaranteed. The resampler accepts common PCM16/24/32 and float32 formats.

Automatic language detection is per turn. The original is recognized and
checkpointed before translation; English only requires one decode. Speaker-number
vocabulary hints are session-local, optional, and bounded to 240 UTF-8 bytes.
Unknown speakers do not receive a prompt. Voice clustering is approximate; labels
can be corrected after capture. Multiple speakers on the same simultaneous input
are not separated, and mixed-language phrases may need manual correction.

Open Timeline after capture or from Library to filter and jump to a speaker-tagged
turn, or play recorded audio from its timestamp. Timeline ordering is chronological
even when two inputs finish turns in a different order. Existing archives are compatible.

## Intelligent transcription

Settings > Intelligence offers literal text (default), optional stop-time sentence
polish for buffered dictation, or sentence-per-pause formatting. Explicit
punctuation phrases (for example, "insert comma") are optional; ordinary words
like "comma" remain literal. Settings lists the language-specific phrases.
Optional context terms and enabled personal vocabulary corrections feed a
bounded UTF-8 prompt into the buffered Whisper final pass. This is context
biasing, not voice training, and recognition improvement is not guaranteed.
Confidence hints show the last completed Vosk phrase's approximate score and
warn about low aggregate Whisper final-pass confidence. Scores are not calibrated
probabilities, are not stored, and are unavailable for Parakeet. No speech or
context leaves the computer.

## Build

Obtain the matching complete 0.12.0 release package; copy NAudio.dll and the native Vosk/Whisper DLLs, small-q5.bin, model/ and vosk-model-spk-0.4/ alongside this source. Optional model packs can be installed via the application. Run Rebuild.cmd to compile the Windows x64 .NET Framework app and RebuildCheck.cmd to compile diagnostics. Use the matching Whisper ABI. Copy sherpa-onnx.dll (net45), sherpa-onnx-c-api.dll, onnxruntime.dll from the pinned NuGet version 1.12.40, and the pinned Silero model from the update. See Neural-NOTICES.txt.

See Checks19.txt for regression results. Native Windows GUI/audio/DPAPI testing and long-running resource tests remain necessary. See earlier checks for previous milestones.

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

## Optional neural engine

Parakeet V3 INT8 is a CPU-only, non-streaming final refinement option. From Speech models, download or import the verified four-file model folder (671 MB), then choose Use selected. It retains Vosk live preview, vocabulary, voice commands, and recovered text; empty/failed managed final results use live text. Existing language selection still determines Vosk live recognition; Parakeet detects its supported European languages. Translation remains Whisper-only. Cold loads can take tens of seconds; use existing Whisper or Vosk-only settings for low resource usage. GPU acceleration is optional for Whisper; Parakeet and Silero remain CPU-only. Windows GPU and endurance measurements remain future work.

## Performance and optional acceleration (0.16.0)

CPU remains the default. Install the optional pinned CUDA pack in the application's cuda subfolder; never overwrite the CPU DLLs. Requires a compatible NVIDIA GPU, driver, CUDA 12.1+ toolkit and VC++ x64 redistributable. In Performance, choose Automatic or Prefer NVIDIA CUDA, then Test performance. CUDA is reported only after Whisper confirms a CUDA backend, with CPU fallback on initialization or decoding failure.

The final-pass/translation model runs in a dedicated child with two inherited anonymous pipes, bounded input and deadlines. The child is terminated on timeout, cancellation, or failure. Prewarming is opt-in and only holds the chosen model for the active buffered session; no heavy model remains resident when idle. The existing Live model cache setting applies to Vosk. Whisper and Parakeet still require prior model installation. The benchmark uses the included fixed synthetic 16 kHz sample, not user data. It reports startup/decode times, peak worker resident memory (not VRAM), and warm real-time factor.

Rebuild.cmd also invokes RebuildInference.cmd to build StenoFox.Inference.exe. If rebuilding against an installed CUDA pack, the worker binary is copied to the cuda subfolder; keep the pinned runtime DLLs and managed Sherpa DLL there. WorkerTest.cs and WorkerMock.cs exercise the process protocol and simulated CUDA failure paths independently of Windows UI. No GPU throughput claim is made without hardware validation.
