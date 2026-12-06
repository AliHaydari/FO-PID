**English** · [فارسی](guide-fa.md) · [README](../README.md)

# FO-PID User Guide

FO-PID helps you find out **why a port is blocked or in use** on Windows. This guide walks through every screen, explains what each control does, and covers common scenarios, safety notes and the command-line tool.

---

## Contents

1. [What is FO-PID?](#1-what-is-fo-pid)
2. [Requirements and installation](#2-requirements-and-installation)
3. [The shell: navigation, elevation, tray](#3-the-shell-navigation-elevation-tray)
4. [Port Check](#4-port-check)
5. [All Ports](#5-all-ports)
6. [Range Scan](#6-range-scan)
7. [Settings](#7-settings)
8. [Keyboard shortcuts](#8-keyboard-shortcuts)
9. [Common scenarios](#9-common-scenarios)
10. [Under the hood](#10-under-the-hood)
11. [Safety notes](#11-safety-notes)
12. [Command line (fopid-cli)](#12-command-line-fopid-cli)

---

## 1. What is FO-PID?

On Windows, developers often see intermittent **"port already in use"** or **"access denied"** errors when starting a server, container, or local service. The usual tools (`netstat -ano`, Resource Monitor, Task Manager) only show **real sockets** with a process ID. They miss several other reasons a port cannot be bound:

- **Excluded port ranges** reserved by Hyper-V, WSL, Docker, or VPN clients (no process appears to own the port)
- **Bind failures** that only show up when you actually try to open the port (`WSAEADDRINUSE` / `10048`, or `WSAEACCES` / `10013`)
- **HTTP.SYS** registrations (often shown as PID 4 / System)
- **URL ACL** reservations
- **Portproxy** forwarding rules
- **Registry** `ReservedPorts` entries
- **Windows Firewall** rules that stop other machines from reaching your port

FO-PID combines all of these sources into one diagnosis. For any port and protocol it produces:

1. A **verdict**: a plain-language summary of what is blocking the port
2. **Evidence**: expandable sections with the raw data behind the verdict
3. **Remediation actions**: safe, confirmed fixes where possible
4. **Nearest free ports** when the port is not free
5. An **exportable report** (text, Markdown or JSON)

![Port Check](screenshots/port-check.png)

---

## 2. Requirements and installation

| Requirement | Details |
|-------------|---------|
| Operating system | Windows 10 version 1809 or later, or Windows 11 |
| To build from source | .NET 10 SDK; the project references Windows App SDK 1.8 |
| To run a release | Nothing extra: releases are self-contained (runtime included) |

**Install:** download from the GitHub Releases page of `AliHaydari/FO-PID`:

- `FO-PID-Setup-<version>.exe`: per-user installer (no admin rights needed). It has optional tasks for a desktop icon and **Add fopid-cli to PATH**.
- `FO-PID-<version>-win-x64.zip`: portable; extract anywhere and run `FoPid.exe`.

Building from source, tests and releasing are described in [`README.md`](../README.md).

FO-PID stores its data under `%LocalAppData%\FO-PID`: `settings.json`, `favorites.json`, `profiles.json` and a `logs` folder.

---

## 3. The shell: navigation, elevation, tray

On launch you land on **Port Check**. The left navigation pane switches pages:

| Item | Purpose | Shortcut |
|------|---------|----------|
| **Port Check** | Diagnose a single port (default) | `Ctrl+1` |
| **All Ports** | Browse all live TCP/UDP sockets | `Ctrl+2` |
| **Range Scan** | Scan a range of ports | `Ctrl+3` |
| **Settings** (bottom) | Language, theme, behavior, shortcuts, About | `Ctrl+,` |

### Elevation badge

The indicator in the title bar shows whether FO-PID can run privileged remediations:

| Badge text | Meaning |
|------------|---------|
| **Administrator** | Running elevated. Remediations that need admin rights are available. |
| **Standard user — click to elevate** | Not elevated. Click the badge to restart as Administrator (UAC prompt). Diagnosis still works; some details and fixes stay limited. |

You can also turn on **Always run as Administrator** in **Settings**.

### Single instance, tray and hotkey

- Only one FO-PID runs at a time. Launching it again just brings the existing window to the front.
- A **tray icon** is always present. Double-click it (or choose **Open**) to show the window. Its menu also jumps straight to **Port Check**, **All Ports** or **Range Scan**, and has **Exit**.
- With **Close to tray** on (see Settings), closing the window hides it instead of quitting; use the tray menu **Exit** to quit.
- The global hotkey **Ctrl+Alt+P** (on by default) shows the app and opens Port Check from anywhere.

### Update notice

On startup (unless disabled in Settings) FO-PID asks GitHub for the latest release of `AliHaydari/FO-PID`. If a newer version exists, a bar at the top shows **Version X is available** with a **Download** button that opens the release page. Nothing is downloaded or installed automatically.

---

## 4. Port Check

**Port Check** is the main workflow: enter a port and protocol, click **Check**, and FO-PID runs a full diagnosis.

### Input row

| Control | What it does |
|---------|--------------|
| **Port** | Port number, 1 to 65535. Press `Enter` in the box to run the check. |
| **Protocol** | TCP or UDP. The same number can have different owners per protocol. |
| **Check** | Runs the diagnosis (`F5` also triggers it). Disabled while a check is running. |
| **Favorite** | Toggle. Saves the current port/protocol under a label you type; toggling it again on a saved favorite removes it. |
| **Watch** | Re-checks the port every 3 seconds. See below. |
| **Find free port** | Shows the nearest free ports around the current number. |

### Favorites and Recent

- **Favorites** appear as chips under the input row. Click one to load that port and protocol and run a check. A fresh install starts with six: Cosmos DB Emulator (8081), PostgreSQL (5432), SQL Server (1433), Redis (6379), ASP.NET Core http (5000) and https (7001). Favorites are saved in `favorites.json`.
- **Recent** shows the last 8 checks of the current session as `port/protocol` chips. Click one to re-run it. This list is not saved between launches.

### Watch mode

Turn on **Watch** to monitor the port: FO-PID re-diagnoses it every 3 seconds, shows *Watching… last check HH:mm:ss*, and raises a Windows toast when the verdict or the owning process changes (for example "Port 8080 is now free" or "Port 8080 is now in use by node (PID 4242)"). Watch stops by itself when you change the port or protocol. Typical use: wait for a service to release a port, or catch what grabs it.

### Profiles

Expand **Profiles** to save a set of ports for a project (for example `5432, 6379/udp, 8080`; the `/tcp` or `/udp` suffix is optional and TCP is the default). Use **New**, **Edit**, **Delete**, then **Check all** to diagnose every port in the profile (up to four at a time). The results list shows a verdict glyph, short verdict and owner for each port; click a row to open the full diagnosis. Profiles are stored in `profiles.json`.

### Verdict card

After a check, a colored card shows a headline. FO-PID assigns one of eight verdicts:

| Verdict | What it means |
|---------|---------------|
| **Free** | A bind probe succeeded. Nothing blocks this port for the chosen protocol. |
| **Occupied by process** | A real socket is bound and the owning process (name and PID) was identified. |
| **Occupied by HTTP.SYS** | The port is held by HTTP.SYS (shown as PID 4 / System elsewhere). The real owner is in the HTTP.SYS evidence. |
| **Blocked by exclusion** | The port is inside a Windows **excluded port range**. No process owns it, so nothing appears in Task Manager. Common with Hyper-V, WSL, Docker. |
| **Blocked by reservation** | The port is permanently reserved in the registry (`ReservedPorts`). |
| **Occupied by portproxy** | A `netsh` portproxy rule uses this port. |
| **Blocked by the system** | Access was denied (`10013`) without a clearer explanation. Often needs elevation or more investigation. |
| **Could not determine** | Not enough data for a confident verdict. Check the evidence and diagnostic details. |

After you run a remediation, the card may show **Before: … → After: …**.

### Owner hints

Under the verdict card, FO-PID may add a hint about who really owns the port:

- **Docker container: name (image)**: when the port is held by a process and `docker` is on your PATH, FO-PID matches the port against `docker ps`.
- **WSL: distro names**: when the owner is a WSL helper (`wslrelay`, `wslhost`, `vmmem`, `vmmemWSL`), the running distributions are listed.
- **IIS app pool: name (URLs)**: when the port is held by HTTP.SYS and the request queue has a name, that name (the IIS application pool) is shown with the matching URLs.

### Nearest free ports

When the port is not free, FO-PID lists up to five nearby free ports automatically; **Find free port** does the same on demand. Click a port to copy it. A candidate is skipped if it has a socket, is in an exclusion range, a registry reservation, a portproxy listen port, or the TCP/UDP dynamic (ephemeral) range. If nothing is found you see *No free port found nearby*.

### Remediation cards

Below the verdict, each available fix is a card with a description, badges and an **Apply** button. Badges show the **risk** (Low / Medium / High risk), **Requires admin** and **Requires reboot**. The safest suggested fix carries a **Recommended** badge. Ending a process is not a card but an action in the process row (see Evidence expanders). Which cards appear depends on what was found:

| Action | When it appears | Notes |
|--------|-----------------|-------|
| **Stop service** | A Windows service owns the port | One per stoppable service. |
| **Restart WinNAT** | Exclusion-related blocks, or *Blocked by the system* | Releases automatic exclusions. May briefly drop Docker/WSL connections. |
| **Delete exclusion range** | An **administered** exclusion matches | Not for automatic Hyper-V ranges. |
| **Reserve port permanently** | An exclusion blocks a port you want | Creates a persistent administered exclusion so Hyper-V cannot reclaim it. |
| **Remove port from reserved ranges** | *Blocked by reservation* | Edits the registry `ReservedPorts` value so only this port is removed; other reserved ports are kept. **Reboot required.** |
| **Restore default dynamic port range** | Abnormal TCP dynamic range | Resets to 49152–65535. **Reboot required.** |
| **Delete URL ACL** | A URL reservation matches | Removes the reservation. |
| **Delete portproxy rule** | A portproxy rule matches | Removes the forwarding rule. |
| **Allow inbound connections in the firewall** | A process listens on the port and Windows Firewall has no allow rule (default block) | Adds an inbound allow rule (`netsh advfirewall firewall add rule ...`), limited to the listening program (when it is unambiguous) and the current network profile. Needs a non-loopback listener. Makes the port reachable; it does not free it, so it is never marked **Recommended**. Not offered for loopback-only listeners or when a block rule exists. |
| **Restart as Administrator** | Not elevated and admin is needed | Relaunches FO-PID elevated. |
| **Copy commands** | Any remediation | Copies the equivalent `netsh` / `net` commands for manual execution. |

Actions show a **confirmation dialog** (with the command that will run) and many need **Administrator** rights, triggering a UAC prompt.

### Health warnings

Dismissible warning bars appear above the evidence:

| Warning | Meaning |
|---------|---------|
| **Port in TIME_WAIT** | Recently used; clears in about two minutes. No action needed. |
| **Abnormal TCP dynamic port range** | The ephemeral range starts unusually low. Restoring the default needs a reboot. |
| **Many Hyper-V exclusions** | Many automatic exclusions. Restarting WinNAT may help. |
| **Port inside dynamic range** | The port is in the ephemeral range and may clash with outbound connections. |
| **Not running as Administrator** | Some checks and fixes need elevation. |
| **Listening on localhost only** | Every listener on the port is bound to a loopback address (`127.0.0.1` / `::1`), so only this computer can connect. Other devices, and containers or WSL2 in the default NAT networking mode, cannot (WSL2 mirrored networking can). The app must bind to `0.0.0.0` or a network address; the firewall is not the cause, so no firewall warning is shown. |
| **Firewall may block inbound connections** | Shown when the port is free or in use by a process but Windows Firewall has no allow rule (or a block rule) for it. |

Warnings with a fix include an action button (for example **Restart WinNAT**). **Abnormal TCP dynamic port range** and **Many Hyper-V exclusions** describe the whole computer, not the checked port, so they are grouped in a collapsed **System status** section above **Diagnostic details**.

![Port Check evidence](screenshots/port-check-evidence.png)

### Evidence expanders

Sections appear only when relevant data exists (except **Diagnostic details**, always shown after a check).

- **Processes holding the port**: display name, path, user, start time, services and command line. Per-process actions: **End task**, **End process tree**, and a **…** menu with **Open file location**, **Copy PID** and **Copy command line**. For sensitive system processes (`svchost`, `explorer`, ...), **End task** and **End process tree** are in the **…** menu instead. Missing details (typically when not elevated) are hidden.
- **Socket bindings**: protocol, local, remote, state and PID.
- **Bind probe results**: what happened when FO-PID tried to bind: endpoint, result, native error. `10048` = address in use, `10013` = access denied.
- **Port exclusion ranges matching this port**: range, protocol, IP version, and **Administered** (Yes = created by a user or policy and deletable; No = automatic, use Restart WinNAT or reserve the port instead).
- **HTTP.SYS registrations**: request queues for the port, with PID and image name of the real owner behind PID 4.
- **URL ACLs / portproxy / registry reservations**: matching `netsh http show urlacl` entries, portproxy rules and registry `ReservedPorts`.
- **Firewall**: status (**Allowed**, **Blocked**, **No rule (inbound blocked by default)**, **Firewall off**, **Unknown**), the active profiles and the matching rules (allow/block, program path).
- **Diagnostic details**: duration (budget about 10 seconds), elevation, and any collection errors. One failing collector never aborts the diagnosis.

### Export report

The **Export report** drop-down (shown after a diagnosis) offers **Copy as text**, **Copy as Markdown**, **Copy as JSON** and **Save to file…** (`.md`, `.json` or `.txt`, chosen by the extension). `Ctrl+Shift+C` copies the Markdown report. Use it for tickets, chat, or scripts.

---

## 5. All Ports

**All Ports** is a live, virtualized table of TCP and UDP sockets, for a system-wide overview.

![All Ports](screenshots/all-ports.png)

| Control | What it does |
|---------|--------------|
| **Search ports, processes, or PIDs** | Filters the table. `Ctrl+F` focuses it. |
| **Protocol** | All, TCP or UDP. |
| **Listening only** | Hides non-listening sockets. |
| **Auto-refresh (5 s)** | Reloads the table every 5 seconds. |
| **Refresh** (`F5`) | Reloads on demand. |
| **Take snapshot** | Remembers the current sockets. Then **Show changes** marks rows as **New** and lists ones that are **Gone** since the snapshot ("N new · M gone since HH:mm"); **Clear** discards it. The snapshot lives in memory only. |

Click a column header to sort: **Port**, **Protocol**, **Address**, **State**, **Process**, **PID**, **Services** (click again to reverse). A counter shows "N of M sockets".

| Action | How |
|--------|-----|
| Open in Port Check | Double-click a row, or select it and press `Enter` |
| End task, Copy PID, Open file location | Right-click a row, or use its **…** button |

Use **All Ports** for "what is listening right now?", then open the suspicious row in **Port Check** for the full diagnosis. Snapshots help catch what a program opens or leaves behind.

---

## 6. Range Scan

**Range Scan** checks every port in a range and shows whether each is **In use** or **Excluded**. Quick mode reports every other port as **Not listed** (it was only seen as absent from the socket table); **Deep probe (bind test)** confirms it as **Free**.

![Range Scan](screenshots/range-scan.png)

| Control | What it does |
|---------|--------------|
| **From** / **To** | Start and end port (1–65535). `From` must not exceed `To`. `Enter` starts the scan. |
| **Protocol** | TCP or UDP. |
| **Scan** / **Cancel** | Start / stop. `Esc` also cancels. |
| **Deep probe (bind test)** | Off (default): socket table plus exclusion ranges, fast. On: binds each port momentarily, slower but more accurate. The range is capped at 2000 ports while on, and a warning says so. |
| **Show only problems** | On by default: hides **Free** tiles so only In use and Excluded ports remain. Turn it off to see every port. If nothing is left you see *No problems found in this range.* |

A progress bar shows the scan; the summary reads **N not listed · N in use · N excluded** (**N free** with Deep probe). Each port is a colored tile; **click a tile** to open Port Check for that port. A run of adjacent excluded ports is shown as one range tile (for example `50000–50059`, *Excluded · 60 ports*); the counts still count every port, and clicking it opens the first port of the range.

| Status | Meaning |
|--------|---------|
| **Free** | No socket and not excluded (or the bind probe succeeded) |
| **In use** | A socket is bound or the probe returned in-use |
| **Excluded** | Inside an excluded range |

---

## 7. Settings

Open **Settings** from the gear at the bottom of the navigation pane (`Ctrl+,`).

![Settings](screenshots/settings.png)

**Appearance**

| Setting | Options |
|---------|---------|
| **Language** | English / فارسی. Persian switches the UI to right-to-left. |
| **Theme** | System / Light / Dark. |

**Behavior**

| Setting | Default | What it does |
|---------|---------|--------------|
| **Always run as Administrator** | Off | Relaunches elevated on startup. |
| **Confirm before killing processes** | On | Asks before **End task** / **End process tree**. |
| **Close to tray** | Off | Closing the window hides it in the tray. |
| **Start minimized to tray** | Off | Launches hidden in the tray. |
| **Global hotkey (Ctrl+Alt+P)** | On | Shows the app and opens Port Check from anywhere. If another program owns the combination, registration fails silently (it is logged). |
| **Check for updates on startup** | On | Looks for a newer GitHub release at launch. |
| **Check now** | | Runs the update check immediately and reports *Up to date*, *Version X is available* or *Could not check for updates*. |

**Keyboard shortcuts** lists the shortcuts (see the next section). **About** shows the app version, Windows App SDK version, .NET version and elevation state.

The Persian UI uses the same layout, mirrored right-to-left:

![Range Scan in Persian, dark theme](screenshots/range-scan-fa-dark.png)

---

## 8. Keyboard shortcuts

| Keys | Action |
|------|--------|
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Go to Port Check / All Ports / Range Scan |
| `Ctrl+,` | Open Settings |
| `Ctrl+Alt+P` | Global: show FO-PID and open Port Check (can be turned off) |
| `Enter` | Port Check: run the check. Range Scan: start the scan (in From/To). All Ports: open the selected row. |
| `F5` | Port Check: re-check. All Ports: refresh. |
| `Ctrl+F` | All Ports: focus search |
| `Ctrl+Shift+C` | Port Check: copy the report as Markdown |
| `Esc` | Range Scan: cancel the running scan |

---

## 9. Common scenarios

### "Port in use" but Task Manager is empty

**Likely verdict:** Blocked by exclusion. Windows reserved the port in an excluded range (often Hyper-V, WSL or Docker).

1. Run **Port Check** on the port.
2. Open **Port exclusion ranges matching this port** and check **Administered**.
3. Automatic range: try **Restart WinNAT** (brief Docker/WSL disruption), or **Reserve port permanently**.
4. Administered range: **Delete exclusion range**.
5. Or pick one of the **Nearest free ports** and move on.

### A known process holds the port

**Likely verdict:** Occupied by process.

1. Run **Port Check**; read the owner hint (Docker container, WSL distro) if present.
2. In **Processes holding the port**: **End task** / **End process tree** for your own app, or the **Stop service** card for a service.
3. Protected processes are refused or need an extra confirmation (see Safety notes).

### PID 4 / System owns the port

**Likely verdict:** Occupied by HTTP.SYS (IIS, Windows services, tools using `http.sys` URL prefixes).

1. Run **Port Check**; the **IIS app pool** hint and **HTTP.SYS registrations** show the real owner.
2. If a URL ACL matches, consider **Delete URL ACL** or stop the owning service.

### Wait for a port to become free

Open **Port Check**, enter the port, turn on **Watch**. A toast tells you when it is free (or who took it).

### Reachable locally but not from another machine

Check the **Firewall** evidence and the *Firewall may block inbound connections* warning. FO-PID reports the rule state; adding a rule is done in Windows Defender Firewall.

### Check a project's ports in one click

Create a **Profile** with the ports your project needs and use **Check all**.

---

## 10. Under the hood

| Source | Why it matters | Readable without Administrator? |
|--------|----------------|--------------------------------|
| Socket table (`IpHlpApi`) | Live TCP/UDP sockets with PIDs | Yes (process details may be limited) |
| Bind probe | Real bind success or failure (`10048` / `10013`) | Yes |
| Excluded port ranges (`netsh`) | Invisible Hyper-V / WSL / Docker reservations | Yes |
| Dynamic port range | Ephemeral-range health | Yes |
| HTTP.SYS service state | Real owner behind PID 4 | Often needs elevation |
| URL ACL | HTTP.SYS URL reservations | Yes |
| Portproxy | Port forwarding rules | Yes |
| Registry `ReservedPorts` | Persistent reservations | Yes |
| Windows Firewall | Inbound allow/block state | Best with elevation |
| `docker ps`, `wsl -l` | Docker/WSL owner hints | Depends on those tools |

- **Reading** generally works without elevation; some details (owning process, services, http.sys, firewall) are fuller when elevated.
- **Mutating** actions need **Administrator** rights and show confirmation dialogs.
- If a collector fails, FO-PID records the error in **Diagnostic details** and continues. The total budget is about **10 seconds**.

For manual inspection of the same data, see the `netsh` cheat-sheet in [`README.md`](../README.md#netsh-cheat-sheet).

---

## 11. Safety notes

### Protected processes

- **Hard-block**: critical system processes (PID 0 and 4, `system`, `idle`, `smss`, `csrss`, `wininit`, `winlogon`, `services`, `lsass`, `lsaiso`, `memory compression`, `registry`, `secure system`, `fontdrvhost`, `dwm`). Ending them is refused.
- **Soft-warn**: sensitive but terminable processes (`svchost`, `explorer`, `sihost`, `taskhostw`, `runtimebroker`, `ctfmon`, `msmpeng`, `searchindexer`, `wudfhost`, `spoolsv`). Allowed, but the dialog adds *"This is a protected system process. Proceed with extreme caution."*

### Confirmations and UAC

- Remediations show a confirmation dialog with the command that will run; high-risk ones add *"High risk — read carefully before confirming."*
- If you cancel UAC, FO-PID shows *"Elevation was cancelled."*

### Side effects

- **Restart WinNAT** can briefly disrupt Docker, WSL and other NAT-dependent connections.
- **Restore default dynamic port range** needs a **reboot**; plan it on production machines.
- **Copy commands** only copies text; review it before running in an elevated terminal.

---

## 12. Command line (fopid-cli)

`fopid-cli.exe` is installed next to `FoPid.exe` (ZIP and Setup). With the Setup task **Add fopid-cli to PATH** you can run it from any terminal. It never elevates itself; some details (owning process, services, http.sys, firewall) need an elevated prompt.

| Command | Purpose |
|---------|---------|
| `fopid-cli check <port> [--udp] [--json\|--md]` | Full diagnosis report (plain text by default) |
| `fopid-cli free [<near-port>] [--count N] [--udp] [--allow-dynamic] [--json]` | Nearest free ports (default near 8080, count 5; `--allow-dynamic` also allows ports in the dynamic range) |
| `fopid-cli scan <from>-<to> [--udp] [--all] [--json]` | Occupied and excluded ports in a range, one per line: `port status process/pid` (`--all` also lists `unlisted` ports, i.e. absent from the socket table) |
| `fopid-cli kill <port> [--udp] [--tree] [--yes]` | End the process holding the port (`--tree`: with its child processes). Asks per process unless `--yes`; `--yes` is required when input is redirected. Protected system processes are refused |
| `fopid-cli wait <port> [--udp] [--until free\|listening] [--timeout <seconds>]` | Wait until the port is free (default) or listening; default timeout 60 s, `0` = no limit |
| `fopid-cli --help`, `--version` | Usage and version |

```powershell
fopid-cli check 8080 --md
fopid-cli free 8080 --count 3 --json
fopid-cli scan 8000-8100 --all
fopid-cli kill 3000 --tree
fopid-cli wait 3000 --until listening --timeout 30
```

Exit codes: `0` success/free, `1` port blocked or occupied (for `scan`: any occupied or excluded port listed; for `free`: no free port found; for `wait`: timed out; for `kill`: nothing killable or not confirmed), `2` usage error, `3` unexpected error. This makes it easy to use in scripts: run the command, then test `$LASTEXITCODE`.

`kill` only ends a process that really owns the port (for http.sys, portproxy, reservations or exclusions it does nothing and suggests `fopid-cli check`). `wait` polls every 500 ms; Ctrl+C stops it with exit code 3.
