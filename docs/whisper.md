# Optional offline multilingual dictation

VoiceDesk uses a separate CPU-only [whisper.cpp build](https://github.com/ggml-org/whisper.cpp/releases/tag/b5907) and the [large-v3 Turbo Q5 model](https://huggingface.co/ggerganov/whisper.cpp/blob/fb5ed9369c26eaf08392504d8446da431e0fffb9/ggml-large-v3-turbo-q5_0.bin) by default. The smaller alternative is the [multilingual base model](https://huggingface.co/ggerganov/whisper.cpp/tree/5359861c739e955e79d9a303bcbc70fb988958b1). The base application has no Whisper download step. To opt in, use Windows PowerShell on an x64 PC and run these commands in the source directory.

```powershell
.\tools\Whisper-Setup.ps1
.\tools\Whisper-Test.ps1 -Commands
```

For a preview build, use these commands instead.

```powershell
.\tools\Whisper-Setup.ps1 -Destination .\bin\preview\whisper
.\tools\Whisper-Test.ps1 -Preview
```

For a portable build, specify the path to a **new** folder named `whisper` beside the executable. The setup script downloads the 574 MB quantized Turbo model (or 148 MB Base with `-Variant Base`), the official b5907 Windows x64 CPU archive and two license notices. It verifies pinned SHA-256 digests and extracts only the CLI and required DLL set. No PATH, startup, firewall or system microphone settings are changed. The script refuses to overwrite an existing installation. If interrupted, check the adjacent `whisper-stage-*` folder for partial downloads. For an upgrade, close VoiceDesk and move the existing pack to a backup location before installing a new one. Keep exactly one model per pack. Restart VoiceDesk after setup. Confirm that the assistant displays **Whisper Turbo · EN**. English is the default for both the assistant and Live mode when a pack is present. For other languages choose a hint or Auto in Settings. Windows Speech remains selectable and handles the English wake phrase. To uninstall, close the app and remove only the optional `whisper` folder.

## Privacy and trust

The adapter checks the pinned file set and verifies both the model and executable bundle at each request, before opening the default Windows input. On Windows, it keeps read handles open during verification, recording and transcription to prevent ordinary writes and deletion of those files. It checks the directory contents again immediately before launch because the engine discovers libraries dynamically. Extra files, subfolders and linked entries are rejected. These checks cannot prevent every change to a writable directory. Keep the app, pack and parent directories in a location that only trusted users can modify. The CLI runs with the user's permissions and has no OS-level sandbox. The implementation uses no cloud API, key or network service during transcription. Never load third-party models or binaries from unreviewed locations.

Audio stays in memory. The recorder collects 16 kHz mono PCM for at most 12 seconds. VoiceDesk measures energy in 20 ms frames, estimates the background level, keeps a short lead-in, and ends capture after about 1.6 seconds of quiet following speech. Soft recordings get up to 16× gain with a peak limit. This is an energy detector and can confuse noise with speech. Muted or very quiet input can produce no result. The gate is sensitive to background noise. The native process receives WAV bytes through standard input and returns text through standard output, with a 45-second inference deadline. Cancellation stops the active operation. No audio file, log or transcript is written by the adapter. Text can be inaccurate or invented, even with good input. Review names, times and numbers before any further use. Automatic language detection can struggle with short and mixed-language phrases. A language hint helps. Recognition and command parsing have separate language coverage.

## Verification

The dedicated test script uses no microphone. Without the pack it checks silence, clipping, WAV formatting, argument rejection, pre-cancellation, file sharing, directory changes and cleanup after a failed verification. With the pack and an English desktop synthesis voice it also passes generated speech through the real CLI with English and automatic language selection. Add `-Commands` to exercise four synthetic Live requests through the audio gate, model and intent parser. One phrase is attenuated to 1/40 amplitude. A successful test establishes that the local model loads and the pipe works. It does not measure microphone performance, speech variation or non-English accuracy.

Manual checks should include a quiet room, background speech, system mute, a disabled device, cancellation during capture and inference, session lock, and a private offline test with a consenting speaker. Record only aggregate outcomes. A changed or extra package file must fail before capture.

The [ggml implementation](https://github.com/ggml-org/whisper.cpp/blob/b5907/LICENSE) and [OpenAI Whisper weights](https://github.com/openai/whisper#license) are MIT licensed. The installer includes their respective notices. The binaries and weights are separate downloads and are excluded from the source repository.
