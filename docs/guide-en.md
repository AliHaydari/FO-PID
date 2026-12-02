# FO-PID User Guide (English)

FO-PID helps you find out **why a port is blocked or in use** on Windows. This guide walks through every major screen, explains what each control does, and covers common troubleshooting scenarios.

---

## 1. What is FO-PID?

On Windows, developers often see intermittent **"port already in use"** or **"access denied"** errors when starting a server, container, or local service. The usual tools — `netstat -ano`, Resource Monitor, or Task Manager — only show **real sockets** with a process ID attached. They miss several other reasons a port cannot be bound:

- **Excluded port ranges** reserved by Hyper-V, WSL, Docker, or VPN clients (no process appears to own the port)
- **Bind failures** that only show up when you actually try to open the port (`WSAEADDRINUSE` / error `10048`, or `WSAEACCES` / error `10013`)
- **HTTP.SYS** registrations (often shown as PID 4 / System)
- **URL ACL** reservations
- **Portproxy** forwarding rules
- **Registry** `ReservedPorts` entries

FO-PID combines all of these data sources into a single diagnosis. For any port and protocol you choose, it produces:

1. A **verdict** — a plain-language summary of what is blocking the port
2. **Evidence** — expandable sections showing the raw data behind the verdict
3. **Remediation actions** — safe, confirmed fixes where possible (end process, restart WinNAT, delete exclusion, and so on)
4. A **copyable report** — plain text you can paste into a ticket or chat

Use **Port Check** when you know the port number. Use **All Ports** for a live overview of sockets. Use **Range Scan** when you need to find a free port in a range or spot exclusion blocks across many ports at once.

---

## 2. Requirements and how to run

| Requirement | Details |
|-------------|---------|
| Operating system | Windows 10 version 1809 or later, or Windows 11 |
| .NET SDK | .NET 10 |
| Windows App SDK | 1.8 (referenced by the project) |

To build and run the app from the repository root, see the **Build and run** section in [`README.md`](../README.md). In short:

```powershell
dotnet restore FO-PID.sln
dotnet build FO-PID.sln -c Debug
dotnet run --project src\FoPid.App\FoPid.App.csproj -c Debug -p:Platform=x64
```

For Release builds, unit tests, integration tests, and portable publish output, follow the full commands in `README.md`.

---

## 3. First launch — the shell

On first launch you land on **Port Check**. The left navigation pane switches between pages:

| Item | Purpose |
|------|---------|
| **Port Check** | Diagnose a single port (default) |
| **All Ports** | Browse all live TCP/UDP sockets |
| **Range Scan** | Scan a range of ports for free, in-use, or excluded status |
| **Settings** (gear icon) | Language, theme, elevation preferences, About |

### Elevation badge

Look at the **elevation** indicator in the window chrome. It tells you whether FO-PID can run privileged remediations:

| Badge text | Meaning |
|------------|---------|
| **Administrator** | Running elevated. Remediation actions that need admin rights are available. |
| **Standard user — click to elevate** | Not elevated. Click the badge to restart as Administrator (UAC prompt). Diagnosis still works; some fixes stay limited until you elevate. |

You can also turn on **Always run as Administrator** later in **Settings**.

---

## 4. Port Check

**Port Check** is the primary workflow. Enter a port number and protocol, click **Check**, and FO-PID runs a full diagnosis.

### Input controls

| Control | What it does | Why / how to use it |
|---------|--------------|---------------------|
| **Port** (NumberBox) | Enter a port number from **1** to **65535**. | This is the port you want to diagnose — for example, the port your app failed to bind. |
| **Protocol** (TCP / UDP) | Choose whether to check TCP or UDP. | The same port number can have different owners for TCP and UDP. Match the protocol your application uses. |
| **Check** | Run the diagnosis. | Collects socket data, exclusion ranges, bind probes, HTTP.SYS state, URL ACLs, portproxy rules, and registry reservations. Disabled while a check is already running. |
| **Favorite** (toggle) | Mark the current port/protocol as a favorite. | Prompts for a label. Favorites appear as clickable chips below the input row so you can re-check common ports quickly. |
| **Favorite chips** | Buttons showing saved favorite labels. | Click a chip to load that port and protocol and run a new check. |

### Verdict card

After a check completes, a colored **verdict card** appears with a headline (and sometimes a subtitle). FO-PID assigns one of eight verdicts:

