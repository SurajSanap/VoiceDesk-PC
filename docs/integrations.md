# Integration proposal • no plugin loader in the MVP

| Official surface | Proposed use and boundary |
| --- | --- |
| [OpenAI tools](https://developers.openai.com/api/docs/guides/tools) and [ChatGPT plugin development](https://developers.openai.com/plugins) | Send selected text to an API model for a structured proposal. A ChatGPT-facing integration would require separate host configuration and supported tools. Never assume a desktop session supplies API credentials or local control. |
| [Gemini function calling](https://ai.google.dev/gemini-api/docs/function-calling) | Translate function calls to the same proposal format. Disable SDK auto-execution. Verify model support and pricing before opt-in. |
| [GitHub Apps](https://docs.github.com/en/apps/creating-github-apps/about-creating-github-apps/about-creating-github-apps) | Request installation on selected repositories with pull request read access first. Installation and user permissions constrain results. Keep app signing keys off clients. No merge permission in the pilot. |
| [VS Code commands](https://code.visualstudio.com/api/extension-guides/command) | Pair a companion extension with a fixed command list. Commands depend on installed extensions and context. Reject arbitrary command IDs, command URIs, terminal input and untrusted workspaces. |
| [MCP tools](https://modelcontextprotocol.io/specification/2025-06-18/server/tools) | Optional client adapter for discovery and calls. Validate schemas and pin server identity. Treat descriptions, annotations and results as untrusted data. Discovery grants nothing. |

## Contract sketch

Example manifest for a read-only adapter

```json
{"api":1,"id":"example.review","version":"0.1.0","actions":["review.list"],"permissions":["github.pull_requests.read"],"hosts":["api.github.com"],"data":["selected_repository"]}
```

The host owns schemas, risk ratings and a strict capability registry. Use length-limited JSON-RPC over user-restricted local IPC with authenticated sessions, deadlines, cancellation and one-use request IDs. Example proposal params are `{"action":"review.list","repoId":42}`. Validate repository membership, field types, bounds and unknown fields. Bind approval to the user, grant version, normalized arguments and expiry. Return typed status and redacted display data. No recursive dispatch from results.

Prefer declarative routines over executable packages. Verify publisher signature, package hash, license, source and dependency review before staging disabled. Show permission and data flow differences on enable and update. Pin versions, require approval for expansion, and retain a rollback version. Disable kills workers and revokes grants. Removal clears package, tokens and associated data.

Executable plugins require an OS sandbox such as a tested AppContainer with no ambient file, network or desktop access. A separate process alone is insufficient. Deny loading if isolation fails. Broker allowlisted requests, block redirects to unapproved hosts, limit output and resource use. Keep OAuth tokens in the OS credential vault, broker requests without handing tokens to plugins and support remote revocation. Require independent review and negative tests for writes or new data exports. Test malicious repository text, replayed IDs, timeouts, revoked consent and permission escalation before enabling any connector.
