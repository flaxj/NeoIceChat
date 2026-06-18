# NeoIceChat

NeoIceChat is a modern, GPL-licensed IRC client for Windows. It is a ground-up C# and WinForms rewrite inspired by IceChat 9, with an asynchronous IRC engine, IRCv3 support, protected credentials, versioned settings, and a new collectible plugin system.

The current development version is **0.1.0** and targets **.NET 11 Preview**. The product version is independent from the .NET version; NeoIceChat 1.0 will require .NET 11 GA and completion of the [feature-parity ledger](docs/icechat-parity.md).

## Current capabilities

- Multiple IRC network profiles and concurrent sessions
- TLS, IPv4/IPv6, IRCv3 CAP, message tags, SASL PLAIN, and automatic reconnect
- Channels, queries, `/join`, `/part`, `/msg`, `/me`, `/nick`, `/whois`, `/away`, `/quit`, and raw commands
- IceChat-style server tree, chat tabs, channel nick list, tray behavior, DPI scaling, and light/dark/system themes
- Versioned JSON settings, atomic backups, per-target logs, and Windows-protected credentials
- Read-only IceChat 9 XML import with repeatable server and alias migration
- Versioned plugin API, collectible load contexts, `.neoplugin` validation, and plugin management UI
- Optional trusted C# scripting and a sample `/hello` plugin
- Consent-based DCC file receiving with limits, partial files, cancellation, progress, and acknowledgements
- Opt-in GitHub release notifications without automatic executable downloads

## Build and run

Requirements:

- Windows 10/11 x64
- .NET SDK `11.0.100-preview.5.26302.115` (pinned by `global.json`)

```powershell
dotnet restore NeoIceChat.slnx
dotnet build NeoIceChat.slnx --configuration Debug
dotnet test NeoIceChat.slnx --configuration Debug
dotnet run --project src/NeoIceChat.App/NeoIceChat.App.csproj
```

Pass `--portable`, or place `portable.flag` beside the executable, to store settings under `Data` beside NeoIceChat. Normal installations use `%LocalAppData%\NeoIceChat`.

Create release artifacts with:

```powershell
./scripts/Build-Release.ps1 -Version 0.1.0
```

## Plugins

Plugins are trusted in-process .NET code. NeoIceChat isolates dependency loading and supports collectible unload, but it does not claim to sandbox plugins. See [the plugin SDK guide](docs/plugins.md) and the projects under `plugins/`.

## Project status

The rewrite is delivered in independently usable milestones. Protocol, core UI, persistence/import, and the plugin platform are operational; remaining IceChat parity work is tracked openly in [docs/icechat-parity.md](docs/icechat-parity.md).

## License

NeoIceChat is licensed under the [GNU General Public License version 2 or later](LICENSE). See [NOTICE.md](NOTICE.md) for IceChat ancestry and attribution.