| Verdict | What it means |
|---------|---------------|
| **Free** | A bind probe succeeded. Nothing is blocking this port for the chosen protocol. |
| **Occupied by process** | A real socket is bound and FO-PID identified the owning process (name and PID). |
| **Occupied by HTTP.SYS** | The port is held by HTTP.SYS (often shown as PID 4 / System in other tools). The real application owner is listed in the HTTP.SYS evidence section. |
| **Blocked by exclusion** | The port falls inside a Windows **excluded port range**. No process owns it — nothing will appear in Task Manager because no application is listening. Common with Hyper-V, WSL, or Docker. |
| **Blocked by reservation** | The port is permanently reserved in the registry (`ReservedPorts`). |
| **Occupied by portproxy** | A `netsh` portproxy forwarding rule is using this port. |
| **Blocked by the system** | Access was denied (`10013`) without a clearer explanation from exclusions, reservations, or portproxy. Often needs elevation or further investigation. |
| **Could not determine** | Not enough data to reach a confident verdict. Check the evidence sections and diagnostic details. |

If you run a remediation action, the card may show a **Before → After** line comparing the verdict before and after the fix.

### Remediation buttons

Below the verdict card, FO-PID shows action buttons relevant to the current verdict. Available actions depend on what was found. Common actions include:

| Action | When it appears | Notes |
|--------|-----------------|-------|
| **End process** | A user process holds the port | Confirmation dialog. May be disabled for protected processes. |
| **End process tree** | Same as above, but kills child processes too | Confirmation dialog. |
| **Stop service** | A Windows service owns the port | Per-service buttons in the Processes evidence section; also available as a remediation action. |
| **Restart WinNAT** | Exclusion-related blocks | Restarts the Windows NAT driver. May briefly disrupt Docker/WSL connections. Requires elevation. |
| **Delete exclusion range** | An **administered** exclusion matches the port | Only for ranges you (or policy) created — not auto-generated Hyper-V ranges. |
| **Reserve port permanently** | Exclusion blocks you want to claim | Creates a persistent administered exclusion so Hyper-V cannot reclaim the port. |
| **Restore default dynamic port range** | Abnormal TCP dynamic range detected | Resets to 49152–65535. **A reboot is required.** |
| **Delete URL ACL** | An HTTP.SYS URL reservation matches | Removes the reservation. |
| **Delete portproxy rule** | A portproxy rule matches | Removes the forwarding rule. |
| **Restart as Administrator** | Running without elevation when admin access is needed | Relaunches FO-PID elevated. |
| **Copy commands** | Any remediation | Copies the equivalent `netsh` / `net` commands to the clipboard for manual execution. |

Most remediation actions show a **confirmation dialog** before running. Many require **Administrator** elevation and will prompt for UAC.

### Health warnings

FO-PID may show informational warning banners above the evidence sections. These highlight systemic issues that affect diagnosis or remediation:

| Warning | Meaning |
|---------|---------|
| **Port in TIME_WAIT** | The port was recently used and is in TCP TIME_WAIT. It should clear within about two minutes. No action needed. |
| **Abnormal TCP dynamic port range** | The ephemeral port range starts lower than usual. Restoring the default requires a reboot. |
| **Many Hyper-V exclusions** | A large number of auto-generated exclusions were found. Restarting WinNAT may help. |
| **Port inside dynamic range** | The checked port falls in the ephemeral range and may conflict with outbound connections. |
| **Not running as Administrator** | Some checks and fixes need elevation. Restart as Administrator for full access. |

Warnings that have a fix may include an action button (for example, **Restart WinNAT** or **Restore default dynamic port range**).

### Evidence expanders

Expand each section to see the raw data behind the verdict. Sections appear only when relevant data exists (except **Diagnostic details**, which always shows after a check).

#### Processes holding the port

Lists processes associated with the port. For each process you see the display name, executable path, user, start time, associated services, and command line.

Per-process actions:

| Action | What it does |
|--------|--------------|
| **End task** | Terminate the process |
| **End process tree** | Terminate the process and all children |
| **Stop service** | One button per stoppable service linked to the process |
| **Open file location** | Open the folder containing the executable |
| **Copy PID** | Copy the process ID to the clipboard |
| **Copy** (next to command line) | Copy the full command line |

#### Socket bindings

A table of matching sockets: **Protocol**, **Local** address, **Remote** address, **State**, and **PID**.

#### Bind probe results

Shows what happened when FO-PID actually tried to bind the port. Key columns: **Endpoint**, **Result** (socket error name), and **Native error** (Windows error code). Common codes:

- **10048** (`WSAEADDRINUSE`) — address already in use
- **10013** (`WSAEACCES`) — access denied

#### Port exclusion ranges matching this port

Lists excluded ranges that contain your port. Columns: **Range** (start port), **Protocol**, **IP version**, and **Administered** (Yes/No).

- **Administered = Yes** — created by a user or policy; can be deleted with remediation or `netsh delete excludedportrange`.
- **Administered = No** — auto-generated (for example by Hyper-V); cannot be deleted directly. Restart WinNAT or reserve the port persistently instead.

#### HTTP.SYS registrations

Shows HTTP.SYS request queue entries for the port: PID and image name of the real owner behind PID 4.

