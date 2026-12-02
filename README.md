# FO-PID — Find Out Why That Port Is Blocked

FO-PID is a Windows desktop app that explains **why a port is blocked or in use** on your machine. It combines live socket tables, Windows exclusion ranges, bind probes, HTTP.SYS state, URL ACLs, and registry reservations into one diagnosis — with safe remediation actions and a plain-text report you can paste into a ticket.

![Port Check screenshot placeholder](docs/screenshots/port-check.png)

## What is an excluded port range?

Windows maintains **excluded port ranges** — intervals of ports that user processes cannot bind, even when nothing appears to be listening. Hyper-V, WSL, Docker, and some VPN clients reserve these via the **Windows NAT (winnat)** service.

- **Non-administered ranges** (no trailing `*` in `netsh`) are auto-generated — you cannot delete them directly; restarting winnat or reserving the port persistently is the usual fix.
- **Administered ranges** (trailing `*`) were created by a user or policy — they can be removed with `netsh delete excludedportrange`.

FO-PID reads all four exclusion tables (TCP/UDP × IPv4/IPv6) and flags any checked or scanned port inside a matching range as **Excluded** before looking for a process.

![All Ports screenshot placeholder](docs/screenshots/all-ports.png)

## Features

- **Port Check** — single-port verdict with evidence expanders and remediation actions
- **All Ports** — virtualized list of TCP/UDP sockets with search, sort, and filters
- **Range Scan** — fast scan of a port range using socket table + exclusions (optional deep bind probe)
- **Settings** — English / فارسی (RTL), light/dark/system theme, elevation options

## Build and run

From the repository root (`e:\Workspaces\Xperimental\FO-PID`):

```powershell
dotnet restore FO-PID.sln
dotnet build FO-PID.sln -c Debug

# Unit tests (exclude live integration tests)
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "Category!=Integration"

# Integration tests against the live machine
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "Category=Integration"

# Run the app
dotnet run --project src\FoPid.App\FoPid.App.csproj -c Debug -p:Platform=x64

# Portable + installer (self-contained win-x64)
# Requires Inno Setup 6.3 or newer (ISCC on PATH) for Setup.exe — or pass -SkipInstaller
powershell -File scripts\build-release.ps1
# Optional: powershell -File scripts\build-release.ps1 -Version 1.2.3 -SkipInstaller
# PowerShell 7+: pwsh -File scripts\build-release.ps1
```

Release build:

```powershell
dotnet build FO-PID.sln -c Release -p:Platform=x64
```

## Command line (`fopid-cli`)

`fopid-cli.exe` ships next to `FoPid.exe` (ZIP and Setup; the installer has an optional "Add fopid-cli to PATH" task).

```powershell
fopid-cli check 8080 [--udp] [--json|--md]        # diagnosis report; exit 0 = free, 1 = blocked
fopid-cli free 8080 [--count 5] [--udp] [--allow-dynamic] [--json]
fopid-cli scan 8000-8100 [--udp] [--all] [--json]  # non-free ports only, unless --all
fopid-cli --help | --version
```

Exit codes: 0 success/free, 1 port blocked/occupied, 2 usage error, 3 unexpected error. Some details (owning process, services, http.sys, firewall) need an elevated prompt; the tool never elevates itself.

## Manual `netsh` cheat-sheet

Use these when you want to inspect the same data FO-PID collects, or when running without the app.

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
# Restart Windows NAT (may clear auto-generated exclusions)
net stop winnat
net start winnat

# Reserve a port persistently (administered exclusion)
netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent

# Delete an administered exclusion range
netsh int ipv4 delete excludedportrange protocol=tcp startport=8080 numberofports=1

# Restore default TCP dynamic range (reboot required)
netsh int ipv4 set dynamicport tcp start=49152 num=16384
```

## Requirements

- Windows 10 1809+ / Windows 11
- .NET 10 SDK
- Windows App SDK 1.8 (referenced by the project)

## Releasing

Artifacts: `FO-PID-<version>-win-x64.zip` (portable) and `FO-PID-Setup-<version>.exe` (Inno Setup). Default version lives in `Directory.Build.props`.

### Local

1. Install [Inno Setup 6.3 or newer](https://jrsoftware.org/isinfo.php) and ensure `ISCC.exe` is on PATH (or use the default install path under Program Files).
2. From repo root: `powershell -File scripts\build-release.ps1` (add `-SkipInstaller` to build only the portable ZIP).
3. Find outputs under `artifacts\`.

### GitHub Releases

1. Enable Actions on the repository (Settings → Actions → General).
2. Allow workflows to create releases with `GITHUB_TOKEN` if your org restricts this.
3. Confirm or bump `<Version>` in `Directory.Build.props`, commit, and push the branch.
4. Tag and push:
   ```powershell
   git tag v1.0.0
   git push origin v1.0.0
   ```
5. Open the **Actions** tab and wait for the **Release** workflow to finish.
6. Open the **Releases** tab — ZIP and Setup.exe are attached.

To test the pipeline without publishing a Release: **Actions → Release → Run workflow** and enter a version (e.g. `1.0.0`). That run uploads workflow artifacts only.

## License

See repository license file.
