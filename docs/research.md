# Where voice helps and where it breaks

Research snapshot, December 2026. These are qualitative leads. We have no representative survey or accuracy figures.

## What people reported

* An [assistive technology discussion](https://www.reddit.com/r/AssistiveTechnology/comments/1o4x39x/does_anyone_else_work_using_voice_control_voice/) describes missing control labels in daily work software, dependence on grids, and the effort of maintaining custom mappings. Test real workflows with keyboard and screen reader users. If a control disappears, name the failed step and offer a manual handoff.
* A [Windows assistant beta discussion](https://www.reddit.com/r/alphaandbetausers/comments/1yl0zff/windows_beta_jarvis_a_holdtotalk_desktop/) shows how easily people can misunderstand privacy when some features transmit screenshots. Show the exact outbound data and destination per request.
* The [Sentry maintainer's troubleshooting notes](https://github.com/alekslime/Sentry) separate microphone, wake and model problems. Keep typed commands usable independently and show which stage failed.

## Documented capabilities

[Windows Voice Access](https://support.microsoft.com/en-us/accessibility/windows/voice-access/use-voice-to-create-voice-access-shortcuts) already supports offline PC control and custom sequences. [Talon community](https://github.com/talonhub/community/blob/main/README.md) offers contextual command discovery and history. Users needing broad dictation today should try those tools. Our hypothesis is that reviewed, app-specific actions with verified results will help where generic shortcuts break.

[Windows UI Automation](https://learn.microsoft.com/en-us/dotnet/framework/ui-automation/ui-automation-overview) exposes properties and control patterns. Providers differ across apps. A [Clock URI discussion](https://learn.microsoft.com/en-us/answers/questions/2120027/i-want-to-fix-the-difference-between-launching-a-s) describes activation. We found no documented alarm creation contract. [Scheduled app notifications](https://learn.microsoft.com/en-us/windows/uwp/design/shell/tiles-and-notifications/scheduled-toast) could support reminders but can be dropped after five minutes. Even [Clock alerts](https://support.microsoft.com/en-us/windows/apps/how-to-use-alarms-and-timers-in-the-clock-app-in-windows) can depend on power and sleep settings.

## Local experiment

On one English Windows installation with Clock 11.2610.8.0, the package registered ms-clock:. Launch succeeded. AlarmButton rejected InvokePattern and accepted SelectionItemPattern.Select. AddAlarmButton opened a new flyout. DurationPicker accepted 19:35 via ValuePattern. HourPicker and MinutePicker returned 19 and 35. Canceled the draft. This establishes feasibility on one 24-hour setup only. No saved alarm, delivery, 12-hour display, other language or other version is established by this experiment.

## Questions for pilots

Ask users to complete one task with Voice Access and VoiceDesk, in alternating order. Count retries, wrong previews, manual interventions, abandonment, and time to verified completion. Include Indian English, noisy rooms, switch input, magnification and speech variation. Collect opt-in aggregate counts only. Ask which permission prompt was unclear and which action they would repeat.
