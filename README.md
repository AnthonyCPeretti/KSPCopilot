# KSP Copilot

A modular diagnostic mod suite for **Kerbal Space Program 1 (1.12.x)** built with **C# (.NET Framework 4.7.2 / Unity IMGUI)**.

KSP Copilot reads live craft and flight telemetry and turns it into direct engineering checks for the VAB, SPH, and flight scenes, without taking over throttle or SAS in flight and without duplicating full spreadsheet mods like KER or MechJeb2.

---

## Design Principles

- **Advisory in flight, optional 1-click fixes in the editor:** Flight modules never touch throttle or SAS. Editor modules offer on-demand 1-click fixes for Thrust Limiters (SRB-first) and landing gear steering/brakes.
- **Scene-isolated modules:** A small shared core (`KSPCopilot.Core`) registers independent satellite DLLs loaded only where needed (`EditorAny` or `Flight`).
- **Low-overhead, zero-GC hot loops:** Editor checks run on ship-change events. Flight modules share a single throttled vessel pass in `FlightTelemetryService` with pre-allocated buffers.
- **Zero external dependencies:** Uses stock `ApplicationLauncher`, native `InputLockManager` click-through locking (blocking editor gizmos and part clicks on hover), and a dedicated dark IMGUI theme compatible with stock UI and **ZTheme**.
- **ModuleManager-safe config:** Settings and window positions live in `GameData/KSPCopilot/PluginData/settings.cfg`, which ModuleManager skips during cache checks.
- **Hidden on load screens and F2:** All windows default to `OFF` on scene start and hide during scene transitions (`LOADING` / `LOADINGBUFFER`) and `F2` HUD toggle.

---

## Modules

| Module | Scene | Status | Summary |
|---|---|---|---|
| **KSPCopilot.Core** | `Editor` / `Flight` | Implemented (v0.2.0) | Anchored toolbar hub, dark IMGUI theme, click-through input lock, `PluginData` persistence, `IEngineProvider`, `FlightTelemetryService`, and `PartHighlightService`. |
| **KSPCopilot.Math** | Pure C# | Implemented (v0.2.0) | Unity-free math library for propulsion, aerodynamics, and landing gear, covered by 29 xUnit tests. |
| **KSPCopilot.VabTrafficLight** | `EditorAny` | Implemented | VAB (Rocket) and SPH (Aircraft) TWR traffic light, dynamic celestial bodies and altitude presets, burn-time and gimbal validator, SRB-first Thrust Limiter solver, `LaunchClamp` mass exclusion, and upper-stage vacuum TWR badge. |
| **KSPCopilot.AeroXRay** | `EditorAny` / `Flight` | Implemented | VAB/SPH static aero pre-inspection (open frontal nodes, `DragCubes` top 3, CoM/fin stability, SPH control-axes validator) plus in-flight Top 3 drag villains, `Alt+P` 3D highlight, Gravity/Drag/Steering Δv loss tracking, and a frozen post-ascent report card. |
| **KSPCopilot.GearCheck** | `EditorAny` | Implemented | SPH landing gear and VAB landing leg inspector: load capacity and weight distribution, camber/toe alignment, CoM lever check, runway pitch (`groundHeightOffset`), tailstrike margin, track/tip-over angle, VAB engine clearance, 3D highlight, and 1-click steering/brakes fix. |
| **KSPCopilot.LaunchAssist** | `Flight` | Planned (Phase 3) | Advisory ascent HUD with a TWR-adaptive pitch curve, Max Q and AoA warnings, configurable Apoapsis target with residual-drag margin, and MECO `[X]` countdown. |
| **KSPCopilot.RoutePlanner** | `EditorAny` / `Flight` | Planned (Phase 4) | Multi-leg mission planner (surface, arbitrary orbits such as 80 km or 300 km, orbital stations, landing, and return) with vis-viva Hohmann Δv budgets and per-leg local TWR checks. |

---

## Highlights & Screenshots

### 1. VAB/SPH Engineering Traffic Light (`VabTrafficLight`)

Evaluates the active launch stage on any loaded celestial body (`FlightGlobals.Bodies`) at `0 km (ASL)`, `10 km`, `25 km`, or `Vacuum`. Auto-detects VAB (Rocket) vs. SPH (Aircraft), adjusts labels by altitude, validates SRB vs. liquid burn times (`t_SRB <= t_Liq`) and post-burnout gimbal/TWR, ignores `LaunchClamp` mass, and flags weak upper stages (`< 0.70` vacuum TWR).

| Before: Overpowered (`TWR 5.26`, Red) | After: 1-Click SRB-First Applied (`TWR 1.61`, Green) |
|---|---|
| ![Before tuning](docs/images/vab-before-mammoth.jpg) | ![After tuning](docs/images/vab-after-srb.jpg) |

