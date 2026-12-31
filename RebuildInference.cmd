@echo off
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /codepage:65001 /optimize+ /target:winexe /platform:x64 /out:StenoFox.Inference.exe /r:sherpa-onnx.dll,System.Core.dll,System.Runtime.Serialization.dll,System.Xml.dll InferenceWorker.cs Translator.cs Parakeet.cs LanguageSupport.cs NeuralSpeech.cs Intelligence.cs Streaming.cs SpeechGate.cs
if errorlevel 1 exit /b 1
if exist cuda\ggml-cuda-whisper.dll copy /y StenoFox.Inference.exe cuda\StenoFox.Inference.exe >nul
