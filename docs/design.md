# Product and architecture

Start with people who have limited hand use, people working with both hands occupied and developers switching tools. The first useful outcome is a reviewed time in Clock. Later a developer could say “start review”, see the selected repository and open a change alongside a timer.

## Decisions

Keep one repository while the UI, command types, tests and Windows adapter change together. Split only when an independently released integration needs separate access or release cadence. MIT permits redistribution and commercial extensions with notice. Check model and plugin licenses separately.

Version 0.4 replaces manually positioned Windows Forms controls with WPF on .NET Framework 4.8. The prior shell showed overlapping labels and stale paint on a maximized display. [WPF layout](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/layout) measures content in device-independent units. Embedded XAML, layout rounding, a [per-monitor DPI manifest](https://learn.microsoft.com/en-us/windows/win32/hidpi/setting-the-default-dpi-awareness-for-a-process) and a two-column fallback for narrower windows address that failure. Only the built-in XAML resource is loaded. The UI remains Windows-specific. A second host would require portable command types and new accessibility and automation adapters.

[Handy](https://github.com/cjpais/Handy) illustrates local speech capture followed by transcription. VoiceDesk uses bounded input and a simple energy threshold instead of a separate voice activity model. [PowerToys](https://github.com/microsoft/PowerToys) provides useful examples of keyboard access to small desktop utilities. The floating window, commands and authorization flow here are original implementations. [whisper.cpp](https://github.com/ggml-org/whisper.cpp) is an optional external runtime with separate license notices.

## Flow and boundaries

1. UI owns input, status, keyboard focus and cancellation. One explicit request activates capture. Floating mode separates a five-minute wake-only detector from a fresh single command session. Voice cannot authorize a plan. Switching sessions or suspending requests cancellation.
2. [System.Speech](https://learn.microsoft.com/en-us/dotnet/api/system.speech.recognition.speechrecognitionengine) runs a small local grammar cheaply with an installed recognizer. It can force a wrong match. Always preview. Compare [whisper.cpp](https://github.com/ggml-org/whisper.cpp) for open vocabulary against model download, memory and CPU costs. Evaluate [openWakeWord](https://github.com/dscripka/openWakeWord) separately for false triggers and model redistribution rights. Optional [local synthesis](https://learn.microsoft.com/en-us/dotnet/api/system.speech.synthesis.speechsynthesizer) should pause capture during playback and avoid speaking private text.
3. Parser produces a typed action. Future planners produce bounded lists of the same actions. Reject unknowns. Policy checks target and parameters, then requests approval of an immutable preview. Edits, cancellation or changed targets invalidate approval.
4. Executor prefers app API, then accessibility identifiers scoped to the expected app. Recheck before writing. No coordinate clicks. Consider a future local visual hint with explicit screen-region consent and human execution only. Verify each postcondition. Never retry a write on timeout.
5. Show outcome and next manual step. Store no persistent history by default. Future settings hold revocable grants, separate from a bounded history of action type, time and outcome. No transcript, paths or credentials in diagnostics.

## Delivery gates

* **0.1** Typed and one-shot voice input, time query, Clock, Calculator and reviewed alarm draft. Confirm launches. Stop listening with Escape. Test malformed text, denied consent and unexpected UI.
* **0.2** Three parallel tracks. (A) Opt-in wake phrase, voice cancel and spoken status. Measure missed triggers and false activations per listening hour with TV audio. (B) Local routine editor and contextual examples. (C) Read-only provider and connector trials behind the [integration boundary](integrations.md). Require keyboard-only and Narrator pilots before calling these accessible.
* **0.3** Multi-step rehearsal. Example “open Calculator and prepare a 7 AM alarm”. Display required apps, data and irreversible steps before execution. Resolve missing permissions before starting. Stop on cancellation, ambiguous results or changed state. Mark completed steps and skip the rest. Resume only after rechecking state and obtaining approval. Offer undo only with a verified inverse and unchanged target. Never close an app that may contain user work.
* **Later** Compare speech engines on the same consented corpus. Publish median and p95 latency, memory, battery impact and intent accuracy by language. Pilot additional OS adapters against the same contract tests.

Two experiments worth trying early are **rehearsal** (run preconditions without writes to expose broken shortcuts cheaply) and **repair one field** (after a wrong time, correct only minutes and approve the revised plan). Both can use typed slots without a cloud model.
