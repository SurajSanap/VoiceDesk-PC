# VoiceDesk Live

Live mode puts a small, movable voice and text panel above a Windows app. Ask where a control is, say “next” if several match, or review a short sequence of key presses in Microsoft Calculator.

![Illustration rendered from the WPF panel with a sample Calculator request and the one-time approval prompt](live-mode.png)

## Using the panel

The [binary distribution hold](preview-review.md) remains in effect. These instructions describe the development source.

1. Choose **Live mode** in Assistant or press **Ctrl + L** in the main window. Drag the VoiceDesk label to move the panel away from what you want to see.
2. Choose **Choose window**, then click the intended app or use Alt + Tab within 15 seconds. Check the selected process and choose **Connect**. Cancel if the name is unexpected or ambiguous. Some packaged apps appear as a generic Windows host.
3. Type a request and press **Enter**, or use the mic button or **Ctrl + Space** for one utterance. Only the final transcript is interpreted. Windows Speech combines a grammar for short commands with free-form English dictation. With the [local Whisper pack](whisper.md) installed, Live starts with Whisper English and follows the selection in Settings. Listen for one phrase at a time and wait for the transcript. The guide uses English command phrases and can match labels in other scripts.
4. Choose **Stop** or press **Esc** in the panel to cancel a request, pending approval, or highlight. When idle, the same controls return to the workspace. The expand icon always returns to the workspace. **Disconnect** ends window access while leaving the panel open.

| Try | What to expect |
| --- | --- |
| “Where is the History button?” | A mint outline appears around a visible match for about five seconds. |
| “Next”, “previous”, “show it again” | Search the same window again and cycle through the current matches. |
| “Show me plus”, then “press it” | One unique match and a verified Calculator key are required to offer approval. |
| “Calculate twelve times eight” or “calculate 12 × 8” | Review Clear, 1, 2, multiply, 8, equals. Choosing **Allow once** replaces the current calculation. Check the result in Calculator. |
| “Open Notepad” | Return to the usual workspace for plan review. The live connection ends. |

## Scope and limitations

- Access lasts up to five minutes from window selection. Switching to an unrelated window, minimizing the target, ending the session or locking the computer invalidates access. A new window needs a new grant. There is no background wake phrase in Live mode.
- Matching uses Windows UI Automation control names and bounds on demand. It looks for buttons, tabs, menu items, radio buttons, checkboxes and links. Password and edit controls are skipped. A scan visits up to 500 elements and reports up to 20 matches. Exact names outrank whole-word matches. Names in other apps are treated as untrusted data.
- Custom-drawn controls, closed menus, covered controls and apps with incomplete accessibility support can be missed. A moving window can leave an outline temporarily out of date. Recheck the visible target before acting. UI Automation can be slow or unresponsive.
- For automated key presses, use Microsoft Calculator in Standard mode with the keypad visible. Supported sequences use two nonnegative whole numbers with up to five digits each, one arithmetic operation and equals. English number words through sixty work. Division by zero and multi-operation expressions are rejected. Only digits, Clear, the four arithmetic operations and equals are available. Other apps are guide-only.
- Approval applies to the displayed sequence once. A stop request cannot undo a previous press or interrupt a Windows call already in progress. The panel reports requested presses and does not read back the numeric result. Keep hands off the keypad until it finishes or press Stop.
- The panel never streams the desktop, saves screenshots, sends accessibility labels to a provider, or types into another app. Keep private windows out of the session. Local processes can interfere with UI Automation. A material change in the target may require reconnecting.

## Design notes and sources

OpenAI’s [Skydive announcement](https://openai.com/index/meet-skydive/) describes simultaneous audio and desktop video processing. Its [user guide](https://help.openai.com/en/articles/20001745-using-skydive-on-mac-and-windows) illustrates switching between guidance and execution. VoiceDesk implements an independent local version of that interaction. It uses a bounded command parser and one-window control lookups. It has no dependency on ChatGPT or a model for screen understanding.

The Windows adapter uses a [worker thread for UI Automation](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-threading-issues), [physical screen coordinates](https://learn.microsoft.com/en-us/windows/win32/winauto/uiauto-screenscaling) and [Windows package identity](https://learn.microsoft.com/en-us/windows/win32/api/appmodel/nf-appmodel-getpackagefamilyname). The [Microsoft Calculator project](https://github.com/microsoft/calculator) provides reference material for the keypad. VoiceDesk checks supported automation IDs again before each press. It never falls back to sending input to arbitrary coordinates.

## Verification

Run `.\tools\Live-Test.ps1` in Windows PowerShell 5.1 to exercise the parser, approval flow, interruption, target changes and compact layouts with simulated controls. The existing `.\build.ps1 -Test` includes this suite. Add `-NativeFixture` to the standalone test script on an interactive Windows desktop to briefly show its own test window, exercise the real accessibility reader, check the outline and reject an unpackaged process. Use `-SpeechFixture` for nine in-memory voice requests with an installed en-US desktop recognizer and English synthesis voice. The suites do not select a user's app or open the microphone.

Before a release, independently check microphone input, keyboard navigation, Narrator, cancellation, multiple monitors and mixed display scaling. Verify the exact Calculator version, handle an obscured keypad, deny the first request, stop a second request mid-sequence and check a new calculation manually. Never use a quarantined build for testing.