#### URL ACLs / portproxy / registry reservations

Combines three related sources:

- **Registry ReservedPorts** flag when a registry reservation matches
- **URL ACL** entries (`netsh http show urlacl`)
- **Portproxy** rules (`netsh interface portproxy show all`)

#### Diagnostic details

Always shown after a check. Includes:

- **Duration** — how long the diagnosis took (budget is about 10 seconds)
- **Elevation** — whether the check ran elevated
- **Collection errors** — any data source that failed (one collector failing does not abort the whole diagnosis)

### Copy full report

Click **Copy full report** to copy a plain-text summary of the verdict, evidence, and system state to the clipboard. Useful for support tickets or sharing with teammates.

---

## 5. All Ports

**All Ports** shows a live, virtualized table of TCP and UDP sockets on your machine. Use it for a system-wide overview. For deep "why can't I bind?" analysis, switch to **Port Check**.

### Controls

| Control | What it does |
|---------|--------------|
| **Search ports, processes, or PIDs** | Filter the table by port number, process name, or PID |
| **Protocol** filter | Show **All**, **TCP**, or **UDP** |
| **Listening only** | When on, hide non-listening sockets |
| **Refresh** | Reload the socket table |

### Table columns

Click any column header to sort: **Port**, **Protocol**, **Address**, **State**, **Process**, **PID**, **Services**.

### Navigation and actions

| Action | How |
|--------|-----|
| Open in Port Check | **Double-click** a row — FO-PID navigates to Port Check with that port and protocol pre-filled |
| End task | **Right-click** a row |
| Copy PID | **Right-click** a row |
| Open file location | **Right-click** a row |

### When to use All Ports vs Port Check

| Situation | Use |
|-----------|-----|
| "What is listening on my machine right now?" | **All Ports** |
| "Why can't I bind port 8080?" | **Port Check** |
| "I see a socket but don't know why bind fails" | **All Ports** to find it, then **double-click** for full diagnosis |

---

## 6. Range Scan

**Range Scan** checks every port in a range and shows whether each is **Free**, **In use**, or **Excluded**. Use it to find available ports for a new service or to spot exclusion blocks across a block of ports.

### Controls

| Control | What it does |
|---------|--------------|
| **From** / **To** | Start and end port (1–65535) |
| **Protocol** | TCP or UDP |
| **Scan** | Start the scan |
| **Cancel** | Stop an in-progress scan |
| **Deep probe (bind test)** | When off (default), uses the socket table plus exclusion ranges — fast. When on, performs a bind probe on each port — slower but more accurate. |

When **Deep probe** is enabled, a warning appears: *"Deep probing binds each port momentarily. Range is capped at 2000 ports."*

A progress bar shows scan status. When complete, a summary line appears:

> **{free} free · {in use} in use · {excluded} excluded**

### Result tiles

Each port in the range appears as a colored tile showing the port number and status:

| Status | Meaning |
|--------|---------|
| **Free** | No socket and not in an exclusion range (or bind probe succeeded) |
| **In use** | A socket is bound or bind probe returned in-use |
| **Excluded** | Port falls inside an excluded range |

**Click any tile** to open **Port Check** for that port and protocol with a full diagnosis.

---

## 7. Settings

Open **Settings** from the gear icon in the navigation pane.

| Setting | Options | What it does |
|---------|---------|--------------|
| **Language** | English / فارسی | Switches UI language. Persian uses right-to-left layout for page content. |
| **Theme** | System / Light / Dark | Controls app appearance. **System** follows Windows theme. |
| **Always run as Administrator** | On / Off | When on, FO-PID requests elevation on every launch. |
| **Confirm before killing processes** | On / Off | When on, shows a confirmation dialog before **End task** or **End process tree**. |

### About

The About section shows read-only version information:

- **Version** — FO-PID app version
- **Windows App SDK** — Windows App SDK version
- **.NET** — .NET runtime version
- **Elevation** — current elevation state (**Administrator** or **Standard user**)

---

## 8. Common scenarios

### Scenario 1: "Port in use" but Task Manager is empty

**Symptoms:** Your app reports the port is in use. `netstat` and Task Manager show nothing listening on that port.

**Likely verdict:** **Blocked by exclusion**

Windows reserved the port inside an **excluded port range** (often from Hyper-V, WSL, or Docker). No process owns the port, so nothing appears in Task Manager.

**What to do:**

1. Run **Port Check** on the port.
2. Open the **Port exclusion ranges matching this port** evidence section. Check whether the range is **Administered**.
3. For auto-generated (non-administered) ranges:
   - Try **Restart WinNAT** (brief Docker/WSL disruption possible), or
   - Use **Reserve port permanently** to claim the port so Hyper-V cannot take it again.
4. For administered ranges: use **Delete exclusion range**.

### Scenario 2: A known process holds the port

