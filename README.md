# OpenBuds Control

An unofficial, lightweight, standalone Windows desktop companion for **realme, OnePlus, OPPO, and DIZO** Bluetooth earbuds — built with native Windows Bluetooth RFCOMM and WPF.

> **Disclaimer:** OpenBuds Control is an independent open-source project and is **not** affiliated with, endorsed by, or associated with realme, OnePlus, OPPO, or DIZO. All product names and trademarks belong to their respective owners.

> **Testing Status & AI Authorship:**
> - **Initial Testing Only:** Only initial testing of working with earbuds has happened so far — nothing beyond initial verification has been completed yet (broad real-world testing across other models and edge cases is still pending).
> - **Made by Google Antigravity (AI) with User Inputs:** Everything in this project — the entire codebase, UI design, icon integration, documentation, and standalone packaging — was made by AI (**Google Antigravity**) based on user inputs, requirements, and iterative feedback.

---

## Screenshots

| Overview & ANC (Light Mode) | Sound & Equalizer (Dark Mode) |
| :---: | :---: |
| ![Overview & ANC Light Mode](screenshots/OpenBuds_Overview_Light.png) | ![Sound & Equalizer Dark Mode](screenshots/OpenBuds_Sound_EQ_Dark.png) |

| Touch Controls & Dual-Device Multipoint |
| :---: |
| ![Touch Controls & Multipoint](screenshots/OpenBuds_Touch_Controls_Light.png) |

---

## Features

- **Single-File Portable `.exe`:** ~465 KB standalone executable with zero external runtime dependencies (uses built-in Windows `.NET Framework 4.x` + WPF).
- **Live Battery & Wear Detection:** Left earbud, Right earbud, and Charging Case percentages, charging indicators, and In-Ear / In-Case / Out / Case-Closed status.
- **Noise Control (ANC):** Switch between Noise Cancellation (**Smart**, **Deep**, **Medium**, **Light**, **Adaptive**), **Transparency**, and **Off**, plus **Wind Noise Reduction** and **Vocal Enhancement**.
- **Sound & Equalizer:** Model-specific master presets, **Dynamic Bass** / **3-Band Dynamic Sound** (`Bass / Vocals / Treble`), and a **Custom 6-Band Equalizer** (`-6 dB` to `+6 dB`) with a live Bezier frequency response curve.
- **Smart Modes & Tools:** **Game Mode** (low latency), **In-Ear Detection** (auto play/pause), **Hi-Res Audio** (LDAC/LHDC), **3D Spatial Audio** (supported models), **Auto-Answer Calls**, **Volume Enhancer**, **Find My Earbuds** (ring/stop), and **Ear Tip Fit Test**.
- **Touch Controls & Multipoint:** Remap Left/Right Double Tap, Triple Tap, and Long Press, customize the long-press ANC cycle, and manage dual-device connections.
- **Adaptive Windows 11 UI:** Automatically syncs with Windows Light/Dark mode and accent color, switches window/taskbar/tray icons dynamically between Light and Dark themes, minimizes to the System Tray, and restores cleanly when launched again.
- **140+ Supported Models:** Built-in `ModelCatalog` covering realme Buds Air / Air Pro / Air 3 / Air 5 / Air 6 / Air 7 / Air 8, Buds T100–T500, N1, Buds Clip, Buds Wireless, OnePlus Buds / Nord / Ace / Bullets, OPPO Enco, and DIZO models. *(Generic non-OPOv1 Bluetooth brands are not supported.)*

---

## Download & Run

1. Go to [**Releases**](../../releases) and download **`OpenBuds.Control.exe`**.
2. Turn **Bluetooth ON** in Windows and pair your earbuds (open the charging case lid or wear an earbud).
3. Double-click **`OpenBuds.Control.exe`**.

> **Note on Windows SmartScreen:** Because the executable is self-compiled and unsigned, Windows may display *"Windows protected your PC"*. Click **More info → Run anyway**, or inspect the source code and build it yourself using `build.bat`.

---

## Build from Source (Windows 10 / 11 x64)

No Visual Studio or SDK installation is required — `build.bat` uses the built-in Windows `.NET Framework 4.x` C# compiler (`csc.exe`):

```bat
build.bat
```

This compiles `OpenBuds Control.exe` cleanly into the parent directory.

---

## Credits & Acknowledgments

- Protocol interoperability and model capability mappings were informed by community reverse-engineering efforts in [spizganed/QuickBuds](https://github.com/spizganed/QuickBuds) and [udaysinh-git/realme-buds-desktop](https://github.com/udaysinh-git/realme-buds-desktop).
- Everything in this project (code, UI, protocol implementation, documentation, and packaging) was made by **Google Antigravity (AI)** from user inputs and feedback.

## License

Licensed under the [MIT License](LICENSE).
