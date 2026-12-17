# VoiceDesk-PC

A Windows assistant for people who want to control desktop apps by voice and see exactly what will happen first. Our first workflow is preparing an alarm in Windows Clock for the user to save.

**Windows prototype** · Local grammar, typed fallback and one-time approvals. No cloud keys, background listener, telemetry or administrator access required.

## Run from source

Use 64-bit Windows 11, .NET Framework 4.8 or later and **Windows PowerShell 5.1**. Install Windows Clock and Calculator for those commands. The optional voice path requires the en-US desktop speech recognizer and a default microphone. Check Windows Settings → Privacy & security → Microphone for desktop access. If a policy blocks scripts or access, respect it and ask your administrator.

```powershell
git clone https://github.com/SurajSanap/VoiceDesk-PC.git
cd VoiceDesk-PC
.\build.ps1 -Test
.\bin\VoiceDesk.exe
```

Type and press Enter, or choose **Listen once**, speak one example, check the text and select **Review**. Escape stops listening while VoiceDesk has focus. Listening ends after one result or a roughly ten-second timeout. Speech can match the wrong command. Correct it before review. Deny the confirmation to cancel an app action.

| Example | Expected behavior |
| --- | --- |
| What time is it? | Show local time |
| Open Calculator | Ask before launching Calculator |
| Open Clock | Ask before requesting Windows Clock |
| Set an alarm for seven AM | Ask before preparing a 07:00 draft in Clock |
| Set an alarm for 7:35 PM | Typed minutes, 19:35 draft |

**An alarm is only created when you choose Save in Clock.** Check the actual time, AM/PM, repeat settings and sound first. Voice supports whole hours only. No dates or recurrence commands. Avoid editing Clock during automation. Stop is cooperative and cannot undo work or interrupt a hung Windows call. If focus moved to Clock, cancel its draft there.

The experimental draft adapter expects an English Clock window hosted by ApplicationFrameHost and specific accessibility IDs. Tested on Clock 11.2610.8.0 with 24-hour display. Other hosts, locales, updates or existing dialogs can prevent verification. If it fails, inspect Clock for a partial draft, cancel it and add the alarm manually. Check sleep and notification settings before relying on alerts.

## Validation and roadmap

Run `.\build.ps1 -Test` for offline parser and approval checks. Optional `.\build.ps1 -SpeechTest` adds an in-memory synthesized speech test with an English Windows voice. See [manual checks](tests/README.md). No live microphone test runs in CI.

Next are hands-free cancellation, routine rehearsal and read-only provider pilots. Wake phrases, AI services and executable plugins are design work only. Read the [evidence](docs/research.md), [design and roadmap](docs/design.md) and [integration contract](docs/integrations.md). Follow [issues](https://github.com/SurajSanap/VoiceDesk-PC/issues) or [discuss a workflow](https://github.com/SurajSanap/VoiceDesk-PC/discussions).

[Contributing](CONTRIBUTING.md) · [Community standards](CODE_OF_CONDUCT.md) · [Security](SECURITY.md) · [MIT license](LICENSE)
