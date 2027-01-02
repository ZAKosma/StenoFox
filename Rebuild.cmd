@echo off
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /codepage:65001 /define:NETFRAMEWORK /win32icon:StenoFox.ico /resource:StenoFox.png,StenoFox.png /optimize+ /target:winexe /platform:x64 /out:StenoFox.exe /lib:"%fx%\WPF" /r:System.IO.Compression.dll,System.Security.dll,NAudio.dll,sherpa-onnx.dll,System.Runtime.Serialization.dll,System.Xml.dll,UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Core.dll Diagnostics.cs Productivity.cs ProductivityUI.cs MeetingNotes.cs CallAudio.cs ConversationIntelligence.cs TurnBrowser.cs Intelligence.cs PerformanceProbe.cs InferenceClient.cs NeuralSpeech.cs Parakeet.cs ModelStore.cs ModelManager.cs SpeechGate.cs LanguageSupport.cs Brand.cs StenoFox.cs Session.cs Target.cs Streaming.cs Settings.cs Preferences.cs Advanced.cs Bar.cs Interaction.cs Translator.cs Archive.cs Desk.cs Lifetime.cs AudioPipe.cs Dictation.cs Keystrokes.cs Notepad.cs Reader.cs Transcript.cs History.cs Editing.cs Recovery.cs Trainer.cs Pronunciation.cs Personal.cs DirectoryView.cs Speakers.cs SpeakerLabels.cs Recording.cs Playback.cs
if errorlevel 1 exit /b 1
call RebuildInference.cmd
if errorlevel 1 pause