**Symptoms:** `netstat` or **All Ports** shows a PID and process name on the port.

**Likely verdict:** **Occupied by process**

**What to do:**

1. Run **Port Check** to confirm and see full evidence.
2. In the **Processes holding the port** section:
   - **End task** or **End process tree** if it is your application, or
   - **Stop service** if a Windows service owns it.
3. If the process is protected, FO-PID either hard-blocks termination (**End task** disabled) or shows an extra confirmation warning before allowing kill — see §10.

### Scenario 3: PID 4 / System owns the port

**Symptoms:** Other tools show PID 4 (System) or `svchost` on the port.

**Likely verdict:** **Occupied by HTTP.SYS**

HTTP.SYS is the Windows kernel HTTP stack. It holds the port on behalf of another application (IIS, Windows services, or developer tools using `http.sys` URL prefixes).

**What to do:**

1. Run **Port Check**.
2. Open **HTTP.SYS registrations** to see the real owner (PID and image name).
3. If a **URL ACL** matches, consider **Delete URL ACL** or stop the owning service.
4. Use **Copy full report** if you need to share details with a teammate.

---

## 9. Under the hood

FO-PID collects data from multiple Windows sources and combines them into a single verdict. Here is where each piece comes from:

| Source | Why it matters | Readable without Administrator? |
|--------|----------------|--------------------------------|
| Socket table (`IpHlpApi`) | Live TCP/UDP sockets with PIDs | Yes |
| Bind probe | Real bind success or failure (`10048` / `10013`) | Yes |
| Excluded port ranges (`netsh`) | Hyper-V / WSL / Docker invisible reservations | Yes (read) |
| Dynamic port range | Systemic health warning for ephemeral ports | Yes |
| HTTP.SYS servicestate | Real owner behind PID 4 | Yes |
| URL ACL | HTTP.SYS URL reservations | Yes |
| Portproxy | Port forwarding rules | Yes |
| Registry `ReservedPorts` | Persistent port reservations | Yes (read) |

### Elevation and mutations

- **Reading** diagnostic data generally works without elevation.
- **Mutating** actions (kill process, stop service, restart WinNAT, delete exclusion, reserve port, delete URL ACL, delete portproxy, fix dynamic range) require **Administrator** privileges and show confirmation dialogs.
- If a collector fails (for example, due to access denied), FO-PID records the error in **Diagnostic details** and continues with the remaining sources. One failure does not abort the whole diagnosis.
- The total diagnosis budget is about **10 seconds**.

For manual inspection of the same data, see the `netsh` cheat-sheet in [`README.md`](../README.md).

---

## 10. Safety notes

FO-PID is designed to make port diagnosis safer than running ad-hoc commands, but some actions carry risk. Read these before using remediation features.

### Protected processes

FO-PID has two levels of protection:

- **Hard-block** — for critical system processes (for example PID 0, PID 4, `lsass`, `csrss`). The **End task** button is disabled; termination is not possible.
- **Soft-warn** — for sensitive but terminable processes (for example `svchost`, `explorer`). The action is allowed, but the confirmation dialog shows an extra warning: *"This is a protected system process. Proceed with extreme caution."*

### Confirmations and UAC

- Most remediation actions show a **confirmation dialog** before executing.
- High-risk actions display: *"High risk — read carefully before confirming."*
- Actions that need elevation trigger a **UAC prompt**. If you cancel UAC, FO-PID shows *"Elevation was cancelled."*

### WinNAT restart side effects

**Restart WinNAT** can briefly disrupt active **Docker**, **WSL**, and other NAT-dependent connections. Use it when you understand the impact on running containers or virtual machines.

### Dynamic port range fix requires reboot

**Restore default dynamic port range** resets TCP ephemeral ports to 49152–65535. This change **requires a reboot** to take full effect. Plan accordingly on production machines.

### Copy commands

**Copy commands** puts the equivalent CLI commands on your clipboard. Review them before running in an elevated terminal outside FO-PID.

## 11. Command line (fopid-cli)

`fopid-cli.exe` is installed next to `FoPid.exe`. Run it from a terminal; some details (owning process, services, http.sys, firewall) need an elevated prompt. It never elevates itself.

| Command | Purpose |
|---|---|
| `fopid-cli check <port> [--udp] [--json\|--md]` | Full diagnosis report (plain text by default) |
| `fopid-cli free [<near-port>] [--count N] [--udp] [--allow-dynamic] [--json]` | Nearest free ports (default near 8080, count 5) |
| `fopid-cli scan <from>-<to> [--udp] [--all] [--json]` | Non-free ports in a range, one per line: `port status process/pid` |
| `fopid-cli --help`, `--version` | Usage and version |

Exit codes: `0` success/free, `1` port blocked or occupied, `2` usage error, `3` unexpected error.
