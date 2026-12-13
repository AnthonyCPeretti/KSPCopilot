# VAB Traffic Light — Quick Visual Guide

This guide walks through how **KSPCopilot.VabTrafficLight** diagnoses launch-stage Thrust-to-Weight Ratio (TWR) in the VAB and tunes mixed **SRB + Liquid** stages in one click.

---

## 1. Reading the Traffic Light

| State | TWR Range | Meaning |
|---|---|---|
| **RED — Cannot Lift / Underpowered** | `< 1.20` | Rocket cannot lift off (`< 1.00`) or suffers severe gravity losses (`1.00 – 1.19`). Add thrust or reduce mass. |
| **YELLOW — Low TWR** | `1.20 – 1.34` | Lifts off, but climbs slowly with higher gravity losses. |
| **GREEN — Sweet Spot** | `1.35 – 1.75` | Ideal launch balance between gravity losses, aerodynamic drag, and piloting safety margin. |
| **YELLOW — High TWR** | `1.76 – 2.15` | High dynamic pressure (Max Q) and drag risk. Consider applying the Thrust Limiter suggestion. |
| **RED — Excessive Thrust** | `> 2.15` | Severe aerodynamic stress / flip risk in lower atmosphere. Apply Thrust Limiter or downsize engines. |

### Example: Low TWR (Yellow)
When only the two side SRBs are assigned to the launch stage (`2 SRB, 0 Liq`), TWR sits at **`1.27`** (`TWR BAIXO`). Since all launch-stage engines are already at `100%`, the copilot tells you thrust is below the target (`1.50` + `+5%` safety margin = `1.58`) rather than suggesting a limiter reduction.

![Yellow Low TWR in VAB](images/vab-yellow-low-twr.jpg)

---

## 2. Before: Overpowered Mixed Stage (Red — TWR 5.26)

Moving the central **Mammoth (KS-25x4)** liquid booster into the launch stage alongside the two **Kickback** SRBs (`2 SRB, 1 Liq`) pushes liftoff TWR to **`5.26`** (`EXCESSO DE EMPUXO`).

- **Mammoth liquid engine** starts at **`100%`** thrust limiter:

![Before — Mammoth at 100%, TWR 5.26](images/vab-before-mammoth.jpg)

- **Kickback SRBs** also start at **`100%`** thrust limiter:

![Before — Kickback SRB at 100%, TWR 5.26](images/vab-before-srb.jpg)

Notice the copilot's **SRB-First** recommendation at the bottom of the panel:
> **`SRBs -> 20% | Líquidos -> 34% -> TWR ~1.61`**

Because SRBs cannot be throttled in flight, the solver reduces SRBs first down to their safe floor (`20%`), and only reduces the liquid engine (`34%`) because the rocket is still heavily overpowered even with SRBs floored. All values round **up** (`Math.Ceiling`) to preserve your conservative `+5%` safety margin.

---

## 3. After: 1-Click Tuning to Sweet Spot (Green — TWR 1.61)

Clicking **`Aplicar Thrust Limiter no Estagio S3`** applies the exact limiter across all 3 engines in the launch stage (automatically propagating to symmetry counterparts):

- **Kickback SRBs** are set to **`20%`** (both sides in symmetry), and the panel immediately flips to **Green (`TWR 1.61 — PONTO DOCE`)**:

![After — Kickback SRB set to 20%, TWR 1.61 Green](images/vab-after-srb.jpg)

- **Mammoth liquid engine** is set to **`34%`**, hitting the sweet spot with conservative safety margin preserved:

![After — Mammoth set to 34%, TWR 1.61 Green](images/vab-after-mammoth.jpg)

---

## Tips for Daily Use

- **Switching Bodies & Altitudes:** Use the top quick buttons (`Kerbin`, `Mun`, `Minmus`, `Duna`, `Eve`) or `<` / `>` to inspect any loaded body (including **OPM / Kopernicus** planets). On atmospheric bodies, toggle `0 km`, `10 km`, `25 km`, or `Vac` to check how thrust changes with pressure.
- **Safety Margin (`0%`, `+5%`, `+10%`):** Keep `+5%` (default) when flying manual gravity turns so minor pitch/ascent deviations still leave comfortable climb authority.
- **Toolbar Hub:** Click the traffic-light icon in the stock toolbar to toggle modules on/off per scene. Window positions and preferences are stored safely in `GameData/KSPCopilot/PluginData/settings.cfg`.

