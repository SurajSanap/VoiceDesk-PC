# Windows acceptance checks

Use a test desktop without sensitive data. Start with Clock dialogs closed. Never save a test alarm.

1. Type “what time is it” and compare with Windows. Submit “open cmd” and expect an unknown command.
2. Review “open calculator”. Decline and confirm no launch. Approve once and verify Calculator appears. Repeat with Clock.
3. Request an alarm for 7 AM, then separately for 7:35 PM. Verify confirmation, the native fields and AM/PM. Cancel each draft. Check for no additional saved alarms. Repeat while an existing test dialog is open and ensure it is untouched.
4. With microphone access disabled try Listen once. Confirm typing still works. With a consenting tester, enable access, test speech, silence, Escape and background audio. Verify no app or timer dispatch before review and that Windows releases the microphone. Do not retain recordings.
5. Repeat with keyboard only and Narrator. Record missing names, status announcements and focus failures. Check high contrast and display scaling. Do not assume voice approval or full hands-free use.
6. Test wake mode with and without the prefix, voice cancel, changing windows, session lock and timeout. Check microphone release before spoken results. Log aggregate misses and false triggers per hour only.
7. Save a two-step routine, reload it after restarting, deny it, then approve it. Check a second timer request blocks the entire plan. Cancel the timer separately. Verify deletion and malformed settings recovery.

Local development verified the typed time and unknown-command UI, synthetic calculator speech, adapter launches and canceled 07:00 and 19:35 drafts. End-to-end microphone and assistive technology testing remain open.

Regression check for URI activation: leave a 07:00 draft open, request 12 PM and then request Open Clock. Both should report an existing dialog. Confirm the original time remains unchanged and cancel it. Reactivating the Clock URI before checking the dialog can discard unsaved input.
