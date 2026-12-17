# VoiceDesk 0.4 preview · Detection review pending

**Do not run or distribute the affected build.** On December 17, 2026, Malwarebytes quarantined an unsigned local build of VoiceDesk.exe at launch. The detection was MachineLearning/Anomalous.97%. The detection report's SHA-256 matches the executable inside the local preview archive. Neither the executable nor that archive has been published to GitHub.

| Item | Value |
| --- | --- |
| Source | [1e707bb](https://github.com/SurajSanap/VoiceDesk-PC/commit/1e707bbc4218780054ebf3049ebd3a4a8301f04a) |
| Executable SHA-256 | `3537B1F9ADBD0AC9E65046263C41D19E8D2A30391FCEBA12F993FB3A68613C19` |
| Local archive SHA-256 | `B8680FE21963C1F4C9345E9FBCA5C3959E827737FF7EFD45E6464B6C2AE33401` |

## What we know

This is a Windows voice command prototype built with the .NET Framework C# compiler. It includes a WPF interface, opt-in microphone capture, a user-enabled hotkey, app launches and Clock automation, optional local Whisper transcription and an optional cloud request dialog. The local archive contains the app and the optional setup script. It excludes the external model and native Whisper runtime.

The automated tests and interface checks passed before the standalone launch attempt. Functional testing cannot establish whether the detection is a false positive. The hash identifies one local build only. The cause is unresolved.

## Review request

Please review the detection for the executable hash above and advise whether the file contains a confirmed threat or requires further analysis. Keep the file quarantined. Do not disable security software or add exclusions. Follow the [Malwarebytes support process](https://help.malwarebytes.com/hc/en-us/articles/31589211404571-Report-a-false-positive-to-Malwarebytes-Support). Avoid sharing personal paths, credentials, recordings or unredacted device logs.

Before binary distribution, obtain the vendor assessment, investigate any findings, review build provenance and dependencies, and test the approved artifact on an isolated Windows machine with protections enabled. Track the exact artifact hash and signing status alongside the result.
