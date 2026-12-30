<p align="right">
  <a href="README.md">Türkçe</a> &nbsp;|&nbsp; <strong>English</strong>
</p>

# SandDPI

Open-source, VPN-free DPI and DNS connection utility for Windows 10/11 (x64).

[![Latest Release](https://img.shields.io/github/v/release/SandL0J/SandDPI?style=flat-square&label=Release&color=10B981)](https://github.com/SandL0J/SandDPI/releases/latest)
[![Build](https://img.shields.io/github/actions/workflow/status/SandL0J/SandDPI/release.yml?style=flat-square&label=Build)](https://github.com/SandL0J/SandDPI/actions/workflows/release.yml)
![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-475569?style=flat-square)
[![License](https://img.shields.io/badge/License-GPL--3.0-475569?style=flat-square)](LICENSE)

[Download Latest Release](https://github.com/SandL0J/SandDPI/releases/latest) · [Installation](#installation) · [Usage](#usage) · [Build from Source](#build) · [Changelog](CHANGELOG.md)

---

<a id="about"></a>
## About

**SandDPI** is a native Windows desktop utility built on in-process WinDivert 2.2 to bypass ISP Deep Packet Inspection (DPI) and DNS restrictions without a VPN or external `.cmd` / `.bat` scripts.

- **Not a VPN:** Does not route traffic through remote servers, does not change your IP address, and adds no tunnel overhead to downloads or games.
- **Fast first-time setup (~10 seconds):** A 3-phase Auto-Tuner checks connectivity, detects DNS hijacking, and selects the lightest working bypass for your network.
- **Safe default whitelist:** Defaults to **All sites** scope while keeping banking, government portals, and anti-cheat/game launchers (Valorant, EasyAC, BattlEye, Steam, Epic, etc.) untouched via `lists/exclude_whitelist.txt`.
- **ISP presets and encrypted DNS (DoH):** Includes ready-to-use presets for Superonline Fiber, Türk Telekom, Vodafone Fiber / Net, TurkNet, and Kablonet, plus encrypted DoH and Port 5353 DNS options (Cloudflare, AdGuard, Google, OpenDNS).
- **Reset Network and clean uninstall:** One-click recovery stops stuck WinDivert services and flushes the OS DNS cache; clean uninstall removes scheduled tasks, settings, and driver leftovers.
- **Extensible country packs:** Drop any `.txt` domain list into `lists/countries/` and it appears automatically under `Settings > Sites`.

---

<a id="installation"></a>
## Installation

### Recommended: Windows Installer (`SandDPI-v2.0.0-setup.exe`)

For everyday use, download and run **`SandDPI-v2.0.0-setup.exe`** from the [Releases](https://github.com/SandL0J/SandDPI/releases/latest) page.

- Avoids running binaries directly from an unextracted ZIP archive.
- Adds Start Menu shortcuts and an optional Start with Windows task.
- Registers a clean Windows uninstaller (`--uninstall-cleanup`) that restores network state and removes leftovers.

### Alternative: Portable ZIP (`SandDPI-v2.0.0-win64.zip`)

If you prefer a portable setup, download **`SandDPI-v2.0.0-win64.zip`** from [Releases](https://github.com/SandL0J/SandDPI/releases/latest), extract all files into an empty folder, and run `SandDPI.exe`.

> SHA-256 checksums for the installer, archive, and individual binaries are published in `SHA256SUMS.txt` on the [Releases](https://github.com/SandL0J/SandDPI/releases/latest) page.

---

<a id="usage"></a>
## Usage

1. Launch **SandDPI** and approve the UAC administrator prompt.
2. On first launch, click **`Auto Setup & Connect`**. Within about 10 seconds, SandDPI tests your connection, applies the lightest working configuration, and connects. *(You can also skip and continue with defaults.)*
3. Use **`Connect`** / **`Disconnect`** on the home screen and choose your scope: **`All sites`** *(default)*, **`Discord & Roblox`**, or **`Custom list`**.
4. If sites fail to load or your network state gets stuck, open **`Troubleshoot`** for connection diagnostics and DNS speed tests, or click **`Reset Network`** to reset the WinDivert driver and flush the Windows DNS cache.

### Optional Features (`Settings > Advanced`)

To keep the main interface uncluttered, optional tools are disabled by default and can be enabled under `Settings > Advanced`:

- **Global shortcuts:** `Ctrl + Shift + D` toggles the connection; `Ctrl + Shift + O` toggles the in-game mini ping overlay.
- **In-game mini ping overlay:** Click-through latency and server indicator.
- **Custom bypass techniques and experimental Roblox region filter:** Fine-grained controls for advanced users.

> If your antivirus flags `WinDivert64.sys`, open `Settings > Advanced > Antivirus Exclusion Guide` to add the folder through Windows Security. SandDPI never modifies antivirus settings automatically.

---

<a id="build"></a>
## Build from Source

This repository contains pure source code only (no `.exe`, `.dll`, or `.sys` binaries). You can compile it with the `.NET Framework 4.x x64` compiler built into Windows 10/11:

```cmd
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe ^
  /target:winexe /platform:x64 /optimize+ /utf8output ^
  /win32manifest:src\app.manifest /win32icon:src\app.ico ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.ServiceProcess.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Runtime.Serialization.dll ^
  /out:SandDPI.exe ^
  src\*.cs
```

To run your self-compiled `SandDPI.exe`, place `x64\WinDivert.dll` and `x64\WinDivert64.sys` from the official open-source [WinDivert 2.2.2](https://github.com/basil00/WinDivert/releases/tag/v2.2.2) release next to the executable.

---

## License

SandDPI is open-source software licensed under [GPL-3.0](LICENSE).
Third-party driver notices (**WinDivert 2.2.2**, LGPL-3.0 / GPL-2.0) are included in [licenses/THIRD-PARTY-NOTICES.txt](licenses/THIRD-PARTY-NOTICES.txt) and [licenses/LICENSE-windivert.txt](licenses/LICENSE-windivert.txt).
