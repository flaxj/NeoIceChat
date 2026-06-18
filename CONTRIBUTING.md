# Contributing to NeoIceChat

Contributions are welcome under GPL-2.0-or-later.

1. Use the SDK pinned in `global.json`.
2. Keep protocol and application logic independent from WinForms.
3. Keep nullable analysis and warnings-as-errors clean.
4. Add deterministic tests for protocol, migration, persistence, and plugin behavior.
5. Do not commit `.vs`, `bin`, `obj`, packages, publish output, user data, credentials, or generated installers.
6. Update `docs/icechat-parity.md` when adding or deliberately replacing an IceChat capability.

Before opening a pull request, run:

```powershell
dotnet build NeoIceChat.slnx --configuration Release
dotnet test NeoIceChat.slnx --configuration Release --no-build
```

Security-sensitive reports should follow `SECURITY.md` rather than being posted publicly.

