**English** · [فارسی](guide-fa.md) · [README](../README.md)

# FO-PID User Guide

FO-PID helps you find out **why a port is blocked or in use** on Windows. This guide walks through every screen, explains what each control does, and covers common scenarios, safety notes and the command-line tool.

---

## Contents

1. [What is FO-PID?](#1-what-is-fo-pid)
2. [Requirements and installation](#2-requirements-and-installation)
3. [The shell: navigation, elevation, tray](#3-the-shell-navigation-elevation-tray)
   - [Compact Mode](#compact-mode) · [Smart Search](#smart-search)
4. [Port Check](#4-port-check)
   - [Watch and Timeline](#watch-and-timeline) · [Profiles and project health](#profiles-and-project-health)
   - [HTTP health check](#http-health-check) · [Watch a project](#watch-a-project) · [Import a project](#import-a-project)
5. [All Ports](#5-all-ports)
   - [PID Lookup and dotnet processes](#identifying-dotnet-processes) · [Docker & WSL](#docker--wsl)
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

![Port Check](screenshots/port-check.jpg)

---

## 2. Requirements and installation

| Requirement | Details |
|-------------|---------|
| Operating system | Windows 10 version 1809 or later, or Windows 11 (x64 releases) |
| To build from source | .NET 10 SDK. NuGet restores Windows App SDK 2.7. |
| To run a release | Nothing extra: releases are self-contained (runtime included) |

**Install:** download from the GitHub Releases page of `AliHaydari/FO-PID`:

- `FO-PID-Setup-<version>.exe`: per-user installer (no admin rights needed). It has optional tasks for a desktop icon and **Add fopid-cli to PATH**.
- `FO-PID-<version>-win-x64.zip`: portable; extract anywhere and run `FoPid.exe`.

Both downloads include Vazirmatn for Persian text. When using the portable version, keep the `Assets` folder next to `FoPid.exe`.

Building from source, tests and releasing are described in [`README.md`](../README.md).

FO-PID stores its data under `%LocalAppData%\FO-PID`: `settings.json`, `favorites.json`, `profiles.json` and a `logs` folder (one `fopid-yyyyMMdd.log` file per day; old ones are pruned).

---

## 3. The shell: navigation, elevation, tray

On launch you land on **Port Check**. The left navigation pane switches pages:

| Item | Purpose | Shortcut |
|------|---------|----------|
| **Port Check** | Diagnose a single port (default) | `Ctrl+1` |
| **All Ports** | Browse all live TCP/UDP sockets | `Ctrl+2` |
| **Range Scan** | Scan a range of ports | `Ctrl+3` |
| **PID Lookup** | Inspect a process and its relatives | `Ctrl+4` |
| **Docker & WSL** | Find published ports and Linux listeners | `Ctrl+5` |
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
- A **tray icon** is always present. A single click, a double-click or **Open** shows the window. Its menu also jumps straight to **Port Check**, **All Ports** or **Range Scan**, and has **Exit**.
- With **Close to tray** on (see Settings), closing the window hides it instead of quitting; use the tray menu **Exit** to quit.
- The global hotkey **Ctrl+Alt+P** (on by default) shows the app and opens Port Check from anywhere.

### Compact mode

![Port Check in compact mode](screenshots/compact.jpg)

Choose **Compact mode** beside Smart Search or press `Ctrl+M`. Enter a port, select TCP or UDP and press `Enter` or **Check**. Enable **Watch** to keep the result current. **Always on top** pins the compact window until you unpin it or return to full mode.

**View details** opens the current result in Port Check. **Full mode** or `Ctrl+M` restores the previous page and window bounds. The port, protocol and watch session are shared across modes. `Ctrl+K` returns to full mode and focuses Smart Search.

### Smart Search

Press `Ctrl+K` to select the search box on any page. Submit with `Enter` or the Smart Search button. Press `Esc` in the box to clear the query and temporary results.

- Use `8080`, `53/udp` or a list like `5432, 6379, 53/udp`. TCP is the default. Persian and Arabic digits work too. Select a result to open Port Check. Lists do not create or change profiles.
- Use `8000-8100` or `8000-8100/udp` for a quick scan, `pid:12452` for PID Lookup, or `dotnet.exe` for live sockets in All Ports. Process searches reset the protocol, listening and snapshot filters.
- Paste an HTTP or HTTPS URL or a binding error such as `listen tcp 0.0.0.0:8080: bind: address already in use`. The app checks the port locally. It never contacts the host in the query. When a binding error lists multiple endpoints, check that the first one is the port you intended.
- Paste a Docker binding such as `0.0.0.0:5353->53/udp` to check the published Windows port `5353/UDP`.

### Update notice

FO-PID checks GitHub for a new stable release on startup. A card appears at the bottom right in English or bottom left in Persian. Choose **View update** to open Settings or **Later** to dismiss the card. The badge on Settings stays visible while an update is available. Open **What’s new** in Settings to read the latest release notes or follow **View on GitHub**. If startup checks are off, choose **Check now** to fetch the notes. When a translation is available, changing the display language switches the text immediately.

![Update notification and Settings badge](screenshots/update-notice-en.jpg)

For an installed copy running as a standard user, choose **Update and restart FO-PID** to download, verify and install the new version. To update in the background, enable **Download updates automatically and install on exit**. Portable and administrator sessions use the GitHub download link.

Automatic installation is off by default and requires startup checks. When enabled, FO-PID downloads the installer in the background. It checks the size and SHA-256 against the GitHub release before running Setup. You can cancel a download, retry a failed one or turn the option off to discard a pending update.

After verification, choose **Install and restart FO-PID** or exit when convenient. Closing to the tray keeps FO-PID running. Choose **Exit** from the tray to install without reopening the app. If you quit before the download finishes, the next startup check can try again. Settings, favorites and profiles are preserved.

If you have 1.0.0 or 1.1.0, close FO-PID and run the [latest installer](https://github.com/AliHaydari/FO-PID/releases/latest) once to get the new updater.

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

After a check, changing the port or protocol hides the whole result (evidence, fixes, export) until the input matches the shown result again. **Export report** and `Ctrl+Shift+C` are disabled meanwhile. If a check finishes after you changed the input, its result is discarded.

### Favorites and Recent

- **Favorites** appear as chips under the input row. Click one to load that port and protocol and run a check. A fresh install starts with six: Cosmos DB Emulator (8081), PostgreSQL (5432), SQL Server (1433), Redis (6379), ASP.NET Core http (5000) and https (7001). Favorites are saved in `favorites.json`.
- **Recent** shows up to eight distinct `port/protocol` pairs. Select a chip to check it again and move it to the front. `53/TCP` and `53/UDP` count separately. The list resets when FO-PID exits.

If FO-PID cannot read `favorites.json` or `profiles.json`, it shows a warning and disables saving for the affected list. The original file stays untouched. Favorites may show temporary defaults. Check file access and JSON, then restart FO-PID to reload your lists.

### Watch and Timeline

Turn on **Watch** to check the selected port immediately and every 3 seconds. Changing the port or protocol stops Watch.

**Timeline** marks the first result of each watch. When the verdict or set of owners changes, FO-PID sends a Windows notification and adds a row showing the local time, port, protocol, status and identified owners with PIDs. Hover over the time for the date. Manual checks of the watched port also count.

The latest 100 events across watched ports stay in memory for this session, newest first. Stopping Watch keeps the list visible. **Clear timeline** removes the entries and leaves Watch running. A change that begins and ends between checks can go unnoticed.

### Profiles and project health

1. In **Port Check**, expand **Profiles & project health**. Select a saved profile or choose **New** and enter a name and a list like `5432, 6379, 5000, 53/udp`. TCP is the default. You can correct invalid entries before saving.
2. Choose **Set expectations**. Give each port an optional service label, choose its expected state and click **Save**.
3. Click **Check all** to diagnose up to four ports at a time. Select a result to run a detailed check on that port.

| Example | Expected state | What passes |
|---|---|---|
| PostgreSQL on `5432` | Must be listening | A TCP socket in the Listen state |
| DNS on `53/udp` | Must be listening | A UDP socket bound to that local port |
| API on `5000` | Must be free | Port Check confirms the port is free |
| Optional cache on `6379` | Report only | Shows the diagnosis without affecting readiness |

**Ready** means all configured expectations passed. A failed requirement takes priority over unknown results. If no requirement failed but some could not be verified, readiness is unknown. A profile containing only report-only ports has no readiness verdict. Service labels are for display only.

**Expected process** is optional for **Must be listening**. Enter a process name (`postgres` or `postgres.exe`) or the exact hosted file name (`Orders.Api.dll` or `server.js`). Matching ignores case. Use the DLL name to distinguish apps running under `dotnet`. Leave the field blank to accept any listener.

On a shared port, one matching owner is enough. **Wrong process** means all identified owners differ and none are unresolved. **Unknown** means no match could be confirmed with the available information. This checks ownership only. It does not send requests to the service.

Profiles are stored in `profiles.json`. New and legacy ports default to **Report only**. **Edit** preserves labels and expectations for unchanged port and protocol pairs.

#### HTTP Health Check

1. In **Set expectations**, choose **Must be listening** for a TCP port. Enter a read-only health path such as `/health` or `/health/ready`. Leave it blank to disable HTTP checks. Use only a path, without a host, query string or fragment.
2. Select **HTTPS** if the service uses TLS. The certificate must be trusted and valid for `localhost`. Save, then choose **Check all** or **Watch project**.
3. FO-PID first verifies the listener and any expected process. If both checks pass, it sends a GET to the local service on the profile port. For example, port `5000` and path `/health` use `http://localhost:5000/health`.

The result shows the status code and time to receive response headers in milliseconds. **Healthy** requires a 2xx response within three seconds. Redirects are not followed. Other codes, connection errors and timeouts make the project **Not ready**. The response body is ignored. Watch reports changes to the status code or error and ignores timing fluctuations.

#### Watch a project

Select a profile and choose **Watch project**. FO-PID checks up to four ports at a time. The first round sets a baseline without a notification. Each new round starts five seconds after the previous one finishes.

If a port's verdict, health or owner changes, one Windows notification lists up to three changed ports and counts any others. **Report only** ports can trigger notifications but do not count toward readiness. Single-port Watch runs independently and keeps its own Timeline.

Press **Ctrl+M** to see the project's live summary, service results and last check time. Monitoring continues in the tray. **Stop watching** keeps the last results in the full window. Switching, editing or deleting the selected profile stops monitoring and clears its results.

#### Import a project

1. Choose **Import project** and select a solution or project folder. FO-PID reads configuration files in its subfolders without running any project code.
2. Review the suggested name and ports. Uncheck any entries you do not need, such as ports from another environment. Duplicate port and protocol pairs share one row with their service names.
3. Choose **Create profile** to save the selection. Existing profiles are preserved. **Cancel** discards the preview. Use **Set expectations** to configure checks for the new profile.

| File | Port sources |
|---|---|
| `launchSettings.json` | Application URLs, URL and HTTP/HTTPS port settings in launch environments, IIS Express and explicit container host ports |
| `appsettings.json` and `appsettings.*.json` | Server URLs, HTTP/HTTPS ports and Kestrel endpoint URLs |
| `compose.yml` or `docker-compose.yml`, including `.yaml` and variants such as `compose.override.yaml` or `docker-compose-dev.yml` | Published host ports in short or long syntax. For `5353:53/udp` the local result is `5353/UDP`. |

This is a one-time scan of explicit ports across configurations. It skips variable substitutions, port ranges, container-only ports, linked folders, common build folders and files larger than 1 MiB. Only the profile name, port settings and service labels are saved.

### Verdict card

After a check, a colored card shows a headline. FO-PID assigns one of eight verdicts:

| Verdict | What it means |
|---------|---------------|
| **Free** | A bind probe succeeded. Nothing blocks this port for the chosen protocol. If only TIME_WAIT sockets remain, a successful bind also shows a TIME_WAIT warning. |
| **Occupied by process** | A real socket is bound and the owning process (name and PID) was identified. The same verdict is used when the bind probe says *in use* (`10048`) but no socket is visible, usually because FO-PID is not elevated; the headline then says the owner could not be identified. |
| **Occupied by HTTP.SYS** | The port is held by HTTP.SYS (shown as PID 4 / System elsewhere). The real owner is in the HTTP.SYS evidence. |
| **Blocked by exclusion** | The bind was denied (`10013`) and the port is inside a Windows **excluded port range**. No process owns it, so nothing appears in Task Manager. Common with Hyper-V, WSL, Docker. |
| **Blocked by reservation** | The bind was denied (`10013`) and the port is permanently reserved in the registry (`ReservedPorts`). A reservation counts only when no exclusion matches. |
| **Occupied by portproxy** | A `netsh` portproxy rule uses this port (TCP only). |
| **Blocked by the system** | Access was denied (`10013`) without a clearer explanation. Often needs elevation or more investigation. |
| **Could not determine** | Not enough data for a confident verdict. Check the evidence and diagnostic details. |

The card may show **Before: … → After: …**. It appears after a fix, and also when you re-check the same port and protocol and the verdict changed.

### Owner hints

Under the verdict card, FO-PID may add a hint about who really owns the port:

- **Docker container**. FO-PID checks the active Docker context and runs `docker ps` only against a local Windows named pipe. It skips containers on remote hosts.
- **WSL: distro names**: when the owner is a WSL helper (`wslrelay`, `wslhost`, `vmmem`, `vmmemWSL`), the running distributions are listed.
- **IIS app pool: name (URLs)**: when the port is held by HTTP.SYS and the request queue has a name, that name (the IIS application pool) is shown with the matching URLs.

### Nearest free ports

When the port is not free, FO-PID lists up to five nearby free ports automatically; **Find free port** does the same on demand. Click a port to copy it. A candidate is skipped if it has an active socket, is in an exclusion range, a registry reservation, a portproxy listen port, or the TCP/UDP dynamic (ephemeral) range. Every remaining candidate is also bind-probed before it is suggested. If nothing is found you see *No free port found nearby*.

### Remediation cards

Below the verdict, each available fix is a card with a description, badges and an **Apply** button. Badges show the **risk** (Low / Medium / High risk), **Requires admin** and **Requires reboot**. The **Recommended** badge goes to the lowest-risk Low or Medium card. There is no badge for *Free* or *Blocked by the system*, and **Delete URL ACL**, the firewall allow rule and **Copy commands** are never recommended. Ending a process is not a card but an action in the process row (see Evidence expanders). After a successful fix marked **Requires reboot**, FO-PID shows a dialog telling you to restart Windows. Which cards appear depends on what was found:

| Action | When it appears | Notes |
|--------|-----------------|-------|
| **Stop service** | A Windows service owns the port | One per stoppable service. |
| **Restart WinNAT** | An exclusion that is not administered (automatic) matches, or from the **Many Hyper-V exclusions** warning | Releases automatic exclusions. May briefly drop Docker/WSL connections. |
| **Delete exclusion range** | An **administered** exclusion matches | Not for automatic Hyper-V ranges. It can be applied only when every matching range is administered. |
| **Reserve port permanently** | An exclusion blocks a port you want, or from the **Port inside dynamic range** warning | Creates a persistent administered exclusion so Hyper-V cannot reclaim it. Also stops and restarts WinNAT, so Docker/WSL may drop briefly, as with Restart WinNAT. |
| **Remove port from reserved ranges** | *Blocked by reservation* | Reads the current `ReservedPorts` registry value and removes the selected port inside FO-PID. **Reboot required.** |
| **Restore default dynamic port range** | Abnormal TCP dynamic range | Resets to 49152–65535. **Reboot required.** |
| **Delete URL ACL** | A URL reservation matches (TCP only). Can appear with any verdict | Removes the reservation. |
| **Delete portproxy rule** | A portproxy rule matches (TCP only) | Removes the forwarding rule. |
| **Allow inbound connections in the firewall** | *Occupied by process* only: a non-loopback listener has one known executable path, the active network profiles are known, and Windows Firewall reports default blocking | Adds an inbound allow rule named `FO-PID TCP <port>` / `FO-PID UDP <port>` for that executable and port on the active profiles. Find or remove it in Windows Defender Firewall. |
| **Restart as Administrator** | *Blocked by the system* while not elevated | Relaunches FO-PID with administrator rights for further diagnosis. |
| **Copy commands** | A remediation provides a command | Copies the available `netsh` / `net` commands for manual execution. |

The **confirmation dialog** shows commands where available. Process termination and registry reservation removal verify the current state inside FO-PID. Several actions require **Administrator** rights; without them the action fails with a message asking you to relaunch as Administrator.

### Health warnings

Dismissible warning bars appear above the evidence:

| Warning | Meaning |
|---------|---------|
| **Port in TIME_WAIT** | Recently used; clears in about two minutes. No action needed. |
| **Abnormal TCP dynamic port range** | The ephemeral range starts unusually low. Restoring the default needs a reboot. |
| **Many Hyper-V exclusions** | Many automatic exclusions. Restarting WinNAT may help. |
| **Port inside dynamic range** | TCP only. The port is in the ephemeral range and may clash with outbound connections. Its fix button is **Reserve port permanently**. |
| **Not running as Administrator** | Shown only when FO-PID is not elevated and the port showed access-denied evidence. Some checks and fixes need elevation. |
| **Listening on localhost only** | Every listener uses a loopback address (`127.0.0.1` / `::1`), so only this computer can connect. Other devices, and containers or WSL2 in the default NAT networking mode, cannot; WSL2 mirrored networking can, through `127.0.0.1` only (not `::1`). The app must listen on `0.0.0.0` or a network address; the firewall is not the cause, so no firewall warning is shown. |
| **Firewall may block inbound connections** | Shown when the port is free or in use by a process but Windows Firewall has no allow rule (or a block rule) for it. |

Warnings with a fix include an action button (for example **Restart WinNAT**). **Abnormal TCP dynamic port range** and **Many Hyper-V exclusions** describe the whole computer, not the checked port, so they are grouped in a collapsed **System status** section above **Diagnostic details**.

![Port Check evidence](screenshots/port-check-evidence.jpg)

### Evidence expanders

Sections appear only when relevant data exists (except **Diagnostic details**, always shown after a check).

- **Processes holding the port**: display name, path, user, start time, services and command line. Per-process actions: **End task**, **End process tree**, and a **…** menu with **PID Lookup**, **Open file location**, **Copy PID** and **Copy command line**. **End task** and **End process tree** appear only for a process that really holds the port (a TCP listener, any UDP socket, or the http.sys URL registrant); protected processes show them disabled. For warned system processes (`svchost`, `explorer`, ...), they are in the **…** menu instead. **End task** first asks a windowed app to close, waits 3 seconds, and force-ends it only if it still holds the port. **End process tree** ends the process and its children immediately. Before ending, FO-PID re-verifies the process (start time) and that it still owns the socket or URL registration; otherwise it fails with *Check the port again*. It refuses to end itself, its parent, or an elevated process when FO-PID is not elevated. Missing details (typically when not elevated) are hidden.
- **Socket bindings**: protocol, local, remote, state and PID.
- **Bind probe results**: what happened when FO-PID tried to bind: endpoint, result, native error. `10048` = address in use, `10013` = access denied.
- **Port exclusion ranges matching this port**: range, protocol, IP version, and **Administered** (Yes = created by a user or policy and deletable; No = automatic, use Restart WinNAT or reserve the port instead).
- **HTTP.SYS registrations**: request queues for the port, with PID and image name of the real owner behind PID 4.
- **URL ACLs / portproxy / registry reservations**: matching `netsh http show urlacl` entries, portproxy rules and registry `ReservedPorts`. URL ACL and portproxy evidence applies to TCP only.
- **Firewall**: status (**Allowed**, **Blocked**, **No rule (inbound blocked by default)**, **Firewall off**, **Unknown**), the active profiles and the matching rules (allow/block, program path).
- **Diagnostic details**: duration (budget about 10 seconds), elevation, and any collection errors. One failing collector never aborts the diagnosis.

### Export report

The **Export report** drop-down (shown after a diagnosis) offers **Copy as text**, **Copy as Markdown**, **Copy as JSON** and **Save to file…** (`.md`, `.json` or `.txt`, chosen by the extension). `Ctrl+Shift+C` copies the Markdown report. Use it for tickets, chat, or scripts.

---

## 5. All Ports

**All Ports** is a live, virtualized table of TCP and UDP sockets, for a system-wide overview.

![All Ports](screenshots/all-ports.jpg)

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
| PID Lookup, End task, Copy PID, Open file location | Right-click a row, or use its **…** button |

Use **All Ports** for "what is listening right now?", then open the suspicious row in **Port Check** for the full diagnosis. Snapshots help catch what a program opens or leaves behind.

If Windows reuses a PID on the same socket, **Show changes** marks the earlier process **Gone** and the replacement **New** when both start times are available. **End task** is unavailable on historical rows.

---

### Identifying dotnet processes

In **PID Lookup** (`Ctrl+4`), choose **Show dotnet processes** to include background workers without ports. Groups with a TCP listener or a bound UDP port appear first. Choose **Show port owners** to check all apps with those ports, including Node.js and native apps. The list and uptime reflect the time of the scan. Choose the same button again to refresh.

Filter by project, path, parent, PID or port. The counters show how many processes in the snapshot match each filter. One process can appear in both filters.

- **Possible duplicates** groups independent launches by project, DLL, script or executable path. The newest instance appears first. Matching relative paths may refer to different folders. Check the parent and ports before deciding whether you need both instances.
  - For Python, the duplicate check compares script paths. It skips launches without an identifiable script, including `python -m` and `python -c`.
- **Possible leftovers** shows identifiable apps with a known start time whose original parent exited, even if Windows has since reused the parent PID. An older start time or unavailable parent details alone do not trigger this flag.

Both situations can be intentional. FO-PID never ends a process automatically.

FO-PID uses the launch command to recognize entries such as `Shop.Api.dll`, `dotnet run --project Shop.csproj`, and `dotnet dnx Example.Tool`. If Windows hides the command or the target is ambiguous, use the PID, start time, ports and parent to tell instances apart. **Smart Search** and **All Ports** also match recognized file names for processes with sockets.

Select a row to inspect the process. Choose a parent or direct child to follow the **Process tree**. **Port Check** beside a socket opens its local port and protocol.

### Docker & WSL

Open **Docker & WSL** (`Ctrl+5`). Each source has its own status. The dashboard reads both when you open it and when you press `F5`. Refreshing keeps your filters.

- **Docker** shows published TCP and UDP ports on the local Windows Docker endpoint. The running count includes containers without published ports. IPv4 and IPv6 bindings for the same mapping share a row. A published range is expanded so each host port points to its corresponding container port. Compose project and service names come from labels. If there is no service label, look for the image and container ID.
- **WSL** lists sockets reported by `ss -H -lntup` in running user distributions. Docker Desktop's internal distributions are skipped. The command runs without `sudo`, so Linux may hide process names and PIDs. A matching Windows listener owned by `wslrelay` or `wslhost` on the same port and protocol is a **possible relay**. A dash means the Windows mapping is unconfirmed. The displayed Linux PID belongs to the distribution.

Press `Ctrl+F` to search by container, service, image, distro, address, PID or port. Use `:6380` for exactly Windows port 6380. Combine search with the source and protocol filters. The copy button copies one row. Select a Windows port to run **Port Check** with its protocol. When a check finds a Docker or WSL hint, **Show this port in Docker & WSL** takes you back with the exact port and protocol selected.

If one source fails, the other remains available. Check that the Docker CLI is on PATH, the engine is running and the active context uses a local named pipe. Remote Docker hosts are skipped. For a failed WSL distribution, check that `ss` is available. The dashboard does not start containers or change forwarding rules.

---

## 6. Range Scan

**Range Scan** checks every port in a range and shows whether each is **In use** or **Excluded**. Quick mode reports every other port as **Not listed** (TIME_WAIT rows do not count as active sockets); **Deep probe (bind test)** confirms it as **Free**.

![Range Scan](screenshots/range-scan.jpg)

| Control | What it does |
|---------|--------------|
| **From** / **To** | Start and end port (1–65535). `From` must not exceed `To`. `Enter` starts the scan. |
| **Protocol** | TCP or UDP. |
| **Scan** / **Cancel** | Start / stop. `Esc` also cancels. |
| **Deep probe (bind test)** | Off by default. When enabled, the scan covers at most the first 2,000 ports. It attempts a temporary bind only for ports that appear neither in use nor excluded. |
| **Show only problems** | On by default: hides **Free** and **Not listed** tiles so only In use and Excluded ports remain. Turn it off to see every port. If nothing is left you see *No problems found in this range.* |

A progress bar shows the scan; the summary reads **N not listed · N in use · N excluded** (**N free** with Deep probe). Each port is a colored tile; **click a tile** to open Port Check for that port. A run of adjacent excluded ports is shown as one range tile (for example `50000–50059`, *Excluded · 60 ports*); the counts still count every port, and clicking it opens the first port of the range.

| Status | Meaning |
|--------|---------|
| **Not listed** | Quick mode: no active socket and not excluded. Not bind-tested, so not confirmed free |
| **Free** | Deep probe only: the bind probe succeeded |
| **In use** | A socket is bound or the probe returned in-use |
| **Excluded** | Inside an excluded range |

---

## 7. Settings

Open **Settings** from the gear at the bottom of the navigation pane (`Ctrl+,`).

![Settings](screenshots/settings.jpg)

**Appearance**

| Setting | Options |
|---------|---------|
| **Language** | English / فارسی. Persian switches the UI to right-to-left. |
| **Theme** | System / Light / Dark. |

**Behavior**

| Setting | Default | What it does |
|---------|---------|--------------|
| **Always run as Administrator** | Off | Relaunches elevated on startup. |
| **Confirm before killing processes** | On | Controls the confirmation for **End task** in **All Ports** and for low-risk actions. **Port Check** always asks before ending a process, because that is a High-risk action (Medium-risk actions always ask too). |
| **Close to tray** | Off | Closing the window hides it in the tray. |
| **Start minimized to tray** | Off | Launches hidden in the tray. |
| **Global hotkey (Ctrl+Alt+P)** | On | Shows the app and opens Port Check from anywhere. If another program owns the combination, registration fails silently (it is logged). |
| **Check for updates on startup** | On | Looks for a newer GitHub release at launch. |
| **Check now** | | Runs the update check immediately and reports *Up to date*, *Version X is available* or *Could not check for updates*. |

**Keyboard shortcuts** lists the shortcuts (see the next section). **About** shows the app version, Windows App SDK version, .NET version and elevation state.

The Persian UI uses the same layout, mirrored right-to-left:

![Range Scan in Persian, dark theme](screenshots/range-scan-fa-dark.jpg)

---

## 8. Keyboard shortcuts

| Keys | Action |
|------|--------|
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | Go to Port Check / All Ports / Range Scan |
| `Ctrl+4` / `Ctrl+5` | PID Lookup / Docker & WSL |
| `Ctrl+,` | Open Settings |
| `Ctrl+Alt+P` | Global: show FO-PID and open Port Check (can be turned off) |
| `Enter` | Port Check: run the check. Range Scan: start the scan (in From/To). All Ports: open the selected row. |
| `F5` | Re-check the port or refresh All Ports or Docker & WSL |
| `Ctrl+F` | Focus search in All Ports or Docker & WSL |
| `Ctrl+K` | Focus Smart Search on any page |
| `Ctrl+M` | Toggle compact mode |
| `Ctrl+Shift+C` | Port Check: copy the report as Markdown |
| `Esc` | Clear the focused Smart Search box and its temporary results, or cancel the current range scan |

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
2. Use **End task** on a URL registrant under **Processes holding the port**, or run `fopid-cli kill <port>`. The CLI asks about each eligible process. With `--yes` it attempts to end all eligible processes without prompting. If a Windows service owns the registration, you can stop that service.
3. Recheck the port to verify that it is free. A shared port stays occupied while another URL registration is active. If you need to remove a matching URL reservation, use **Delete URL ACL**.

### Wait for a port to become free

Open **Port Check**, enter the port, turn on **Watch**. A toast tells you when it is free (or who took it).

### Reachable locally but not from another machine

Check the **Firewall** evidence and the *Firewall may block inbound connections* warning. FO-PID reports the rule state. For a port held by a process it can add an allow rule (`FO-PID TCP <port>`); otherwise add one in Windows Defender Firewall.

### Check a project's ports in one click

[Import your project](#import-a-project) or create a profile manually. Under **Set expectations**, mark the database port as **Must be listening** and your API port as **Must be free** before starting the API. Save and click **Check all**. To monitor the running API, change its expectation to **Must be listening**, add an optional [HTTP health check](#http-health-check) and choose [Watch project](#watch-a-project).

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
| `docker context inspect`, `docker --host … ps`, `wsl.exe --list --quiet --running` | Docker/WSL owner hints | Depends on those tools |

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

- The confirmation provides the command where available. High-risk actions add a warning before confirmation.
- If you cancel UAC from the title-bar admin badge, FO-PID shows *"Elevation was cancelled."* If you decline the **Restart as Administrator** card, it shows *"Elevation was declined or could not be started."*

### Side effects

- **Restart WinNAT** can briefly disrupt Docker, WSL and other NAT-dependent connections. **Reserve port permanently** stops and restarts WinNAT too, with the same brief drop. If an action fails or is cancelled after stopping WinNAT, FO-PID tries to start it again.
- **Restore default dynamic port range** needs a **reboot**; plan it on production machines.
- **Copy commands** only copies text; review it before running in an elevated terminal.

---

## 12. Command line (fopid-cli)

`fopid-cli.exe` is installed next to `FoPid.exe` (ZIP and Setup). With the Setup task **Add fopid-cli to PATH** you can run it from any terminal. It never elevates itself; some details (owning process, services, http.sys, firewall) need an elevated prompt.

| Command | Purpose |
|---------|---------|
| `fopid-cli check <port> [--udp] [--json\|--md]` | Full diagnosis report (plain text by default) |
| `fopid-cli free [<near-port>] [--count N] [--udp] [--allow-dynamic] [--json]` | Nearest free ports (default near 8080, count 5; `--allow-dynamic` also allows ports in the dynamic range) |
| `fopid-cli scan <from>-<to> [--udp] [--all] [--json]` | Occupied and excluded ports in a range, one per line: `port status process/pid` (`--all` also lists `unlisted` ports, those without active sockets or exclusions) |
| `fopid-cli kill <port> [--udp] [--tree] [--yes]` | End the process holding the port (`--tree`: with its child processes): a process that owns a listener on it, or the URL registrant when http.sys owns the socket. Asks per process unless `--yes`; `--yes` is required when input is redirected. Protected system processes are refused |
| `fopid-cli wait <port> [--udp] [--until free\|listening] [--timeout <seconds>]` | Wait until the port is free (default) or listening; default timeout 60 s, `0` = no limit |
| `fopid-cli --help`, `--version` | Usage and version |

```powershell
fopid-cli check 8080 --md
fopid-cli free 8080 --count 3 --json
fopid-cli scan 8000-8100 --all
fopid-cli kill 3000 --tree
fopid-cli wait 3000 --until listening --timeout 30
```

Exit codes: `0` success/free, `1` port blocked or occupied (for `scan`: any occupied or excluded port listed; for `free`: no free port found; for `wait`: timed out; for `kill`: nothing killable, or confirmation declined), `2` usage error, `3` unexpected error, a failed `kill`, or Ctrl+C during `kill` / `wait`. This makes it easy to use in scripts: run the command, then test `$LASTEXITCODE`.

`kill` handles the same targets as Port Check: a process that owns a listener on the port, or the URL registrant when http.sys owns the socket (verdict *Occupied by HTTP.SYS*). On a free port it prints "Nothing holds …" and exits 0. For anything that cannot be killed (portproxy, reservation, exclusion, a system-owned port) it does nothing, suggests `fopid-cli check` and exits 1; declining the confirmation also exits 1, and a failed kill exits 3 (including when the re-check below no longer matches). Right before ending a process it re-verifies the process (start time) and its socket or URL registration. `wait` polls every 500 ms. Ctrl+C stops `kill` and `wait` cleanly with exit code 3; `check`, `free` and `scan` keep the default Ctrl+C behavior.
