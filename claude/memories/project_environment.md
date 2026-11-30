---
name: Development environment and tooling
description: Installed tools, paths, and environment-specific facts relevant to continuing work
type: project
---

**As of 2026-11-30.**

## Machine
- OS: Windows 11 Pro 10.0.26220
- Working directory: `P:\slimstemenstimer` (`P:` maps to `D:\projects` — same files)
- Shell: PowerShell (use PowerShell syntax for commands)
- Recommended tool for command execution: **Claude Code** (Desktop Code tab or `claude` CLI) — the claude.ai chat only has file access via the Filesystem connector, no shell

## Languages / runtimes available
- Python 3.13.0 — `python` on PATH; `python-pptx 1.0.2` installed via pip
- Node.js — installed; `npm` available
- Delphi 13.1 — IDE only, not on PATH; build via IDE (F9 or Project > Build)
- .NET 8 — available; `dotnet run` works in server project directory

## Key file locations
- Android app sources: `archive/android-app/` (ABANDONED — reference only)
- Server solution: `SlimsteMensTimerServer/SlimsteMensTimerServer.sln`
- Unit test project: none yet for the server (Delphi DUnitX tests archived in `archive/android-app/tests/`)
- Postman collection: `postman/SlimsteMensTimerServer.postman_collection.json`
- Presentation (Marp): `claude/presentation.md`
- Presentation (PPTX): `claude/presentation.pptx`
- PPTX generator script: `claude/make_presentation.py`
- Claude project files: `claude/PLAN.md`, `claude/PROGRESS.md`, `claude/improvements.md`
- Claude memories (repo): `claude/memories/` (MEMORY.md index + individual memory files)

## Network
- Server listens on `http://0.0.0.0:5000`
- Browser clients and server must be on the same LAN (same Wi-Fi)
- Server machine may have an active VPN — see technical lessons memory for impact

## Google Play
- App internal test URL: `https://play.google.com/apps/internaltest/4701444685052336832` (DEPRECATED — Android app abandoned)
- `GET /api/appqr` and the lobby app-download block were **removed** on 2026-11-30

## Canva integration
- Canva MCP tools were listed as available-deferred-tools in prior session but were NOT available at runtime (tool schema fetch would fail). Do not assume Canva integration works. Use python-pptx for PowerPoint generation instead.
