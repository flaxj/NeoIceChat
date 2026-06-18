# Security policy

Report vulnerabilities privately through GitHub's security-advisory feature for `flaxj/NeoIceChat`.

NeoIceChat plugins and C# scripts are trusted code running with the user's permissions. Dependency isolation and plugin unload are reliability features, not a security boundary. Never install a `.neoplugin` package or run a `.csx` script from an untrusted source.

NeoIceChat validates TLS certificates, protects saved credentials for the current Windows user, validates plugin archive paths and hashes, and requires explicit consent for DCC file transfers. Please include reproduction steps and affected versions in reports.

