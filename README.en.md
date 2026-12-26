<p align="right"><a href="README.md">🇧🇷 Português</a> | <strong>🇺🇸 English</strong></p>

# PRD Tech Diagnostics (`PRDTechDiagnostico.exe` · v0.2.0)

> **A free, ultra-lightweight (~200 KB), 100% read-only, open-source Windows PC diagnostic tool (hardware, RAM/XMP, BIOS/UEFI, monitor refresh rate, laptop battery health, disk SMART/TRIM, local network, visual effects, bloatware inventory, BSOD/Event Viewer logs, and Antivirus/Windows Update checks) — zero installation, zero system changes.**

Built by **[PRD Tech](https://instagram.com/prd.tech)** for fast pre-diagnostics, repair bench workflows, and open community collaboration.

> *Note: the application UI and exported reports are currently in Brazilian Portuguese (`pt-BR`). Community PRs for localization are welcome!*

---

## ✨ Key Features

1. **100% Read-Only Guarantee:** never modifies the Windows Registry, services, installed apps, or personal files (never touches `Downloads` or user documents).
2. **Clear Traffic-Light Dashboard (🟢 OK · 🟡 Warning · 🔴 Critical):**
   * **Health & Performance Score (0–100)** computed locally using deterministic rules (zero cloud or internet dependency).
   * **6 Summary Cards:** Hardware & Drivers, Storage, Memory & Processes, Health, Logs & Security, Boot, Visuals & Debloat, and Gaming, Display & Network.
   * **Human-Readable Findings:** explains every detected bottleneck and what can be safely improved.
3. **Comprehensive Local Telemetry & Logs:**
   * **Hardware, BIOS & Battery:** CPU, motherboard, BIOS age, **UEFI vs Legacy**, **Secure Boot**, **TPM 2.0**, RAM (sticks, DDR generation, Single/Dual Channel, and **disabled XMP/EXPO/DOCP detection**), GPU (model, driver version/age, NVIDIA temp/VRAM via `nvidia-smi`, Microsoft Basic Display Adapter detection), **real monitor supported vs active refresh rate (Hz)** via `EnumDisplaySettings`, and **laptop battery wear** (design vs full-charge mWh + cycle count).
   * **Storage:** physical drives (NVMe/SATA SSD vs mechanical HDD), SMART health counters (temp, wear, power-on hours when elevated), **SSD TRIM**, **Pagefile (Virtual Memory)**, free space, and read-only temp/cache measurement.
   * **Health, Logs & Security (last 30 days):** BSODs/Minidumps, `WHEA-Logger` hardware errors, unexpected shutdowns (`Kernel-Power 41` / `6008`), GPU driver resets (`nvlddmkm`/`amdkmdag`), Disk/NTFS errors, Device Manager error codes, **active Antivirus status** (`SecurityCenter2`), and **last Windows Update date**.
   * **Visual Effects & Debloat Inventory (Read-Only):** inspects animations, transparency, and ClearType with an **honest hardware-aware performance estimate** (no fake "+50 FPS" claims), lists pre-installed/OEM bloatware for manual review, background apps policy, Windows suggestions, startup items (`StartupApproved`), and **Fast Startup** (`Hiberboot`).
   * **Local Network (LAN-Only) & Gaming:** detects **Ethernet cables capped at 100 Mbps**, **2.4 GHz Wi-Fi** and weak signal (`<55%`), **DNS provider** (Cloudflare/Google/Quad9/ISP), manual Windows Proxy, **LAN-only ping to your local router** (zero external internet traffic), GameDVR, HAGS, Edge background mode, and known hook/overlay conflicts (DisplayFusion, TaskBarHero, Afterburner/RTSS, RGB suites).
4. **Privacy Mode & 1-Click Exports:**
   * **Privacy Mode (enabled by default):** automatically masks your computer name (`PC-ANONIMO`) and Windows username (`Usuario` / `C:\Users\<Usuario>`) across HTML, TXT, Markdown, JSON, and the `.ZIP` filename — safe to share on forums, Discord, or support chats.
   * **Markdown Report (`relatorio_diagnostico.md`):** **Copiar .MD** and **Exportar .MD** buttons to copy or save the full diagnostic in GFM (tables and traffic-light emojis), ideal for GitHub, Notion, Obsidian, or technical review.
   * **Visual HTML Report (`Relatorio_Visual_PRD_Tech.html`):** dark-themed standalone report with print/PDF support.
   * **Full `.ZIP` Bundle (`PRD_Tech_Diagnostico_<PC>_<DATE>.zip`):** packs HTML + `relatorio_tecnico_completo.txt` + `relatorio_diagnostico.md` + `diagnostico_estruturado.json`.
   * **Copy Quick Summary:** copies a clean ~10-line summary (without exposing PC/username) to the clipboard.

---

## 🚀 Getting Started (End Users)

1. Download the latest release from **[GitHub Releases](https://github.com/prada0ne/prd-tech-diagnostico/releases/latest)**.
2. **Double-click** `PRDTechDiagnostico.exe` — no installer required (runs natively on Windows 10 and Windows 11 via built-in `.NET Framework 4.8`).
   * *About Windows SmartScreen:* because this is an independent open-source binary without a paid EV code-signing certificate, Windows may show *"Windows protected your PC"* on first launch. Click **More info → Run anyway**, or inspect the source code and build it yourself in 3 seconds.
3. Click **Iniciar Diagnóstico Completo** (Start Full Diagnostic) and wait ~10 seconds.
   * *(Optional)* For full SMART counters, TPM 2.0 details, and restricted Event Viewer logs, click **Reabrir como Admin** (Reopen as Admin) in the top-right corner.
4. Export via **Copiar .MD**, **Exportar .MD**, **Abrir Relatório Visual (HTML)**, **Copiar Resumo**, or **Exportar Pacote (.ZIP)**.

### CLI Mode (Repair Bench / Automation)
```powershell
# Standard export (bench mode)
.\PRDTechDiagnostico.exe --export "C:\Temp\ClientReport"

# Anonymized export (Privacy Mode)
.\PRDTechDiagnostico.exe --export "C:\Temp\AnonymousReport" --private
```

---

## 🛠️ Building & Contributing

### Option 1 — Zero Dependencies (Native Windows Compiler)
Requires no Visual Studio or `.NET SDK` — compiles directly with the built-in Windows `.NET Framework 4.8` `csc.exe`:

```powershell
# Build dist\PRDTechDiagnostico.exe
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# Run the unit test suite (Analyzer rules + Privacy Mode)
powershell -NoProfile -ExecutionPolicy Bypass -File .\test.ps1
```

### Option 2 — Visual Studio / VS Code (IntelliSense & Debugging)
Open `PRDTechDiagnostico.csproj` in Visual Studio or VS Code (C# Dev Kit), or run `dotnet build`.
> *Contributor note:* the project pins `<LangVersion>5</LangVersion>` to preserve 100% compatibility with lightweight `csc.exe` builds (`build.ps1`). Every Pull Request is automatically checked by GitHub Actions across `build.ps1`, `dotnet build`, unit tests (`test.ps1`), and an end-to-end `--private` ZIP leak audit.

### Project Structure
* `src/Models.cs` — diagnostic data models.
* `src/Collectors/` — modular read-only collectors (`Collectors`, `HardwareCollector`, `StorageCollector`, `SettingsAndProcessesCollector`, `DebloatCollector`, `HealthSecurityNetworkCollector`, `NetworkCollector`).
* `src/Analyzer.cs` — deterministic scoring (0–100) and diagnostic rules engine.
* `src/ReportExporter.cs` — HTML, TXT, Markdown, JSON, `.ZIP` generation and Privacy Mode masking.
* `src/UiTheme.cs` & `src/MainWindow.cs` — dark WPF user interface.
* `tests/UnitTests.cs` — automated unit tests for scoring rules and privacy anonymization.

---

## 🔒 Privacy, Security & Auditability
* **Zero Telemetry:** no data is ever sent to the internet — runs 100% offline (the optional router ping only touches your private LAN gateway IP).
* **100% Local & Read-Only:** reports only leave your PC if you explicitly export and share them.
* **Transparent GitHub Actions Builds:** official binaries under **Releases** are compiled directly on GitHub's Windows runners from the public `src/` tree (see `.github/workflows/release.yml`).
* **SHA-256 Verification:** every release ships with `SHA256SUMS.txt` so you can verify binary integrity in PowerShell:
  ```powershell
  Get-FileHash .\PRDTechDiagnostico.exe -Algorithm SHA256
  ```
* **Open Source (MIT):** audit `src/Collectors/`, read [SECURITY.md](SECURITY.md), or compile your own executable locally with `.\build.ps1`.

---

Instagram: [@prd.tech](https://instagram.com/prd.tech)