See the step-by-step walkthrough in [docs/VAB_TRAFFIC_LIGHT_GUIDE.md](docs/VAB_TRAFFIC_LIGHT_GUIDE.md).

### 2. Aerodynamic X-Ray (`AeroXRay`)

In the editor, checks vertical (`+Y`, VAB) or horizontal (`+Z`, SPH) stability, open frontal stack nodes, `DragCubes` frontal candidates, and SPH `ModuleControlSurface` axis separation (pitch, roll, yaw). In flight, tracks live Top 3 drag parts with a 3D highlight (`Alt+P`), integrates Gravity/Drag/Steering Δv losses in `FixedUpdate`, and freezes a post-ascent report card at atmosphere exit or orbit.

![In-flight AeroXRay with 3D highlight](docs/images/flight-aero-xray-highlight.jpg)

### 3. Landing Gear & Leg Inspector (`GearCheck`)

Reads `ModuleWheelBase`, `ModuleWheelSuspension.maximumLoad`, `ModuleWheelDamage`, `ModuleWheelSteering`, and `ModuleWheelBrakes` directly from live parts in both SPH and VAB. Flags overloaded main gear, misaligned wheels (camber/toe), nose-low runway pitch, tailstrike risk, narrow wheelbases, and VAB engines hanging below extended landing legs. Includes 3D highlighting and a 1-click fix that turns off main-gear steering and balances nose vs. main brake strength across symmetry counterparts.

---

## Mod Compatibility

Tested on stock KSP 1.12.x (`KSP_Dev`) and structured to run alongside heavy modpacks:

- **TweakScale / B9PartSwitch / InterstellarFuelSwitch:** Reads mass, thrust, and wheel limits from live part instances rather than prefabs.
- **Outer Planets Mod (OPM) / Kopernicus:** Reads `FlightGlobals.Bodies`, surface gravity, and atmosphere curves dynamically.
- **ZTheme:** Dedicated dark IMGUI theme avoids conflicts with custom UI skins.
- **ModuleManager:** All runtime files stay inside `PluginData/`.
- **KSP Interstellar Extended (KSPI-E):** Core exposes `IEngineProvider` so a reflection adapter can be added without modifying the propulsion math or UI.

---

## Building from Source

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/) (SDK-style projects reference `Microsoft.NETFramework.ReferenceAssemblies.net472`, so the legacy .NET 4.7.2 Developer Pack is not required)
- A local Kerbal Space Program 1.12.x installation (a clean copy such as `KSP_Dev` works best for development)

### Setup & Build
1. Copy `Directory.Build.props.user.example` to `Directory.Build.props.user` (gitignored) and set `<KspDir>` to your KSP folder:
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

Building deploys the compiled DLLs into `<KspDir>\GameData\KSPCopilot\`. The core lives in `000_Core\` so KSP's alphabetical `AssemblyLoader` loads it before satellite modules (enforced via `KSPAssembly` / `KSPAssemblyDependency`):

```text
GameData\KSPCopilot\
├── 000_Core\
│   ├── KSPCopilot.Core.dll
│   └── KSPCopilot.Math.dll
├── VabTrafficLight\
│   └── KSPCopilot.VabTrafficLight.dll
├── AeroXRay\
│   └── KSPCopilot.AeroXRay.dll
├── GearCheck\
│   └── KSPCopilot.GearCheck.dll
└── PluginData\
    └── settings.cfg
```

---

## Roadmap

- [x] **Phase 0:** Monorepo solution (`net472`), xUnit test harness, and automated `KSP_Dev` deployment
- [x] **Phase 1 (MVP #1):** `KSPCopilot.Core` hub + `KSPCopilot.VabTrafficLight` (TWR traffic light, SRB-first solver, burn-time/gimbal validator, `LaunchClamp` filter)
- [x] **Phase 2:** `KSPCopilot.AeroXRay` (VAB/SPH static pre-inspection, live Top 3 drag X-Ray + `Alt+P` 3D highlight, Δv loss tracker, post-ascent report card)
- [x] **Phase 2.5:** Full SPH aircraft support (horizontal `+Z` axis, aircraft TWR mode, control-axes validator) + `KSPCopilot.GearCheck` (landing gear & VAB leg inspector with 1-click steering/brakes fix)
- [ ] **Phase 3:** `KSPCopilot.LaunchAssist` (TWR-adaptive pitch HUD, Max Q alerts, MECO `[X]` countdown)
- [ ] **Phase 4:** `KSPCopilot.RoutePlanner` (multi-leg vis-viva Hohmann Δv & local TWR mission planner)
- [ ] **Phase 5:** Profiling, heavy-modpack homologation (`hmg`), optional `KSPI-E` engine adapter, and EN/PT-BR UI localization
