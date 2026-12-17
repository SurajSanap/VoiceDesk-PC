# Windows acceptance checks

Use a test desktop without sensitive data. Start with Clock dialogs closed. Never save a test alarm.

1. Type “what time is it” and compare with Windows. Submit “open cmd” and expect an unknown command.
2. Review “open calculator”. Decline and confirm no launch. Approve once and verify Calculator appears. Repeat with Clock.
3. Request an alarm for 7 AM, then separately for 7:35 PM. Verify confirmation, the native fields and AM/PM. Cancel each draft. Check for no additional saved alarms. Repeat while an existing test dialog is open and ensure it is untouched.
4. With microphone access disabled click the orb. Confirm typing still works. With a consenting tester, enable access, test speech, silence, Escape and background audio. Verify no app or timer dispatch before review and that Windows releases the microphone. Do not retain recordings.
5. Repeat with keyboard only and Narrator. Record missing names, status announcements and focus failures. Check high contrast and display scaling. Do not assume voice approval or full hands-free use.
6. Test wake mode with and without the prefix, voice cancel, changing windows, session lock and timeout. Check microphone release before spoken results. Log aggregate misses and false triggers per hour only.
7. Save a two-step routine, reload it after restarting, deny it, then approve it. Check a second timer request blocks the entire plan. Cancel the timer separately. Verify deletion and malformed settings recovery.
8. Click the orb or press Ctrl + Space. Verify the level responds to speech, a rejected phrase allows a retry, and Escape clears provisional captions. In wake mode pause after “Hey Voice Desk”. Try a command within ten seconds and again after expiry. Check Dictate never runs a recognized phrase or sends it to AI.
9. Enable the optional global shortcut. Verify a second instance cannot claim the same combination. Check focus, minimize/restore, modal dialogs, session lock, cancellation and shortcut release. Confirm a fresh launch defaults to off.
10. Compare battery status with Windows. Pause a running timer, verify the countdown stops and a second timer is denied, then resume and cancel.
11. In floating mode switch applications, stop from the overlay, then try a fresh session with “Hey Voice Desk” and a pause. No prior text should be used for a new plan. Confirm one command ends the session and no step runs before review.
12. Repeat the layout checks on small and maximized windows at 100%, 125% and 150% scaling. Inspect navigation, overlay, timer and approval dialog. Verify Reduce motion and keyboard focus. The automated workspace script checks sizes off-screen. It cannot establish physical display or screen reader behavior.

The optional speech suite feeds synthesized WAV streams through the same asynchronous callbacks as microphone input. It covers wake gating, a pause between utterances, cancellation, two-step commands and dictation. Recognition varies with installed voices. These tests do not measure real-world accent or noise performance.

Local development verified the typed time and unknown-command UI, synthetic calculator speech, adapter launches and canceled 07:00 and 19:35 drafts. End-to-end microphone and assistive technology testing remain open.

Regression check for URI activation: leave a 07:00 draft open, request 12 PM and then request Open Clock. Both should report an existing dialog. Confirm the original time remains unchanged and cancel it. Reactivating the Clock URI before checking the dialog can discard unsaved input.
