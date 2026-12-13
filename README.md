# KSP Copilot

A modular diagnostic copilot mod suite for **Kerbal Space Program 1 (1.12.x)** written in **C# (.NET Framework 4.7.2 / Unity IMGUI)**.

Instead of replacing your piloting with full autopilot or cluttering your screen with massive data spreadsheets, **KSP Copilot** translates raw telemetry into clear, actionable diagnostics to help you design better rockets and fly cleaner manual ascents.

---

## Design Principles

- **Advisory in flight, helpful in the VAB:** Never hijacks throttle or SAS in flight. Offers optional 1-click Thrust Limiter tuning in the VAB.
- **Modular architecture:** A lightweight shared core (`KSPCopilot.Core`) plus independent per-pillar satellite DLLs isolated by game scene (`EditorAny` vs. `Flight`).
- **Performance & zero-GC discipline:** Event-driven in the editor and single-pass throttled telemetry in flight to avoid garbage collection stutters on heavily modded installs.
- **Zero external dependencies:** Uses stock `ApplicationLauncher`, native `InputLockManager` click-through protection, and a dedicated dark IMGUI theme that coexists cleanly with stock UI and **ZTheme**.
- **Mod-friendly persistence:** Settings and window positions are saved inside `GameData/KSPCopilot/PluginData/settings.cfg` so **ModuleManager** cache is never invalidated.

---

## Ecosystem Modules

| Module | Scene | Status | Summary |
|---|---|---|---|
| **KSPCopilot.Core** | `Editor` / `Flight` | Implemented (v0.1.0) | Unified toolbar hub, dark IMGUI theme, click-through input lock, `PluginData` persistence, extensible `IEngineProvider`. |
| **KSPCopilot.Math** | Pure C# | Implemented (v0.1.0) | Unity-free physics & propulsion math library backed by fast `xUnit` unit tests. |
| **KSPCopilot.VabTrafficLight** | `EditorAny` | Implemented (v0.1.0) | Launch-stage TWR traffic light, dynamic celestial body & altitude presets, conservative safety margin, SRB-first Thrust Limiter solver, and upper-stage critical TWR badge. |
| **KSPCopilot.AeroXRay** | `EditorAny` / `Flight` | Planned (Phase 2) | Static VAB drag pre-inspection + real-time Top 3 drag villains with 3D part highlight, Gravity/Drag/Steering Δv loss integration, and post-ascent report card. |
| **KSPCopilot.LaunchAssist** | `Flight` | Planned (Phase 3) | Minimalist HUD with TWR-adaptive pitch curve, Max Q / AoA warnings, configurable Apoapsis target with residual-drag margin, and MECO `[X]` countdown. |

---

## Pillar 1 Highlights (`VabTrafficLight`)

- **Traffic Light TWR Readout:** Instant Red / Yellow / Green diagnosis on the launch stage with clear engineering feedback.
- **Dynamic Bodies & Altitude Presets:** Reads `FlightGlobals.Bodies` dynamically (works with **OPM / Kopernicus**) and evaluates atmospheric thrust/gravity at `0 km (ASL)`, `10 km`, `25 km`, or `Vacuum`.
- **Conservative Safety Margin:** Configurable target TWR (default `1.50`) + safety buffer (`0%`, `+5%`, `+10%`) and conservative upward rounding (`Math.Ceiling`) so your rocket is never underpowered on the pad.
- **SRB-First Thrust Limiter Solver:** When a launch stage combines Solid Rocket Boosters and liquid engines, prioritizes limiting SRBs first (preserving `100%` liquid thrust for in-flight throttle control) and propagates changes across symmetry counterparts.
- **Upper-Stage Safety Badge:** Walks the part/decoupler tree to warn discreetly if any upper stage has critical vacuum TWR (`< 0.70`).

### Before & After (1-Click SRB-First Tuning)

| Before — Overpowered (`TWR 5.26`, Red) | After — 1-Click Applied (`TWR 1.61`, Green) |
|---|---|
| ![Before tuning](docs/images/vab-before-mammoth.jpg) | ![After tuning](docs/images/vab-after-srb.jpg) |

See the full step-by-step walkthrough in [docs/VAB_TRAFFIC_LIGHT_GUIDE.md](docs/VAB_TRAFFIC_LIGHT_GUIDE.md).

---

## Mod Compatibility

Designed to run clean on Stock KSP 1.12.x while migrating seamlessly into heavily modded campaigns:

- **TweakScale / B9PartSwitch / InterstellarFuelSwitch:** Reads mass and thrust from live part instances rather than prefabs.
- **Outer Planets Mod (OPM) / Kopernicus:** Dynamically enumerates all loaded celestial bodies and atmospheric curves.
- **ZTheme:** Dedicated dark IMGUI styling avoids clashing with custom stock UI skins.
- **ModuleManager:** Runtime config lives strictly under `PluginData/`.
- **KSP Interstellar Extended (KSPI-E):** Core exposes `IEngineProvider` so custom propulsion adapters can be plugged in without rewriting math or UI.

---

## Building from Source

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/) (SDK-style `.csproj` uses `Microsoft.NETFramework.ReferenceAssemblies.net472`, so no legacy .NET 4.7.2 Developer Pack is required)
- A local Kerbal Space Program 1.12.x installation (a clean stock copy such as `KSP_Dev` is recommended for fast iteration)

### Setup & Build
1. Copy `Directory.Build.props.user.example` to `Directory.Build.props.user` (gitignored) and point `<KspDir>` to your KSP directory:
   ```xml
   <Project>
     <PropertyGroup>
       <KspDir>PATH_TO_YOUR_KSP_INSTALL</KspDir>
     </PropertyGroup>
   </Project>
   ```
2. Build and run unit tests:
   ```powershell
   dotnet build KSPCopilot.sln
   dotnet test KSPCopilot.sln
   ```

Building automatically deploys the compiled DLLs into `<KspDir>\GameData\KSPCopilot\`:

```text
GameData\KSPCopilot\
├── Core\
│   ├── KSPCopilot.Core.dll
│   └── KSPCopilot.Math.dll
├── VabTrafficLight\
│   └── KSPCopilot.VabTrafficLight.dll
└── PluginData\
    └── settings.cfg
```

---

## Roadmap

- [x] **Phase 0:** Monorepo solution (`net472`), xUnit test harness, and automated `KSP_Dev` deployment
- [x] **Phase 1 (MVP #1):** `KSPCopilot.Core` UI/hub foundation + `VabTrafficLight` pillar
- [ ] **Phase 2:** `KSPCopilot.AeroXRay` (VAB static drag pre-inspection + in-flight Top 3 drag X-Ray & Δv loss tracker)
- [ ] **Phase 3:** `KSPCopilot.LaunchAssist` (TWR-adaptive pitch HUD, Max Q alerts, MECO countdown)
- [ ] **Phase 4:** Heavy-modpack validation & optional `KSPI-E` engine provider adapter

