# Versioning Policy

## Source Of Truth
- Runtime/package version is tracked in `installer-config.json` under `Branding.Version`.
- Release notes belong in `CHANGELOG.md`.
- Historical setup notes belong in `AO Kurulum/AxionMUSetup_Version_History.txt`.

## Working Rules
- Any packaging or metadata change should update the version field and the changelog together.
- Generated artifacts such as `*.dll`, `*.exe`, `*.deps.json`, `*.runtimeconfig.json`, `bin/`, `obj/`, `.vs/`, `_debug_payload/`, and `İçerikler/` are ignored by git.
- The repository root is the git root for this workspace.

## Current Baseline
- Current tracked setup version: `1.0.0.0`
- Baseline date: `2026-07-08`