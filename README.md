# Aegis Overlay

A lightweight, zero-dependency, single-file C# Windows utility combining an **NVIDIA-style horizontal performance & clock overlay** (`FPS | GPU °C | CPU °C | TIME`) with a **safe global keyboard & mouse input locker**.

**Author:** Nestor  
**License:** [MIT](LICENSE)

---

## Quick Install (Windows 10 / 11)

Downloads the source from GitHub, compiles locally using Windows' built-in C# compiler (no external tools or prebuilt binaries required), and installs to `%LOCALAPPDATA%\Programs\AegisOverlay` + Start Menu.

**PowerShell:**

```powershell
irm https://raw.githubusercontent.com/nnsteaa/aegis-overlay/main/web-install.ps1 | iex
```

**Command Prompt (CMD):**

```cmd
powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/nnsteaa/aegis-overlay/main/web-install.ps1 | iex"
```

> Inspect the installer script anytime: [web-install.ps1](https://raw.githubusercontent.com/nnsteaa/aegis-overlay/main/web-install.ps1)

---

## Features

- **Performance & Clock Overlay**
  - **NVIDIA-style typography & layout:** Uses Windows' built-in **Bahnschrift** (DIN 1451) font with crisp `1 px` vertical separators and transparent drop-shadowed text—plus a live tray **Font** picker (`Bahnschrift`, `Bahnschrift SemiCondensed`, `Segoe UI Variable Display`, `Segoe UI`, `Consolas`).
  - **Live GPU Temp:** Direct NVIDIA NVML (`nvml.dll`) telemetry.
  - **Live CPU Temp:** Acer ACPI WMI (`AcerGamingFunction`) with automatic fallback to Windows thermal zones and LibreHardwareMonitor/OpenHardwareMonitor WMI.
  - **Anti-Cheat-Safe Live FPS:** Uses OS-level Windows ETW (`Microsoft-Windows-DXGI` & `Microsoft-Windows-D3D9` Present events) with **zero DLL injection**. *(Displays `N/A` on desktop/Explorer.)*
  - **Built-in Clock:** 12-hour or 24-hour clock with optional seconds and toggleable `TIME` label.
  - **Laptop Battery Friendly:** Hiding the overlay (`Alt + R`) stops the UI timer, pauses polling, and releases `nvml.dll` so NVIDIA Optimus can put your discrete GPU to sleep.

- **Input Locker**
  - Lock keyboard + mouse, keyboard only, or mouse only with customizable global hotkeys.
  - **No Stuck Keys:** Hook tracks left/right modifier states directly across locked keystrokes and suppresses matching key-ups cleanly.
  - **Built-in Failsafes:** Instant `Ctrl + Alt + U` unlock, re-press lock hotkey toggle, optional `AutoUnlockMinutes` timer, and automatic unlock on Windows lock screen (`Win + L`) or app exit.

---

## Hotkeys

| Shortcut | Action |
|---|---|
| **`Alt + R`** | Show / Hide Overlay |
| **`Alt + Shift + R`** | Unlock Overlay position (drag or Arrow keys to nudge 1px, `Enter` to lock) |
| **`Ctrl + Alt + 1`** | Lock **Keyboard + Mouse** (press again to unlock) |
| **`Ctrl + Alt + 2`** | Lock **Keyboard only** (press again to unlock) |
| **`Ctrl + Alt + 3`** | Lock **Mouse only** (press again to unlock) |
| **`Ctrl + Alt + U`** | **Unlock all** |

---

## System Requirements

- **OS:** 64-bit Windows 10 or Windows 11 (uses built-in .NET Framework 4.x—no external runtimes or NuGet packages required).
- **Privileges:** Runs as Administrator for ETW FPS tracing and low-level hardware/WMI sensors.
- **Hardware notes:**
  - `GPU °C` requires an NVIDIA GPU with standard drivers (`nvml.dll`); AMD/Intel-only PCs show `N/A` for GPU temp.
  - `CPU °C` reads via Acer WMI, Windows thermal zones, or LibreHardwareMonitor/OpenHardwareMonitor WMI (boards that don't expose thermal WMI show `N/A` unless LibreHardwareMonitor is running).
  - Desktop overlays render over desktop, windowed apps, and borderless fullscreen / DX12 games.

---

## Build & Install from Source

Requires only Windows PowerShell and the built-in .NET Framework C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):

```powershell
# Contributors / quick local build without creating a code-signing certificate:
.\build.ps1 -Unsigned

# Or build and self-sign with a SHA-256 Authenticode certificate (defaults to CN=Nestor):
.\build.ps1
# Optional: specify your own signer CN
# .\build.ps1 -SignerName "YourName"

# Install to %LOCALAPPDATA%\Programs\AegisOverlay + Start Menu + Installed Apps:
.\install.ps1
```

*(Optional)* If you signed the binary and want Windows UAC on your PC to display a blue **"Verified publisher"** prompt, run **`trust-cert.ps1`** once from an **Administrator PowerShell** window:

```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\Programs\AegisOverlay\trust-cert.ps1"
```

---

## Uninstalling

Remove **Aegis Overlay** from **Windows Settings -> Apps -> Installed apps**, or run `uninstall.ps1` inside `%LOCALAPPDATA%\Programs\AegisOverlay`.
