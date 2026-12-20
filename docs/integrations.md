# AI proposals and future connectors

## Local AI

The desktop app uses the [Unsloth Q4_K_M conversion](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/blob/a06e946bb6b655725eafa393f4a9745d460374c9/Qwen3-4B-Instruct-2507-Q4_K_M.gguf) of [Qwen3 4B Instruct 2507](https://huggingface.co/Qwen/Qwen3-4B-Instruct-2507) with the [llama.cpp Windows x64 CPU release](https://github.com/ggml-org/llama.cpp/releases/tag/b13548). These are third-party dependencies with their respective licenses. They are separate downloads and are excluded from the source tree.

After confirmation, the installer stages the GGUF and ZIP beside the app. It checks sizes and SHA-256 hashes, extracts only the specified runtime files and publishes the verified directory as `local-ai`. It refuses to replace a pack. To remove or reinstall, close VoiceDesk and move the existing `local-ai` folder to a backup location. A forced shutdown during installation may leave a partial `local-ai-<id>` folder. Check the path and contents before removing any partial downloads.

A local request checks the files, holds read handles during inference and starts one offline completion process with a bounded context and token limit. The prompt travels through standard input. The app does not pass account credentials or cloud chat history as model input. Only a single response that passes the local command parser can populate the editable input. Regular approval rules still apply. A switch in Settings disables automatic planning for unrecognized foreground speech. Dictation and wake sessions always leave a draft for manual review.

Run `.\tools\LocalAI-Test.ps1` after setup for optional model tests that propose actions without dispatching them. CI uses synthetic parser and consent tests without downloading a model.

## Cloud providers

The optional planner uses the [OpenAI Responses API](https://developers.openai.com/api/docs/guides/text) with [GPT-4.1 mini](https://developers.openai.com/api/docs/models/gpt-4.1-mini) or [Google generateContent](https://ai.google.dev/api/generate-content) with [Gemini 3.6 Flash](https://ai.google.dev/gemini-api/docs/models/gemini-3.6-flash). Only synthetic responses have been tested. Accounts, model access and fees vary. This does not connect to a signed-in ChatGPT or Gemini desktop session.

One request sends the displayed instructions, random response ID and current command text to the chosen provider. An API key goes in the authorization header or Google API key header. OpenAI requests specify store=false. No cookies, redirects, attachments, background calls or automatic retries. Timeout is 30 seconds. The client rejects responses over 64 KiB. Any failure leaves local operation available.

Expect one completed text result matching a single-use request ID. Extra candidates, incomplete results, stale IDs and invalid commands fail closed. The ID correlates responses and grants no authority. The model receives no action tools. Accepted text goes back into the editable command field and follows the normal preview and approval path. A syntactically valid plan can still misunderstand the user.

## Future work

No executable plugin loader ships in this preview. The following describes a possible extension protocol.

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
