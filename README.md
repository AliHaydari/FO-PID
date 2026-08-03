# FU-PID — Find Out Why That Port Is Blocked

FU-PID is a Windows desktop app that explains **why a port is blocked or in use** on your machine. It combines live socket tables, Windows exclusion ranges, bind probes, HTTP.SYS state, URL ACLs, and registry reservations into one diagnosis — with safe remediation actions and a plain-text report you can paste into a ticket.

![Port Check screenshot placeholder](docs/screenshots/port-check.png)

## What is an excluded port range?

Windows maintains **excluded port ranges** — intervals of ports that user processes cannot bind, even when nothing appears to be listening. Hyper-V, WSL, Docker, and some VPN clients reserve these via the **Windows NAT (winnat)** service.

- **Non-administered ranges** (no trailing `*` in `netsh`) are auto-generated — you cannot delete them directly; restarting winnat or reserving the port persistently is the usual fix.
- **Administered ranges** (trailing `*`) were created by a user or policy — they can be removed with `netsh delete excludedportrange`.

FU-PID reads all four exclusion tables (TCP/UDP × IPv4/IPv6) and flags any checked or scanned port inside a matching range as **Excluded** before looking for a process.

![All Ports screenshot placeholder](docs/screenshots/all-ports.png)

## Features

- **Port Check** — single-port verdict with evidence expanders and remediation actions
- **All Ports** — virtualized list of TCP/UDP sockets with search, sort, and filters
- **Range Scan** — fast scan of a port range using socket table + exclusions (optional deep bind probe)
- **Settings** — English / فارسی (RTL), light/dark/system theme, elevation options

## Build and run

From the repository root (`e:\Workspaces\Xperimental\FU-PID`):

```powershell
dotnet restore FU-PID.sln
dotnet build FU-PID.sln -c Debug

# Unit tests (exclude live integration tests)
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "Category!=Integration"

# Integration tests against the live machine
dotnet test tests\FuPid.Core.Tests\FuPid.Core.Tests.csproj --filter "Category=Integration"

# Run the app
dotnet run --project src\FuPid.App\FuPid.App.csproj -c Debug -p:Platform=x64

# Portable Release output
dotnet publish src\FuPid.App\FuPid.App.csproj -c Release -r win-x64 --self-contained false -o publish\win-x64
```

Release build:

```powershell
dotnet build FU-PID.sln -c Release -p:Platform=x64
```

## Manual `netsh` cheat-sheet

Use these when you want to inspect the same data FU-PID collects, or when running without the app.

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

## License

See repository license file.
