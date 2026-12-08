<div align="center">

<img src="Launcher/Resources/Drawable/smapi_icon.png" width="128" alt="SMAPI icon">

# SMAPI Launcher

**Stardew Valley + SMAPI on Android, now with a built-in custom APK selector.**

> Fork of [NRTnarathip/SMAPI-Android-Launcher](https://github.com/NRTnarathip/SMAPI-Android-Launcher).
> I added a **custom APK selector / manager**: import Stardew Valley APK files into the app,
> label them with your own description and notes, and pick which one to play, with no Play Store install needed.

[![Version](https://img.shields.io/badge/version-2.3.0.3-2ea44f?style=flat-square)](https://github.com/birdmandareal/SMAPI-Android-Launcher/releases)
[![Platform](https://img.shields.io/badge/Android-9%2B%20%C2%B7%20arm64-3ddc84?style=flat-square&logo=android&logoColor=white)](#requirements)
[![.NET](https://img.shields.io/badge/.NET-9-512bd4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![License](https://img.shields.io/badge/license-GPL--3.0-blue?style=flat-square)](LICENSE)

<a href="https://github.com/birdmandareal/SMAPI-Android-Launcher/releases/latest">
  <img src="https://img.shields.io/badge/%E2%AC%87%EF%B8%8F%20Download%20APK-latest%20release-2ea44f?style=for-the-badge" alt="Download APK" height="44">
</a>

</div>

<br>

<p align="center">
  <img src="Launcher/docs/images/home.png" width="320" alt="SMAPI Launcher home screen showing the custom APK as the game source, SMAPI status and the Manage APKs button">
</p>

## What's different from the original?

An Android SMAPI launcher where you can **select a Stardew Valley APK** instead of being tied to the Play Store install:

- 📦 **APK manager:** import Stardew Valley APK files into the app, keep several of them, and pick which one to play.
  The Play Store / Galaxy Store install still works and shows up in the same list.
- 📝 **Descriptions and notes:** name each APK and keep notes on it (which mods work, where it came from, …).
  The manager shows each APK's version, size and import date.
- 📂 **Any APK layout:** a single `.apk`, a base APK plus its splits, or an `.apks` / `.xapk` / `.apkm` bundle.
  The original launcher only accepted a Play Store install with exactly two split APKs.
- 🔗 **"Open with":** open an APK *or a SMAPI mod `.zip`* from your file manager (or share it) and choose the launcher.
  APKs go to the APK manager, mod zips are installed straight into the Mods folder.
- 🔔 **Update notice:** the launcher tells you when a new release of this fork is on GitHub.
- ⬆️ **Mod update checker:** the Mods tab checks your mods' `UpdateKeys` through SMAPI's update service
  (Nexus, GitHub, ModDrop, CurseForge), badges mods that have a newer version and opens their download page.
- ⏳ **Import progress:** a progress bar while large APKs are copied.
- 🧹 **Clean game files:** switching APKs re-extracts the game files from scratch, so nothing stale is left behind.
- 🤝 **Installs alongside the original:** its own package name, so you can keep the official launcher too.
- 🐧 **Linux build script:** `tools.sh` builds, signs and installs from Linux (`tools.cmd` is still there for Windows).

## About

This launcher runs **Stardew Valley with SMAPI mods** directly on your Android device: an SMAPI mod loader for Android
that can play from the Play Store install or from a Stardew Valley APK file you select.

It takes the game files from your copy of Stardew Valley, extracts its assemblies, applies Harmony patches,
and boots a custom Mono runtime, all from a small Material 3 interface. No PC, no modified game install.

The game can come from either:

- the **Play Store / Galaxy Store** install on your phone, or
- an **APK file** you import into the launcher's built-in APK manager. You don't need the store install at all.

> [!NOTE]
> Use an APK of **your own copy** of the game. Supported formats: a single `.apk`, a base APK plus its
> split `.apk`s, or an `.apks` / `.xapk` / `.apkm` bundle (encrypted `.apkm` bundles aren't supported).
> Stardew Valley **1.6.15.3 or newer** is required.

## Features

| | Feature | What it does |
|:-:|---------|--------------|
| 📦 | **APK manager** | Import Stardew Valley APKs (or use "Open with" from a file manager), add your own description and notes, see each one's version, and switch the active APK or go back to the store install. |
| 🎮 | **One-tap launch** | Patches and launches the game with SMAPI in a single press. |
| 🧩 | **Mod Manager** | Enable/disable, sort, search and delete mods. Edit `config.json` with a built-in tree editor. |
| 💾 | **Save Manager** | Import saves from `.zip`/`.rar`, export them as `.zip`, and see each farm's type, season, gold and playtime. |
| 📜 | **Log viewer** | Severity filters, paged view and **one-click upload to [smapi.io/log](https://smapi.io/log)**. |
| ⬇️ | **SMAPI updates** | Check, download and reinstall the latest SMAPI without uninstalling anything. |
| 🔄 | **Launcher updates** | Built-in checker tells you when a newer release of this fork is available. |
| 📊 | **Status panel** | Launcher, game and SMAPI versions, build codes and install state at a glance. |
| 🎨 | **Themes** | Dark and festive Christmas palettes. |
| 🐧 | **Linux build** | `tools.sh` builds and installs from Linux, alongside the Windows `tools.cmd`. |

## Requirements

- Android **9.0 (API 28)** or newer
- **64-bit** device (`arm64-v8a`). 32-bit devices are not supported.
- Stardew Valley **1.6.15.3+**, either installed from the **Play Store / Galaxy Store** or as an **APK file** of it

## Install

1. Download the latest APK from the [Releases page](https://github.com/birdmandareal/SMAPI-Android-Launcher/releases/latest).
2. Install it, then open the launcher.
3. No store install? Tap **Manage APKs** on the Launcher & Game card, then **Add APK**, and pick your
   Stardew Valley APK. You can also open the APK from a file manager and choose this launcher.
4. Tap **Download SMAPI** → **Install** on the SMAPI card, then **Play Game**.

> [!IMPORTANT]
> This fork uses its own package name, so it installs **alongside** the official SMAPI Launcher instead of
> replacing it. Its data folder is separate: install SMAPI in it and copy your mods and saves over.

Upstream walkthrough with screenshots (the store-install flow is the same):
**[How To Install SMAPI →](https://github.com/NRTnarathip/SMAPI-Android-Launcher/wiki/How-To-Install-SMAPI)**

<sub>Building from source? See [Launcher/docs/building.md](Launcher/docs/building.md). On Linux, use `./tools.sh`.</sub>

## Community & credits

- Based on **[SMAPI Launcher by NRTnarathip](https://github.com/NRTnarathip/SMAPI-Android-Launcher)**, which did all the hard work of running SMAPI on Android
- 💬 **[SMAPI Thailand & Global Discord](https://discord.com/invite/ETtycvcJjr)**: upstream support and modding chat
- Thanks to **Eky-Team** for the guides and resources on patching .NET 8 to .NET 9
- Thanks to **Pathoschild** for SMAPI, guidance and the Stardew modding community

## License

[GNU General Public License v3.0](LICENSE), same as upstream.
