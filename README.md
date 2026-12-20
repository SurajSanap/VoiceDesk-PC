# VoiceDesk-PC

> **0.4 binary distribution is on hold.** Malwarebytes quarantined one local preview executable. The cause is unresolved. Do not run or distribute the affected build. Read the [detection review](docs/preview-review.md) for the exact hashes and status.

Control Windows apps with speech or text. See what will happen, correct the plan and approve each run. Try “open Notepad then start a twenty five minute timer”.

**Windows 0.5 development source** · Compact assistant, optional offline Qwen3 planning, local Whisper speech recognition and local commands in English, Hindi and Hinglish. No cloud keys, telemetry or administrator access required for core commands.

![VoiceDesk assistant with a microphone, command field and quick actions](docs/voicedesk.png)

The menu in the top left opens Routines, Activity and Settings. It also holds Dictate, Hey VoiceDesk, Mini mode, voice replies and optional cloud proposals.

## Local command planning

Type a request and press **Enter**. Known commands work directly. For an unfamiliar request, VoiceDesk offers to download [Qwen3 4B Instruct](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) and [llama.cpp](https://github.com/ggml-org/llama.cpp/releases/tag/b13548) once. You can also use **Menu → Settings → Download Qwen3 4B**. The download is about 2.53 GB. Allow 3 GB of free space on an x64 Windows PC with a writable application directory. No OpenAI or Gemini account is needed.

Try “I want to take notes for twenty minutes”. Inspect the model’s suggestion, correct it if necessary, then review the plan. You decide whether to allow a PC action. Local AI may misunderstand names, durations or intent. It cannot run a shell, read files or change settings. Whisper turns speech into text. Qwen3 proposes commands from that text. For free-form voice requests, install the [Whisper pack](docs/whisper.md) or use **Menu → Dictate** and press Enter. Unmatched direct voice requests can use the installed model automatically. Disable that for this session in Settings.

## Live mode · development source

Press **Ctrl + L** to open a floating panel. Connect one window, ask “Where is History?” and follow up with “Next” or “Show it again”. In Microsoft Calculator, try “calculate 12 times 8” and check the exact key sequence before approving it. Other apps are guide-only. The panel uses local Windows accessibility information and never streams the desktop. See the [Live mode guide and limits](docs/live-mode.md).

![VoiceDesk Live showing an example calculation and approval prompt](docs/live-mode.png)

## Development setup

Use 64-bit Windows 11, .NET Framework 4.8 or later and **Windows PowerShell 5.1**. Install Windows Clock and Calculator for those commands. The optional voice path requires the en-US desktop speech recognizer and a default microphone. Check Windows Settings → Privacy & security → Microphone for desktop access. If a policy blocks scripts or access, respect it and ask your administrator.

```powershell
git clone https://github.com/SurajSanap/VoiceDesk-PC.git
cd VoiceDesk-PC
.\build.ps1 -Test
```

Use `.\build.ps1 -Preview -Test` for a separate test output directory. Keep endpoint protection enabled. Leave blocked files quarantined.

## Talk to VoiceDesk

* **Click the orb** or press **Ctrl + Space** in VoiceDesk. Wait for “Listening” and speak. Repeat unclear commands within 15 seconds. Type and press Enter for a silent alternative.
* **Global Ctrl + Alt + Space** is an optional shortcut for this session. Enable it in Settings to bring the running app forward and listen once from another window. Capture requires VoiceDesk to regain focus. Press the shortcut again to stop. If another program owns the shortcut, use the orb instead.
* **Mini mode** opens a floating controller. Drag its label to move it, choose Speak for one command or Expand to return.
* **Hey VoiceDesk → Here** starts a 60-second foreground session with Windows Speech. Say “Hey Voice Desk what time is it” together or say “Hey Voice Desk”, pause, then ask within ten seconds. The overall deadline still applies.
* **Hey VoiceDesk → Float** listens for the English wake phrase for up to five minutes while you work in another window. Pause after the wake phrase. Wait for the indicator to say Listening, then give one command. A fresh capture uses your selected engine. Check the text in the main window. Nothing runs automatically from this mode.
* **Dictate** transcribes one free-form phrase locally for up to 15 seconds. It only fills the command box. Check the words before pressing Enter or choosing Ask cloud AI. Dictation can be less reliable than command mode.
* **Stop** using the visible stop control or press Escape in the focused window. Windows command mode also supports “cancel” and “stop listening”. Switching away cancels ordinary capture. Floating wake mode intentionally keeps listening. Locking Windows or suspending the PC cancels capture. Background voices can trigger a match.

The meter shows input level, not recognition accuracy. Live words are provisional. If the meter stays near zero, check Windows Settings → System → Sound → Input, the mute switch and microphone permissions. The recognizer uses the default recording device.

Foreground Windows voice queries for time, date and battery run locally on recognition. Other commands populate the plan. Correct mistakes and press Enter or the up arrow button to review. An alarm without AM or PM offers a choice. **Voice replies** reads outcomes aloud. **Activity** keeps up to 30 results in memory for this session. Clear it at any time.

### Offline language support

Choose **Settings → Speech recognition**. Without a model pack, VoiceDesk uses Windows Speech. The [offline installer](docs/whisper.md) adds multilingual Whisper large-v3 Turbo on x64 Windows. With a pack installed, VoiceDesk starts in Whisper English for short commands. Check the engine name on the home screen and wait for **Listening** before speaking. Select Hindi for Hindi dictation or Whisper · Auto for mixed input. Audio capture is capped at 12 seconds. Transcription can take longer. Review the text and any suggested steps yourself. Dictation has broader language coverage than commands.

Try these typed examples even without the model. Unrecognized phrases never run a partial plan.

| Request | Preview |
| --- | --- |
| कैलकुलेटर खोलो | Open Calculator |
| सुबह सात बजे का अलार्म लगाओ | Prepare 07:00 in Clock |
| notepad kholo aur phir pachis minute ka timer lagao | Open Notepad, then start a 25 minute timer |

### English examples

| Example | Expected behavior |
| --- | --- |
| What time is it? | Show local time |
| Open Calculator | Ask before launching Calculator |
| Open File Explorer | Ask before opening the Windows file manager |
| Open sound settings | Open the Sound settings page after approval |
| Open Bluetooth settings | Open the Bluetooth page after approval |
| Open display settings | Open the Display page after approval |
| Open Wi-Fi settings | Open the Wi-Fi page when available |
| Open Clock | Ask before requesting Windows Clock |
| Set an alarm for seven AM | Ask before preparing a 07:00 draft in Clock |
| Set an alarm for seven thirty five PM | 19:35 draft, also accepts typed 7:35 PM |
| Set an alarm for seven oh five AM | 07:05 draft |
| What day is it | Show local date |
| How much battery is left? | Show Windows battery percentage and power source when available |
| Open Notepad | Request the Windows text editor |
| Start a twenty five minute timer | One local countdown from 1 to 60 minutes |

## Build a routine

1. Type **open notepad then start a 25 minute timer**. Inspect the numbered plan without executing it.
2. Choose **Routines**, enter **study time** in the routine name box and choose **Save routine**. Select the name later to edit or delete it.
3. Say **run study time** after clicking the orb. Review and approve. Keep VoiceDesk open for the timer. A system sound and status indicate expiry. Use **Pause**, **Resume** or **Cancel timer** to control it. A paused timer still occupies the timer slot.

Join up to five distinct typed actions with “then” or “and”. Voice accepts single commands, saved routines and two-step phrases such as “open notepad then start a twenty five minute timer”. The first spoken step must open Notepad, Calculator or Clock. Try “wake me up at seven AM”, “please launch Notepad” or “set a timer for twenty minutes”. Put any alarm last. A running timer blocks a second timer plan. A failed step stops remaining work. Completed launches and timers remain in effect. App launches report requests, not proof of readiness.

Save up to 20 routines with names of 1–4 English words (32 characters maximum). Explicitly saved steps are stored in plain text in %LOCALAPPDATA%\VoiceDesk\routines.txt. Avoid private names. Use one editor at a time. No audio or activity history is written to disk.

**An alarm is only created when you choose Save in Clock.** Check the actual time, AM/PM, repeat settings and sound first. No dates or recurrence commands. Avoid editing Clock during automation. Stop is cooperative and cannot undo work or interrupt a hung Windows call. If focus moved to Clock, cancel its draft there.

The experimental draft adapter expects an English Clock window hosted by ApplicationFrameHost and specific accessibility IDs. Tested on Clock 11.2610.8.0 with 24-hour display. Other hosts, locales, updates or existing dialogs can prevent verification. If it fails, inspect Clock for a partial draft, cancel it and add the alarm manually. Check sleep and notification settings before relying on alerts.

## Optional cloud proposals

Type a request such as “I want to take notes for twenty minutes” and choose **Menu → Ask cloud AI**. Inspect the full prompt, choose OpenAI or Google Gemini, enter a personal API key for that provider and choose **Send once**. This is a cloud request and may cost money. Never paste credentials into the command box.

The provider can propose only the same local commands listed above. Review the steps carefully. **Send once** does not authorize execution. Save a useful proposal as a local routine to reuse it offline. No live API keys are used in tests. Provider availability and end-to-end responses are unverified. See [integration details](docs/integrations.md).

## Validation and roadmap

Run `.\build.ps1 -Test` for offline parser and approval checks. Optional `.\build.ps1 -SpeechTest` adds an in-memory synthesized speech test with an English Windows voice. See [manual checks](tests/README.md). No live microphone test runs in CI.

Next are real microphone and accessibility pilots and read-only integrations. Read the [evidence](docs/research.md), [design and roadmap](docs/design.md) and [integration contract](docs/integrations.md). Follow [issues](https://github.com/SurajSanap/VoiceDesk-PC/issues) or [discuss a workflow](https://github.com/SurajSanap/VoiceDesk-PC/discussions).

[Contributing](CONTRIBUTING.md) · [Community standards](CODE_OF_CONDUCT.md) · [Security](SECURITY.md) · [MIT license](LICENSE)
