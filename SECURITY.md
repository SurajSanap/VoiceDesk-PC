# Security and privacy

Use [private vulnerability reporting](https://github.com/SurajSanap/VoiceDesk-PC/security/advisories/new) for vulnerabilities in main (the supported development line). Include commit, OS and app versions, sanitized reproduction steps, impact and any workaround. Avoid public issues, real credentials, recordings or personal files. Maintainers should acknowledge privately, reproduce, coordinate remediation and disclose after a fix. No guaranteed response time.

## Trust boundaries

* Local date, time and previews may run automatically. Microphone use requires an explicit one-shot or 60-second foreground wake request and Windows access. Use Windows privacy settings to revoke it. Never request elevation or firewall exceptions. Spoken feedback can disclose results to people nearby.
* Saved routines are plain text in the local user profile. Treat them as untrusted. Reparse the full list and confirm non-query plans on each use. The only file feature is this fixed settings file. No custom executable, arguments or nested routines.
* Require approval for each fixed app launch or Clock draft. Leave saving to the user. Audio from a nearby speaker can impersonate the user. Voice and recognition confidence are never authorization.
* The only network feature is the optional AI proposal dialog. It sends a visible prompt and a personal API key to the selected fixed HTTPS endpoint after Send once. No background uploads. Never put a shared application key in a desktop build. Keys are transient managed strings and cannot be guaranteed erased from memory. Provider retention, billing and network metadata are outside the app's control. Cancel cannot retract sent data.
* General file access, plugins and screen capture are outside this prototype. Future access needs separate, revocable grants per file or folder, origin, plugin and operation. Require fresh nonvoice approval for sending data, writes and sensitive actions. No arbitrary code, destructive operations, security changes, purchases or automated credential entry.
* Treat all external content as data. Validate every proposal locally. On ambiguity, lost permission or unexpected UI stop and report partial state. Inspect Clock manually before retrying. Local users and other processes with desktop access can interfere. This is not a security boundary against a compromised PC.
* Do not log voice, secrets or raw commands to disk. Review changes to workflows and permissions carefully. Never run untrusted pull requests with secrets or write tokens.
