# Architecture

NeoIceChat uses inward-pointing dependencies:

```text
WinForms App ──> Core ──> IRC Protocol
     │             ▲
     ├──> Infrastructure
     └──> Plugin Host ──> Plugin Abstractions
                            ▲
                   Plugin WinForms (optional)
```

- `NeoIceChat.Protocol.Irc` owns wire parsing, serialization, IRC case mapping, formatting, CTCP/DCC offers, transport, TLS, CAP, SASL, and output pacing. It has no UI or persistence dependency.
- `NeoIceChat.Core` owns profiles, sessions, chat events, commands, reconnect policy, channel state, and host-facing persistence contracts.
- `NeoIceChat.Infrastructure` implements atomic JSON storage, DPAPI-protected credentials, logs, IceChat XML migration, DCC receiving, and update metadata.
- `NeoIceChat.App` composes services and renders the server tree, tabs, transcript, nick list, menus, tray, dialogs, and themes.
- `NeoIceChat.Plugin.Abstractions` is the stable API. `PluginHost` validates packages and creates one collectible `AssemblyLoadContext` per plugin. WinForms contributions are isolated in an optional Windows-specific contract.

## Data

Installed mode stores data at `%LocalAppData%\NeoIceChat`. Portable mode stores data under `Data` beside the executable. JSON documents carry schema versions; writes use a temporary file followed by atomic replacement and preserve a `.bak` file. Passwords are separately encrypted with Windows DPAPI for the current user.

## Threading

Network and disk operations are asynchronous and cancellable. IRC callbacks enter the application as immutable typed events. WinForms updates marshal through the UI synchronization context. Plugin callbacks are exception-contained; UI contributions must use the dispatcher exposed by the plugin context.

