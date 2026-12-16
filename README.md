<div align="center">

# FO-PID

**Find out why that port is blocked.** A Windows port-diagnostics app and CLI that explains who, or what, is holding a port.

**English** · [فارسی](README.fa.md)

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![UI](https://img.shields.io/badge/UI-WinUI%203-0067C0)
[![Latest release](https://img.shields.io/github/v/release/AliHaydari/FO-PID?label=release)](https://github.com/AliHaydari/FO-PID/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

<img src="docs/screenshots/port-check.jpg" alt="FO-PID Port Check" width="860">

[Full user guide](docs/guide-en.md) · [Download](https://github.com/AliHaydari/FO-PID/releases/latest)

</div>

---

## Table of contents

- [What is FO-PID and why](#what-is-fo-pid-and-why)
- [Requirements](#requirements)
- [Install](#install)
- [Quick start](#quick-start)
- [Features in detail](#features-in-detail)
  - [Compact Mode](#compact-mode)
  - [Smart Search](#smart-search)
  - [Port Check](#port-check)
  - [Profiles, project health, Watch and import](docs/guide-en.md#profiles-and-project-health)
  - [All Ports](#all-ports)
  - [Range Scan](#range-scan)
  - [PID Lookup](#pid-lookup)
  - [Docker & WSL](#docker--wsl)
  - [Settings](#settings)
  - [Tray, hotkey, single instance, updates](#tray-hotkey-single-instance-updates)
  - [Command line (fopid-cli)](#command-line-fopid-cli)
- [Keyboard shortcuts](#keyboard-shortcuts)
- [Screenshot gallery](#screenshot-gallery)
- [FAQ and troubleshooting](#faq-and-troubleshooting)
- [netsh cheat-sheet](#netsh-cheat-sheet)
- [Build from source](#build-from-source)
- [Project structure](#project-structure)
- [Releasing](#releasing)
- [Contributing](#contributing)
- [Documentation](#documentation)
- [License](#license)

---

## What is FO-PID and why

On Windows you can get **"port already in use"** or **"access denied"** while `netstat` and Task Manager show nothing. Typical causes: Windows **excluded port ranges** reserved by Hyper-V, WSL, Docker or VPN clients (via the Windows NAT service, `winnat`), HTTP.SYS registrations (PID 4), URL ACLs, portproxy rules, registry-reserved ports, or a firewall that blocks inbound traffic.

- **Non-administered ranges** (no trailing `*` in `netsh`) are automatic and cannot be deleted directly; restarting winnat or reserving the port persistently is the usual fix.
- **Administered ranges** (trailing `*`) were created by a user or policy and can be removed with `netsh ... delete excludedportrange`.

FO-PID combines live sockets, all four exclusion tables (TCP/UDP x IPv4/IPv6), real bind probes, HTTP.SYS state, URL ACLs, portproxy, registry reservations, the dynamic port range and Windows Firewall into **one verdict**, with evidence, safe fixes, nearby free ports and an exportable report.

## Requirements

- Windows 10 version 1809 or later, or Windows 11 (x64)
- Running a release needs nothing else (self-contained, runtime included)
- The app bundles [Vazirmatn NL v33.003](https://github.com/rastikerdar/vazirmatn/releases/tag/v33.003) for Persian text under the [SIL Open Font License](src/FoPid.App/Assets/Fonts/OFL.txt). No font installation is required.
- To build from source, install the .NET 10 SDK. NuGet restores Windows App SDK 2.7. Only the installer requires Inno Setup 6.3 or later.
- Administrator rights are optional: diagnosis works without them, but some details (owning process, services, http.sys, firewall) and all fixes that change the system need elevation

## Install

This README and the guides describe the code on the selected branch or tag. For a [published version](https://github.com/AliHaydari/FO-PID/releases/latest), open its tag to read the matching documentation.

Download from the [Releases](https://github.com/AliHaydari/FO-PID/releases) page:

| File | Use |
|------|-----|
| `FO-PID-Setup-<version>.exe` | Per-user installer (no admin needed). Optional tasks: desktop icon and **Add fopid-cli to PATH**. |
| `FO-PID-<version>-win-x64.zip` | Portable: extract anywhere, run `FoPid.exe`. `fopid-cli.exe` is next to it. |

User data (`settings.json`, `favorites.json`, `profiles.json`, `logs`) lives in `%LocalAppData%\FO-PID`.

## Quick start

1. Start FO-PID. You land on **Port Check**.
2. Type a port (for example `8080`), pick **TCP** or **UDP**, press **Check** (or `Enter`).
3. Read the **verdict**, open the **evidence** sections, and use a remediation card if one fits.
4. Port not free? Click one of the **Nearest free ports** to copy it.
5. Use **Export report** to copy or save the result as text, Markdown or JSON.

Prefer a terminal? `fopid-cli check 8080`.

## Features in detail

### Compact mode

![Port Check in compact mode](docs/screenshots/compact.jpg)

Press `Ctrl+M` to check or watch a TCP or UDP port in a small window next to your editor. **Always on top** keeps the window visible while you work. Choose **View details** for the full diagnosis, or press `Ctrl+M` again to return to the previous page. Watch continues across mode changes.

### Smart Search

Press `Ctrl+K` from any page, type or paste a query, then press `Enter`. Use `Esc` in the search box to clear it.

| Input | Result |
|---|---|
| `8080`, `۸۰۸۰`, `53/udp` | Check a local port. TCP is the default. |
| `pid:12452` | Look up a process by ID. |
| `dotnet.exe` | Show matching sockets in All Ports, including non-listening connections. |
| `https://localhost:7001/swagger` | Check local TCP port 7001. No request goes to the URL. |
| `8000-8100` | Run a quick range scan. Add `/udp` for UDP. |
| `5432, 6379, 53/udp` | Check multiple ports without saving a profile. Select a row for details. |
| `Bind for 0.0.0.0:8080 failed` | Extract a local port from a binding error. |
| `0.0.0.0:5353->53/udp` | Check the published Windows port `5353/UDP` for this Docker mapping. |

### Port Check

![Port Check](docs/screenshots/port-check.jpg)

Enter a port and protocol and FO-PID runs a full diagnosis (budget about 10 seconds; one failing data source never aborts it).

**Verdicts.** One of eight:

| Verdict | Meaning |
|---------|---------|
| Free | A bind probe succeeded. If only TIME_WAIT sockets remain, a successful bind also shows a TIME_WAIT warning. |
| Occupied by process | A real socket is bound; owner name and PID shown. Also used when the bind probe says in use (`10048`) but no socket is visible, usually because FO-PID is not elevated; the owner is then reported as not identified. |
| Occupied by HTTP.SYS | Held by HTTP.SYS (PID 4); the real owner is in the evidence. |
| Blocked by exclusion | The bind was denied (`10013`) and the port is inside a Windows excluded port range; no process owns it. |
| Blocked by reservation | The bind was denied (`10013`) and the port is permanently reserved in the registry (`ReservedPorts`), with no matching exclusion; the fix removes only this port from the ranges. |
| Occupied by portproxy | A `netsh` portproxy rule uses it (TCP only). |
| Blocked by the system | Access denied (`10013`) without a clearer cause. Restart as Administrator is available for further diagnosis in a standard-user session. A matching URL ACL may also have its own removal card. |
| Could not determine | Not enough data; check the evidence. |

**Owner hints.** Under the verdict, FO-PID can show the **Docker container** (matched via `docker ps` on a local Windows named pipe), the **WSL** distributions (when the owner is a WSL helper such as `wslrelay` or `vmmem`), or the **IIS application pool** (when HTTP.SYS holds the port and the request queue is named).

**Nearest free ports.** When the port is not free, up to five nearby free ports appear (click to copy); **Find free port** does it on demand. Ports with an active socket, in an exclusion range, registry-reserved, a portproxy listen port, or in the dynamic range are skipped; the rest are bind-probed before they are suggested.

**Remediation cards.** Each fix shows a description, a risk badge (Low / Medium / High), and **Requires admin** / **Requires reboot** badges. **Apply** opens a confirmation dialog with the command where available. The lowest-risk Low or Medium card carries a **Recommended** badge; there is none for Free or Blocked by the system, and Delete URL ACL, the firewall allow rule and Copy commands are never recommended. After a successful fix marked as requiring a reboot, FO-PID shows a dialog telling you to restart Windows. You can end a process from its row in the evidence.

Stop service, Restart WinNAT, Delete exclusion range, Reserve port permanently, Remove port from reserved ranges (reboot), Restore default dynamic port range (reboot), Delete URL ACL, Delete portproxy rule, Allow inbound connections in the firewall, Restart as Administrator, Copy commands.

Restart WinNAT is offered for a non-administered exclusion. Reserve port permanently also stops and restarts WinNAT, which can briefly interrupt Docker and WSL connections. If an action fails or is cancelled after stopping WinNAT, FO-PID tries to start it again. The firewall action adds an inbound allow rule named `FO-PID TCP <port>` / `FO-PID UDP <port>` for the program on the active profiles (Occupied by process only). portproxy and URL ACL evidence, and their fixes, apply to TCP only.

Critical system processes (PID 0/4, `lsass`, `csrss`, ...) can never be ended; sensitive ones (`svchost`, `explorer`, ...) get an extra warning and their End task / End process tree sit behind the **…** menu. End task and End process tree appear only for a process that holds the port (TCP listener, any UDP socket, or the http.sys URL registrant). End task first asks a windowed app to close, waits 3 s and force-ends it only if it still holds the port; End process tree ends it and its children immediately. FO-PID re-verifies the process (start time) and its socket or URL registration first, and refuses to end itself, its parent, or an elevated process when it is not elevated. Port Check always asks before ending a process.

After a check, changing the port or protocol hides the whole result until the input matches it again (Copy/Save report and `Ctrl+Shift+C` are disabled meanwhile); a check that finishes after you changed the input is discarded.

**Health warnings.** TIME_WAIT, a TCP port inside the dynamic range, a standard-user session (only when the port showed access-denied evidence), a loopback-only listener (only this computer can connect; WSL2 mirrored networking can too, through `127.0.0.1` only, not `::1`) and possible inbound firewall blocks. Warnings about the whole computer, such as an abnormal TCP dynamic range or many Hyper-V exclusions, appear under **System status**.

**Evidence sections.** Processes holding the port (with End task, End process tree, Open file location, Copy PID, Copy command line), Socket bindings, Bind probe results (`10048` in use / `10013` denied), matching Exclusion ranges (Administered yes/no), HTTP.SYS registrations, URL ACLs / portproxy / registry reservations, **Firewall** (status, active profiles, matching rules) and Diagnostic details.

![Evidence](docs/screenshots/port-check-evidence.jpg)

**Favorites, Recent, Profiles.**

Use **Import project** under **Profiles & project health** to scan a solution folder for .NET launch settings, appsettings and Docker Compose port mappings. Review the services and choose which ports to save in a new profile. See the [import guide](docs/guide-en.md#import-a-project).
- **Favorite** toggle saves a port/protocol with a label; chips are shown under the input (six defaults: Cosmos DB Emulator 8081, PostgreSQL 5432, SQL Server 1433, Redis 6379, ASP.NET Core 5000/7001).
- **Recent** keeps up to eight distinct port and protocol pairs for this session, newest first.
- **Profiles & project health** lets you save a project's ports and check them together. Choose **Set expectations** to label each port and specify the state you need. For example, PostgreSQL on `5432` must be listening and your API port `5000` must be free. **Check all** shows readiness, actual states and owners. Existing ports default to **Report only** and do not affect readiness. For **Must be listening**, set **Expected process** to a name like `postgres.exe` or `Orders.Api.dll` to check the owner. Service labels are for display only.

**HTTP Health Check** lets you add a path like `/health` to a TCP service under **Set expectations → Must be listening**. **Check all** and **Watch project** show the HTTP status and response time. Only a 2xx response from the local service within three seconds passes.

**Watch project** checks every port in the selected profile, then waits 5 seconds between rounds. One Windows notification groups changes to port status, health or owners. Press **Ctrl+M** to see a live project summary in Compact Mode.

**Watch and Timeline.** Watch checks the port immediately and every 3 seconds. A Windows notification announces changes to the verdict or owners. Timeline shows the initial reading and subsequent changes, with local time, port, protocol and any identified owners. Changing the port or protocol stops Watch. The last 100 events stay in memory until you clear them or exit FO-PID.

**Export report.** Copy as text, Markdown or JSON, or save to `.md` / `.json` / `.txt`.

### All Ports

![All Ports](docs/screenshots/all-ports.jpg)

A live, virtualized table of every TCP/UDP socket: search by port, process or PID, filter by protocol, **Listening only**, **Auto-refresh (5 s)**, sort by any column (Port, Protocol, Address, State, Process, PID, Services). **Take snapshot** then **Show changes** marks sockets that are **New** or **Gone** since the snapshot. Double-click (or `Enter`) opens the row in Port Check; right-click or **…** offers PID Lookup, End task, Copy PID and Open file location. Use it to see what is listening right now.

### Range Scan

![Range Scan](docs/screenshots/range-scan.jpg)

A quick scan checks the socket table and exclusion ranges. It ignores TIME_WAIT and labels the remaining ports **Not listed**. **Deep probe (bind test)** scans at most the first 2,000 ports in the range. It briefly tries to bind each unlisted port and marks it **Free** only if all bind attempts succeed.

Turn off **Show only problems** to see free and unlisted ports. Select a tile to open Port Check. Adjacent excluded ports share a tile that opens the first port in the block. Press `Esc` to cancel a scan.

### PID Lookup

Press `Ctrl+4` and choose **Show dotnet processes** to see running `dotnet.exe` hosts, including background workers without ports. Filter by project, path, PID or port. Select one to inspect its parent and direct children. Select a related process to follow the tree, or choose **Port Check** next to a socket.

Use **Possible duplicates** to compare instances by launch path, uptime, parent and listening ports. **Possible leftovers** highlights identifiable apps whose original parent has exited. **Show port owners** applies the same checks to processes with TCP listeners or bound UDP ports, including Node.js and native apps. The flags are hints for review. FO-PID never closes a process automatically.

Choose **PID Lookup** from the **…** menu of a process in **Port Check** or **All Ports** to look it up immediately. You can also press `Ctrl+4` and enter a Windows process ID. See the process name, executable path, start time, user, associated Windows services, and the TCP and UDP sockets Windows reports for it. Process details are available even when it has no sockets.

**Request close** asks the app to close its main window. **Force end** terminates that process after confirmation. FO-PID rechecks the process start time before either action and blocks protected targets.

### Docker & WSL

Press `Ctrl+5` to see which container publishes a Windows port. For example, a mapping from `6380` to `6379/TCP` shows the container, image and Compose project and service when available. Choose **6380** to check the Windows port, or use the copy button to capture the whole mapping.

The dashboard also shows Linux listeners in running WSL distributions. A matching Windows relay is marked as a possible match. Search for a service, image, port or distro, or type `:6380` for that exact Windows port. See the [dashboard guide](docs/guide-en.md#docker--wsl).

### Settings

![Settings](docs/screenshots/settings.jpg)

- **Appearance:** language (English / فارسی, with right-to-left layout) and theme (System / Light / Dark).
- **Behavior:** Always run as Administrator, Confirm before killing processes (default on; it governs All Ports' End task and low-risk actions, while Port Check always asks before ending a process), Close to tray, Start minimized to tray, Global hotkey Ctrl+Alt+P (default on), Check for updates on startup (default on) with a **Check now** button.
- **Keyboard shortcuts** reference and **About** (app, Windows App SDK and .NET versions, elevation state).

### Tray, hotkey, single instance, updates

- A tray icon (single click, double-click or **Open**) shows the window and jumps straight to Port Check, All Ports or Range Scan; **Exit** quits. With **Close to tray**, closing the window hides it.
- **Ctrl+Alt+P** shows FO-PID and opens Port Check from anywhere.
- Only one instance runs; launching again focuses the existing window.
- FO-PID checks GitHub for a new stable release on startup. A card appears at the bottom right in English or bottom left in Persian. Choose **View update** to open Settings or **Later** to dismiss the card. The badge on Settings stays visible while an update is available. Open **What’s new** in Settings to read the latest release notes or follow **View on GitHub**.
- For an installed copy running as a standard user, choose **Update and restart FO-PID** to download, verify and install the new version. To update in the background, enable **Download updates automatically and install on exit**. Portable and administrator sessions use the GitHub download link.

### Command line (fopid-cli)

`fopid-cli.exe` ships next to `FoPid.exe` (ZIP and Setup; the installer has the optional **Add fopid-cli to PATH** task). It never elevates itself.

```powershell
fopid-cli check 8080 [--udp] [--json|--md]        # diagnosis report; exit 0 = free, 1 = blocked
fopid-cli free [<near-port>] [--count 5] [--udp] [--allow-dynamic] [--json]   # default near 8080
fopid-cli scan 8000-8100 [--udp] [--all] [--json]  # occupied/excluded ports only; --all adds "unlisted" ports
fopid-cli kill 8080 [--udp] [--tree] [--yes]       # end the process holding the port (--tree: with its children); asks first unless --yes
fopid-cli wait 8080 [--udp] [--until free|listening] [--timeout 60]   # block until the port is free (default) or listening; 0 = no limit
fopid-cli --help | --version
```

| Exit code | Meaning |
|-----------|---------|
| 0 | Success / port free |
| 1 | Port blocked or occupied (`scan`: an occupied or excluded port was listed; `free`: none found; `wait`: timed out; `kill`: nothing killable, or confirmation declined) |
| 2 | Usage error |
| 3 | Unexpected error, a failed `kill` (including a target that no longer verifies), or Ctrl+C during `kill` / `wait` |

`scan` prints one line per port: `port status process/pid`.

`kill` handles the same targets as Port Check: a process that owns a listener on the port, or the URL registrant when http.sys owns the socket (verdict Occupied by HTTP.SYS). Protected system processes are refused. A free port prints "Nothing holds …" and exits 0; anything not killable (portproxy, reservation, exclusion, system-owned) exits 1, as does declining the confirmation, and a failed kill exits 3 (including when the re-check no longer matches). It re-verifies the process (start time) and its socket or URL registration right before ending it. Without `--yes` it asks per process (and requires `--yes` when input is redirected). `wait` polls every 500 ms, exits 0 when the condition is met and 1 on timeout. Ctrl+C stops `kill` and `wait` cleanly with exit code 3; `check`, `free` and `scan` keep the default Ctrl+C behavior.

## Keyboard shortcuts

| Keys | Action |
|------|--------|
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` / `Ctrl+4` | Port Check / All Ports / Range Scan / PID Lookup |
| `Ctrl+5` | Docker & WSL |
| `Ctrl+,` | Settings |
| `Ctrl+Alt+P` | Global: show app and open Port Check |
| `Enter` | Run check / start scan / open selected row |
| `F5` | Re-check (Port Check) / refresh (All Ports or Docker & WSL) |
| `Ctrl+F` | Focus search (All Ports or Docker & WSL) |
| `Ctrl+K` | Focus Smart Search on any page |
| `Ctrl+M` | Toggle compact mode |
| `Ctrl+Shift+C` | Copy report as Markdown (Port Check) |
| `Esc` | Clear Smart Search when its box has focus, or cancel a running range scan |

## Screenshot gallery

| | | |
|---|---|---|
| <img src="docs/screenshots/port-check-evidence.jpg" alt="Evidence" width="280"> | <img src="docs/screenshots/all-ports.jpg" alt="All Ports" width="280"> | <img src="docs/screenshots/range-scan.jpg" alt="Range Scan" width="280"> |
| Evidence and warnings | All Ports | Range Scan |
| <img src="docs/screenshots/settings.jpg" alt="Settings" width="280"> | <img src="docs/screenshots/port-check-fa-dark.jpg" alt="Persian dark Port Check" width="280"> | <img src="docs/screenshots/range-scan-fa-dark.jpg" alt="Persian dark Range Scan" width="280"> |
| Settings | Persian UI, dark theme | Persian UI, dark theme |

## FAQ and troubleshooting

**Port is "in use" but Task Manager shows nothing.** Probably *Blocked by exclusion*. Open the exclusion evidence: if the range is not administered, use **Restart WinNAT** or **Reserve port permanently**; if administered, **Delete exclusion range**; or pick a nearby free port.

**PID 4 / System owns the port.** If the verdict is **Occupied by HTTP.SYS**, check the HTTP.SYS evidence and IIS app pool hint for the URL registrants. Use **End task** on a registrant or run `fopid-cli kill <port>`. A shared port stays occupied while another URL registration is active. A matching URL ACL can be removed separately.

**Some details are missing or an action fails.** You are probably not elevated. An admin-only action then fails with a message asking you to relaunch as Administrator (only End task on protected processes is disabled). Click the badge in the title bar (or use **Restart as Administrator**).

**Works locally, not from another machine.** Check the **Firewall** evidence and the firewall warning.

**The hotkey does nothing.** Another program may already own Ctrl+Alt+P; turn the hotkey off in Settings or free the combination.

**The window disappeared after closing.** **Close to tray** is on; use the tray icon (Open / Exit).

**Where are logs and settings?** `%LocalAppData%\FO-PID` (`logs` folder with one `fopid-yyyyMMdd.log` per day, old ones pruned; `settings.json`, `favorites.json`, `profiles.json`).

**How do I review a fix?** The confirmation describes the action and shows commands where available. Process termination and removal from reserved ranges use live checks inside FO-PID.

More scenarios: [docs/guide-en.md](docs/guide-en.md).

## netsh cheat-sheet

Inspect the same data FO-PID collects, or work without the app.

| What | Command |
|------|---------|
| TCP excluded ranges (IPv4) | `netsh interface ipv4 show excludedportrange protocol=tcp` |
| UDP excluded ranges (IPv4) | `netsh interface ipv4 show excludedportrange protocol=udp` |
| TCP excluded ranges (IPv6) | `netsh interface ipv6 show excludedportrange protocol=tcp` |
| UDP excluded ranges (IPv6) | `netsh interface ipv6 show excludedportrange protocol=udp` |
| TCP dynamic port range | `netsh int ipv4 show dynamicport tcp` |
| UDP dynamic port range | `netsh int ipv4 show dynamicport udp` |
| HTTP.SYS request queues | `netsh http show servicestate view=requestq` |
| URL ACL reservations | `netsh http show urlacl` |
| Port forwarding rules | `netsh interface portproxy show all` |
| Listening sockets + PIDs | `netstat -ano -p tcp` |

**Common remediations** (require elevation):

```powershell
# Restart Windows NAT (may clear automatic exclusions)
net stop winnat
net start winnat

# Reserve a port persistently (administered exclusion)
netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent

# Delete an administered exclusion range
netsh int ipv4 delete excludedportrange protocol=tcp startport=8080 numberofports=1

# Restore default TCP dynamic range, IPv4 and IPv6 (reboot required)
netsh int ipv4 set dynamicport tcp start=49152 num=16384
netsh int ipv6 set dynamicport tcp start=49152 num=16384
```

## Build from source

From the repository root:

```powershell
dotnet restore FO-PID.sln -p:Platform=x64
dotnet build FO-PID.sln -c Debug -p:Platform=x64

# Unit tests (exclude live integration tests)
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj -p:Platform=x64 --filter "Category!=Integration"

# Integration tests against the live machine
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj -p:Platform=x64 --filter "Category=Integration"

# Run the app
dotnet run --project src\FoPid.App\FoPid.App.csproj -c Debug -p:Platform=x64

# Release build
dotnet build FO-PID.sln -c Release -p:Platform=x64
# Run the full suite with the same settings as CI
dotnet test FO-PID.sln -c Release -p:Platform=x64 --no-build -- RunConfiguration.TreatNoTestsAsError=true

# Portable + installer (self-contained win-x64)
# Requires Inno Setup 6.3 or newer (ISCC on PATH) for Setup.exe, or pass -SkipInstaller
powershell -File scripts\build-release.ps1
# Optional: powershell -File scripts\build-release.ps1 -Version 1.2.3 -SkipInstaller
# PowerShell 7+: pwsh -File scripts\build-release.ps1
```

## Project structure

| Path | Contents |
|------|----------|
| `src/FoPid.App` | WinUI 3 desktop app (views, view models, localization EN/FA, tray, settings, update check) |
| `src/FoPid.Core` | Diagnostics engine: socket/exclusion/HTTP.SYS/firewall providers, remediation, report writers |
| `src/FoPid.Cli` | `fopid-cli` command-line tool built on `FoPid.Core` |
| `tests/FoPid.Core.Tests` | Unit and integration tests for the core |
| `installer` | Inno Setup script (`FoPid.iss`) |
| `scripts` | `build-release.ps1` |
| `tools/icons` | Icon assets and tooling |
| `.github/workflows` | Pull request checks and release builds |
| `docs` | User guides and screenshots |

## Releasing

Artifacts: `FO-PID-<version>-win-x64.zip` (portable, includes `fopid-cli.exe`) and `FO-PID-Setup-<version>.exe` (Inno Setup). The default version lives in `Directory.Build.props`.

**Local:** install [Inno Setup 6.3 or newer](https://jrsoftware.org/isinfo.php) (ISCC on PATH or in the default Program Files location), run `powershell -File scripts\build-release.ps1` (add `-SkipInstaller` for the ZIP only), and find the outputs under `artifacts\`.

**GitHub Releases**

1. Set the next `<Version>` in [Directory.Build.props](Directory.Build.props). Update both READMEs and both guides in the same PR as the changes they describe, or include any remaining updates in the release PR.
2. Wait for **Windows x64 tests** to pass and merge into `main`. To test the ZIP and installer before publishing, run **Actions → Release → Run workflow** with the planned version. This uploads test artifacts only.
3. From a clean, up-to-date `main`, check the version against existing tags. Create a new tag for the tested commit and push it.

   ```powershell
   $version = ([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.Version
   $tag = "v$version"
   git tag $tag
   if ($LASTEXITCODE -eq 0) { git push origin $tag }
   ```

4. The [Release workflow](.github/workflows/release.yml) runs the non-integration tests and publishes the ZIP and installer on a `v*` tag push. Check the download links and edit the generated notes for users in English and right-to-left Persian.

## Contributing

[CI](.github/workflows/ci.yml) builds the solution in Release mode on Windows x64 and runs the full unit and integration test suite whenever a pull request opens, reopens or receives new commits. See **Windows x64 tests** under **Checks** on the PR.

Issues and pull requests are welcome at [github.com/AliHaydari/FO-PID](https://github.com/AliHaydari/FO-PID). Please run the unit tests (`--filter "Category!=Integration"`) before opening a PR, keep UI strings in both languages (`src/FoPid.App/Localization/Strings.cs`), and describe the Windows version you tested on.

## Documentation

- **[User guide (English)](docs/guide-en.md)**: step-by-step manual, scenarios, safety notes, under the hood
- **[راهنمای کاربر (فارسی)](docs/guide-fa.md)**
- [README فارسی](README.fa.md)

## License

FO-PID is released under the [MIT License](LICENSE).
