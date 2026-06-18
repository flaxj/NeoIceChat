# IceChat parity ledger

This ledger is the release gate for NeoIceChat 1.0. “Replaced” means the user capability is preserved through a safer modern design rather than through binary or storage compatibility.

| Capability | Status | NeoIceChat disposition |
| --- | --- | --- |
| Multiple servers, channels, and queries | Implemented | Async independent sessions and tab targets |
| TLS and IPv4/IPv6 | Implemented | OS certificate validation; no unsafe global bypass |
| IRC CAP and SASL | Implemented | IRCv3 CAP 302 and SASL PLAIN |
| IRC messages, actions, notices, modes, topics, WHOIS | Implemented | Typed protocol and session events; remaining rich numeric presentation continues in 0.2 |
| Auto-join and auto-perform | Implemented | Per-network profile settings |
| Automatic reconnect | Implemented | Exponential capped backoff with cancellation |
| Nick/channel list | Implemented | NAMES plus join/part/quit/nick/kick tracking |
| Aliases and raw commands | Implemented | Versioned aliases and command parser |
| Per-target logging | Implemented | UTF-8 daily files under user data |
| Light/dark and custom colors | Partial | System/light/dark implemented; data theme editor remains |
| IceChat settings import | Partial | Servers, credentials, aliases, detection/reporting implemented; richer colors/messages/sounds mapping remains |
| Plugins | Replaced | New API, package validation, load contexts, settings, commands, events, middleware, and UI extension API |
| VBScript | Replaced | Optional trusted Roslyn C# scripting plugin |
| Plugin update service | Replaced | Local packages first; no public gallery before governance |
| DCC file receive | Implemented | Consent, safe filename, size limit, partial file, progress, cancellation, ACK |
| DCC file send/chat/resume negotiation | Planned 0.5 | Implement authenticated UI flows and reverse/passive DCC |
| Buddy monitoring | Planned 0.5 | Account/ISON/monitor-aware service |
| Ignore masks and highlights | Implemented | Configurable wildcard nick masks, terms, nickname detection, tab/tray alerts |
| Sounds and notifications | Partial | Tray infrastructure exists; event rules and sound packs remain |
| Emoticons | Planned 0.5 | Data-only packs, disabled by default |
| Configurable message formats/popups | Planned 0.5 | Data-only templates; no executable XML |
| Channel list and search | Planned 0.5 | Virtualized list and cancellable filtering |
| Log viewer/search | Planned 0.5 | Indexed local viewer; current logs remain readable text |
| Ident server | Implemented | Optional configurable listener; disabled by default |
| Floating chat windows | Planned 0.5 | Secondary host windows sharing view models |
| Standalone updater | Replaced | Opt-in GitHub notification; browser/installer completes updates |
| x64 portable package | Implemented in release script | Self-contained ZIP with `portable.flag`, checksums, and SBOM |
| x64 MSI | Implemented in packaging definition | WiX build from self-contained publish output |
