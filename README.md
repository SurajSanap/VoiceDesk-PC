# VoiceDesk-PC

A Windows assistant for people who want to control desktop apps by voice and see exactly what will happen first. Our first workflow is preparing an alarm in Windows Clock for the user to save.

**Windows 0.3 preview** · Local speech, saved routines, focus timers and one-time approvals. Core commands need no cloud keys, background listener, telemetry or administrator access.

![VoiceDesk showing a two-step plan before approval](docs/voicedesk.png)

## Run from source

Use 64-bit Windows 11, .NET Framework 4.8 or later and **Windows PowerShell 5.1**. Install Windows Clock and Calculator for those commands. The optional voice path requires the en-US desktop speech recognizer and a default microphone. Check Windows Settings → Privacy & security → Microphone for desktop access. If a policy blocks scripts or access, respect it and ask your administrator.

```powershell
git clone https://github.com/SurajSanap/VoiceDesk-PC.git
cd VoiceDesk-PC
.\build.ps1 -Test
.\bin\VoiceDesk.exe
```

If another copy is open, build alongside it with `.\build.ps1 -Preview -Test` and run `.\bin\preview\VoiceDesk.exe`.

## Talk to VoiceDesk

* **Click the orb** or press **Ctrl + Space** in VoiceDesk. Wait for “Listening” and speak. Repeat unclear commands within 15 seconds. Type and press Enter for a silent alternative.
* **Global Ctrl + Alt + Space** is an optional shortcut for this session. Enable it in the footer to bring the running app forward and listen once from another window. Capture requires VoiceDesk to regain focus. Press the shortcut again to stop. If another program owns the shortcut, use the orb instead.
* **Hey VoiceDesk** starts a 60-second foreground session. Say “Hey Voice Desk what time is it” together or say “Hey Voice Desk”, pause, then ask within ten seconds. The overall deadline still applies. The first accepted command ends capture.
* **Dictate** transcribes one free-form phrase locally for up to 15 seconds. It only fills the command box. Check the words before using Review or AI proposal. Dictation can be less reliable than command mode.
* **Stop** with Escape, Ctrl + Space or the orb. In command and wake modes you can also say “cancel” or “stop listening”. Switching windows cancels capture. Background voices can trigger a match.

The meter shows input level, not recognition accuracy. Live words are provisional. If the meter stays near zero, check Windows Settings → System → Sound → Input, the mute switch and microphone permissions. The recognizer uses the default recording device.

Voice queries for time, date and battery run locally on recognition. Other commands populate the plan. Correct mistakes and choose **Review** to approve the exact list once. **Speak results** reads outcomes aloud using the installed voice. Leave it off in shared spaces.

| Example | Expected behavior |
| --- | --- |
| What time is it? | Show local time |
| Open Calculator | Ask before launching Calculator |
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
3. Say **run study time** after clicking the orb or **Hey Voice Desk run study time** in wake mode. Review and approve. Keep VoiceDesk open for the timer. A system sound and status indicate expiry. Use **Pause**, **Resume** or **Cancel timer** to control it. A paused timer still occupies the timer slot.

Join up to five distinct typed actions with “then” or “and”. Voice accepts single commands, saved routines and two-step phrases such as “open notepad then start a twenty five minute timer”. The first spoken step must open Notepad, Calculator or Clock. Try “wake me up at seven AM”, “please launch Notepad” or “set a timer for twenty minutes”. Put any alarm last. A running timer blocks a second timer plan. A failed step stops remaining work. Completed launches and timers remain in effect. App launches report requests, not proof of readiness.

Save up to 20 routines with names of 1–4 English words (32 characters maximum). Explicitly saved steps are stored in plain text in %LOCALAPPDATA%\VoiceDesk\routines.txt. Avoid private names. Use one editor at a time. No audio or activity history is written to disk.

**An alarm is only created when you choose Save in Clock.** Check the actual time, AM/PM, repeat settings and sound first. No dates or recurrence commands. Avoid editing Clock during automation. Stop is cooperative and cannot undo work or interrupt a hung Windows call. If focus moved to Clock, cancel its draft there.

The experimental draft adapter expects an English Clock window hosted by ApplicationFrameHost and specific accessibility IDs. Tested on Clock 11.2610.8.0 with 24-hour display. Other hosts, locales, updates or existing dialogs can prevent verification. If it fails, inspect Clock for a partial draft, cancel it and add the alarm manually. Check sleep and notification settings before relying on alerts.

## Optional AI proposals

Type a request such as “I want to take notes for twenty minutes” and choose **AI proposal**. Inspect the full prompt, choose OpenAI or Google Gemini, enter a personal API key for that provider and choose **Send once**. This is a cloud request and may cost money. Never paste credentials into the command box.

The provider can propose only the same local commands listed above. Review the steps carefully. **Send once** does not authorize execution. Save a useful proposal as a local routine to reuse it offline. No live API keys are used in tests. Provider availability and end-to-end responses are unverified. See [integration details](docs/integrations.md).

## Validation and roadmap

Run `.\build.ps1 -Test` for offline parser and approval checks. Optional `.\build.ps1 -SpeechTest` adds an in-memory synthesized speech test with an English Windows voice. See [manual checks](tests/README.md). No live microphone test runs in CI.

Next are real microphone and accessibility pilots and read-only integrations. Read the [evidence](docs/research.md), [design and roadmap](docs/design.md) and [integration contract](docs/integrations.md). Follow [issues](https://github.com/SurajSanap/VoiceDesk-PC/issues) or [discuss a workflow](https://github.com/SurajSanap/VoiceDesk-PC/discussions).

[Contributing](CONTRIBUTING.md) · [Community standards](CODE_OF_CONDUCT.md) · [Security](SECURITY.md) · [MIT license](LICENSE)
