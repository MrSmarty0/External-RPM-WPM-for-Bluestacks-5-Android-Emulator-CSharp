<div align="center">

# External RPM/WPM for BlueStacks 5 (C# .NET 4.8)

**Zero-dependency, pure C# (`.NET Framework 4.8`, x64) external Read/Write Process Memory (`RPM/WPM`) bridge + WinForms ESP overlay for BlueStacks 5 (`HD-Player.exe`).**

[![.NET Framework](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?style=flat-square&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0078D6?style=flat-square&logo=windows&logoColor=white)](https://github.com/MrSmarty0/External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp/releases)
[![Release](https://img.shields.io/github/v/release/MrSmarty0/External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp?style=flat-square&color=38bdf8)](https://github.com/MrSmarty0/External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-2ea44f?style=flat-square)](LICENSE)

[Overview](#overview) • [Architecture](#architecture) • [Build & Run](#build--run) • [API Reference](#api-reference) • [Credits](#credits)

</div>

---

## Overview

`BluestacksRpmWpm` is a standalone C# (`.NET Framework 4.8`, `x64`) external memory bridge and WinForms overlay sample for **BlueStacks 5 (`HD-Player.exe`)** using Win32 P/Invoke (`kernel32.dll`) — zero third-party NuGet packages required.

It locates guest RAM (`PVM`) inside `HD-Player.exe`, walks Android guest kernel structures to recover the target app's `PGD (CR3)`, and translates **Guest Virtual Addresses (`GVA`) → Guest Physical Addresses (`GPA`) → Host Virtual Addresses (`HVA`)**.

---

## Architecture

```text
+-------------------------------------------------------------------------+
|  1. Host Process Discovery (MemoryEngine.cs)                            |
|     CreateToolhelp32Snapshot(HD-Player.exe) -> VirtualQueryEx -> PVM    |
+------------------------------------+------------------------------------+
                                     |
                                     v
+-------------------------------------------------------------------------+
|  2. Guest Kernel Walk (Bluestacks.cs / KernelStructs.cs)                |
|     Walk Android init_task / task_struct -> match package name          |
|     Extract target mm_struct -> PGD (CR3) & VMA module list             |
+------------------------------------+------------------------------------+
                                     |
                                     v
+-------------------------------------------------------------------------+
|  3. Address Translation (GVA -> GPA -> HVA)                             |
|     4-level guest page-table walk using CR3 + translation cache         |
+------------------------------------+------------------------------------+
                                     |
                                     v
+-------------------------------------------------------------------------+
|  4. External RPM / WPM + Overlay (MainForm.cs / OverlayForm.cs)         |
|     BluestacksMemory.RawRead / RawWrite / ReadUInt32 / WriteUInt32      |
+-------------------------------------------------------------------------+
```

---

## Repository Layout

```text
External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp/
├── .gitignore
├── LICENSE
├── README.md
├── BluestacksRpmWpm.sln                 # Visual Studio 2022+ Solution (Debug|x64, Release|x64)
└── src/
    └── BluestacksRpmWpm/
        ├── BluestacksRpmWpm.csproj     # .NET Framework 4.8 x64 WinForms + UAC manifest
        ├── app.manifest                # requireAdministrator manifest
        ├── Program.cs                  # Application entry point
        ├── Core/
        │   ├── Bluestacks.cs           # Task, CR3, module resolution & RPM/WPM API
        │   ├── KernelStructs.cs        # Linux/Android guest struct offsets
        │   ├── MemoryEngine.cs         # Win32 P/Invoke RPM/WPM & page-table walker
        │   ├── EspData.cs              # Entity & matrix reader loop
        │   └── Offsets.cs              # Target guest offsets
        └── UI/
            ├── MainForm.cs             # Control UI
            └── OverlayForm.cs          # Transparent overlay renderer
```

---

## Build & Run

### Prerequisites

- **OS:** Windows 10 / 11 (`x64`)
- **SDK:** `.NET SDK` with `.NET Framework 4.8` targeting pack (or Visual Studio 2022 / MSBuild)
- **Emulator:** BlueStacks 5 (`HD-Player.exe`) running with target Android app open
- **Privileges:** **Administrator** (`app.manifest` requests elevation)

### Commands

```powershell
git clone https://github.com/MrSmarty0/External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp.git
cd External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp

# Build Release x64 via Solution (.sln) or dotnet CLI
dotnet build BluestacksRpmWpm.sln -c Release -p:Platform=x64

# Run (Administrator)
.\src\BluestacksRpmWpm\bin\x64\Release\net48\BluestacksRpmWpm.exe
```

Prebuilt binaries are also available on the [Releases](https://github.com/MrSmarty0/External-RPM-WPM-for-Bluestacks-5-Android-Emulator-CSharp/releases/latest) page.

---

## API Reference

- `BluestacksMemory.Setup(string packageName = "auto") -> bool`
- `BluestacksMemory.IsReady -> bool`
- `BluestacksMemory.Cr3 -> ulong`
- `BluestacksMemory.DetectedPackage -> string`
- `BluestacksMemory.GetModuleBase(string moduleName, int index = 1) -> ulong`
- `BluestacksMemory.RawRead(ulong addr, int size) -> byte[]`
- `BluestacksMemory.RawWrite(ulong addr, byte[] data) -> bool`
- `BluestacksMemory.ReadUInt32(ulong addr) -> uint?` / `WriteUInt32(ulong addr, uint value) -> bool`
- `BluestacksMemory.ReadSingle(ulong addr) -> float?` / `WriteSingle(ulong addr, float value) -> bool`
- `BluestacksMemory.ClearCaches()` / `BluestacksMemory.Shutdown()`

---

## Credits

- **Original BlueStacks 5 External RPM/WPM Research:** [@Xanderca](https://github.com/Xanderca)
- **C# (.NET 4.8) Port & Maintenance:** [@MrSmarty0](https://github.com/MrSmarty0)
