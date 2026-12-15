using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.LandingGear
{
    public static class GearAnalyzer
    {
        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static GearInspectionReport Analyze(GearInspectionInput input)
        {
            if (input == null || input.Units == null || input.Units.Count == 0)
            {
                return new GearInspectionReport(
                    input != null && input.IsSph,
                    0,
                    GearLayoutType.None,
                    GearSeverity.Good,
                    "Sem trem de pouso",
                    0.0,
                    0.0,
                    0.0
                );
            }

            var units = input.Units;
            int unitCount = units.Count;
            var roles = new GearRole[unitCount];

            int legCount = 0;
            for (int i = 0; i < unitCount; i++)
            {
                if (units[i].Kind == GearUnitKind.LandingLeg)
                    legCount++;
            }

            GearLayoutType layout;
            if (!input.IsSph || legCount * 2 >= unitCount)
            {
                layout = GearLayoutType.Legs;
                for (int i = 0; i < unitCount; i++)
                    roles[i] = GearRole.Leg;
            }
            else
            {
                int frontCount = 0, rearMainCount = 0, frontMainCount = 0, tailCount = 0;
                for (int i = 0; i < unitCount; i++)
                {
                    double fwd = units[i].ForwardOffsetFromComMeters;
                    if (fwd > 0.35) frontCount++;
                    else if (fwd <= 0.15) rearMainCount++;
                    if (fwd >= -0.15) frontMainCount++;
                    if (fwd < -0.35) tailCount++;
                }

                if (frontCount >= 1 && rearMainCount >= 2)
                {
                    layout = GearLayoutType.Tricycle;
                    for (int i = 0; i < unitCount; i++)
                    {
                        roles[i] = units[i].ForwardOffsetFromComMeters > 0.35 ? GearRole.Nose : GearRole.Main;
                    }
                }
                else if (tailCount >= 1 && frontMainCount >= 2)
                {
                    layout = GearLayoutType.Taildragger;
                    for (int i = 0; i < unitCount; i++)
                    {
                        roles[i] = units[i].ForwardOffsetFromComMeters < -0.35 ? GearRole.Tail : GearRole.Main;
                    }
                }
                else if (unitCount >= 2)
                {
                    double minFwd = double.MaxValue, maxFwd = double.MinValue;
                    for (int i = 0; i < unitCount; i++)
                    {
                        double fwd = units[i].ForwardOffsetFromComMeters;
                        if (fwd < minFwd) minFwd = fwd;
                        if (fwd > maxFwd) maxFwd = fwd;
                    }

                    if (maxFwd - minFwd > 0.5)
                    {
                        int frontGroupCount = 0, rearGroupCount = 0;
                        for (int i = 0; i < unitCount; i++)
                        {
                            double fwd = units[i].ForwardOffsetFromComMeters;
                            if (fwd >= maxFwd - 0.4) frontGroupCount++;
                            else if (fwd <= minFwd + 0.4) rearGroupCount++;
                        }

                        if (frontGroupCount < rearGroupCount && frontGroupCount > 0)
                        {
                            layout = GearLayoutType.Tricycle;
                            for (int i = 0; i < unitCount; i++)
                            {
                                double fwd = units[i].ForwardOffsetFromComMeters;
                                roles[i] = (fwd >= maxFwd - 0.4) ? GearRole.Nose : GearRole.Main;
                            }
                        }
                        else if (rearGroupCount < frontGroupCount && rearGroupCount > 0)
                        {
                            layout = GearLayoutType.Taildragger;
                            for (int i = 0; i < unitCount; i++)
                            {
                                double fwd = units[i].ForwardOffsetFromComMeters;
                                roles[i] = (fwd <= minFwd + 0.4) ? GearRole.Tail : GearRole.Main;
                            }
                        }
                        else
                        {
                            layout = GearLayoutType.Other;
                            for (int i = 0; i < unitCount; i++)
                                roles[i] = GearRole.Main;
                        }
                    }
                    else
                    {
                        layout = GearLayoutType.Other;
                        for (int i = 0; i < unitCount; i++)
                            roles[i] = GearRole.Main;
                    }
                }
                else
                {
                    layout = GearLayoutType.Other;
                    for (int i = 0; i < unitCount; i++)
                        roles[i] = GearRole.Main;
                }
            }
            double weightEqTons = input.VesselMassTons * (input.GravityMs2 / 9.80665);
            double totalCap = 0.0;
            for (int i = 0; i < unitCount; i++)
            {
                totalCap += units[i].MaxLoadTons > 0.0 ? units[i].MaxLoadTons : 10.0;
            }

            double staticRatio = totalCap > 0.0 ? weightEqTons / totalCap : 0.0;
            double mainRatio = staticRatio;

            int mainCount = 0, auxCount = 0;
            double mainCap = 0.0, auxCap = 0.0;
            double mainAvgFwd = 0.0, auxAvgFwd = 0.0;
            double mainAvgContactY = 0.0, auxAvgContactY = 0.0;
            int noseCount = 0, tailCount_ = 0;

            for (int i = 0; i < unitCount; i++)
            {
                if (roles[i] == GearRole.Main)
                {
                    mainCount++;
                    mainCap += units[i].MaxLoadTons > 0.0 ? units[i].MaxLoadTons : 10.0;
                    mainAvgFwd += units[i].ForwardOffsetFromComMeters;
                    mainAvgContactY += units[i].ContactHeightOffsetFromComMeters;
                }
                else if (roles[i] == GearRole.Nose || roles[i] == GearRole.Tail)
                {
                    auxCount++;
                    auxCap += units[i].MaxLoadTons > 0.0 ? units[i].MaxLoadTons : 10.0;
                    auxAvgFwd += units[i].ForwardOffsetFromComMeters;
                    auxAvgContactY += units[i].ContactHeightOffsetFromComMeters;
                    if (roles[i] == GearRole.Nose) noseCount++;
                    else tailCount_++;
                }
            }

            if (mainCount > 0)
            {
                mainAvgFwd /= mainCount;
                mainAvgContactY /= mainCount;
            }
            if (auxCount > 0)
            {
                auxAvgFwd /= auxCount;
                auxAvgContactY /= auxCount;
            }

            if ((layout == GearLayoutType.Tricycle || layout == GearLayoutType.Taildragger) && mainCount > 0 && auxCount > 0)
            {
                double dMain = System.Math.Abs(mainAvgFwd);
                double dAux = System.Math.Abs(auxAvgFwd);
                bool oppositeSides = (mainAvgFwd <= 0.0 && auxAvgFwd > 0.0) || (mainAvgFwd >= 0.0 && auxAvgFwd < 0.0);
                double mainShare = (oppositeSides && (dAux + dMain) > 0.1)
                    ? Clamp(dAux / (dAux + dMain), 0.55, 0.92)
                    : 0.85;
                mainRatio = mainCap > 0.0 ? (weightEqTons * mainShare) / mainCap : staticRatio;
            }

            double peak = System.Math.Max(staticRatio, mainRatio);

            var loadFlagged = new List<int>();
            GearSeverity loadSeverity;
            string loadSummary;
            if (peak > 0.95)
            {
                loadSeverity = GearSeverity.Danger;
                loadSummary = "Sobrecarga: " + peak.ToString("0.00") + "x da capacidade";
            }
            else if (peak > 0.65)
            {
                loadSeverity = GearSeverity.Warning;
                loadSummary = "Folga curta para pouso: " + peak.ToString("0.00") + "x da capacidade";
            }
            else
            {
                loadSeverity = GearSeverity.Good;
                loadSummary = "Carga OK: " + peak.ToString("0.00") + "x da capacidade";
            }

            if (loadSeverity != GearSeverity.Good)
            {
                for (int i = 0; i < unitCount; i++)
                {
                    if (layout == GearLayoutType.Legs || roles[i] == GearRole.Main)
                        loadFlagged.Add(units[i].PartKey);
                }
            }

            string loadAdvice = loadSeverity == GearSeverity.Danger
                ? "Suba 1 tier de trem de pouso ou adicione mais rodas principais."
                : (loadSeverity == GearSeverity.Warning ? "Pouse suave ou considere um tier maior para mais folga." : "");
            var checks = new List<GearCheckItem>();
            checks.Add(new GearCheckItem("load", "Carga e Distribuicao", loadSeverity, loadSummary, loadAdvice, loadFlagged));

            bool hasNonLegWheels = false;
            for (int i = 0; i < unitCount; i++)
            {
                if (units[i].Kind != GearUnitKind.LandingLeg)
                {
                    hasNonLegWheels = true;
                    break;
                }
            }

            var alignFlagged = new List<int>();
            double worstTilt = 0.0;
            if (hasNonLegWheels)
            {
                for (int i = 0; i < unitCount; i++)
                {
                    if (units[i].Kind != GearUnitKind.LandingLeg)
                    {
                        double tilt = System.Math.Max(System.Math.Abs(units[i].CamberDeg), System.Math.Abs(units[i].ToeDeg));
                        if (tilt > worstTilt) worstTilt = tilt;
                        if (tilt > 2.0)
                            alignFlagged.Add(units[i].PartKey);
                    }
                }
            }

            GearSeverity alignSeverity;
            string alignSummary;
            if (worstTilt > 5.0)
            {
                alignSeverity = GearSeverity.Danger;
                alignSummary = "Roda torta (" + worstTilt.ToString("0.0") + "°) — vai puxar na pista";
            }
            else if (worstTilt > 2.0)
            {
                alignSeverity = GearSeverity.Warning;
                alignSummary = "Leve desalinhamento (" + worstTilt.ToString("0.0") + "°)";
            }
            else
            {
                alignSeverity = GearSeverity.Good;
                alignSummary = "Rodas alinhadas (max " + worstTilt.ToString("0.0") + "°)";
            }
            string alignAdvice = alignSeverity != GearSeverity.Good
                ? "Use Rotacao [3] no modo Absoluto [F] para deixar a roda reta em 0°."
                : "";
            if (hasNonLegWheels)
            {
                checks.Add(new GearCheckItem("alignment", "Alinhamento (Camber/Toe)", alignSeverity, alignSummary, alignAdvice, alignFlagged));
            }
            var comFlagged = new List<int>();
            GearSeverity comSeverity;
            string comSummary;
            if (input.IsSph && (layout == GearLayoutType.Tricycle || layout == GearLayoutType.Taildragger) && mainCount > 0)
            {
                if (layout == GearLayoutType.Tricycle)
                {
                    if (mainAvgFwd > 0.05)
                    {
                        comSeverity = GearSeverity.Danger;
                        comSummary = "Principais a frente do CoM — aviao senta de cauda";
                        for (int i = 0; i < unitCount; i++)
                            if (roles[i] == GearRole.Main) comFlagged.Add(units[i].PartKey);
                    }
                    else if (mainAvgFwd < -System.Math.Max(2.5, input.VesselLengthMeters * 0.22))
                    {
                        comSeverity = GearSeverity.Warning;
                        comSummary = "Principais longe atras do CoM — dificil levantar o nariz";
                        for (int i = 0; i < unitCount; i++)
                            if (roles[i] == GearRole.Main) comFlagged.Add(units[i].PartKey);
                    }
                    else
                    {
                        comSeverity = GearSeverity.Good;
                        comSummary = "Principais logo atras do CoM";
                    }
                }
                else
                {
                    if (mainAvgFwd < -0.05)
                    {
                        comSeverity = GearSeverity.Danger;
                        comSummary = "Principais atras do CoM — risco de capotar de nariz";
                        for (int i = 0; i < unitCount; i++)
                            if (roles[i] == GearRole.Main) comFlagged.Add(units[i].PartKey);
                    }
                    else
                    {
                        comSeverity = GearSeverity.Good;
                        comSummary = "Principais a frente do CoM";
                    }
                }
            }
            else
            {
                comSeverity = GearSeverity.Good;
                comSummary = "N/A";
            }
            string comAdvice = "";
            if (comSeverity == GearSeverity.Danger && layout == GearLayoutType.Tricycle)
                comAdvice = "Use Mover [2] para puxar as rodas principais logo atras da esfera amarela (CoM).";
            else if (comSeverity == GearSeverity.Warning && layout == GearLayoutType.Tricycle)
                comAdvice = "Aproxime as rodas principais para mais perto atras do CoM para ganhar alavanca.";
            else if (comSeverity == GearSeverity.Danger && layout == GearLayoutType.Taildragger)
                comAdvice = "Mova as rodas principais para a frente da esfera amarela (CoM).";

            if (input.IsSph && (layout == GearLayoutType.Tricycle || layout == GearLayoutType.Taildragger) && mainCount > 0)
            {
                checks.Add(new GearCheckItem("com", "Posicao vs CoM", comSeverity, comSummary, comAdvice, comFlagged));
            }

            var pitchFlagged = new List<int>();
            GearSeverity pitchSeverity;
            string pitchSummary;
            double runwayPitchDeg = 0.0;
            if (input.IsSph && noseCount > 0 && mainCount > 0)
            {
                double dx = auxAvgFwd - mainAvgFwd;
                if (dx > 0.2)
                {
                    runwayPitchDeg = System.Math.Atan2(mainAvgContactY - auxAvgContactY, dx) * (180.0 / System.Math.PI);
                    if (runwayPitchDeg < -1.0)
                    {
                        pitchSeverity = GearSeverity.Danger;
                        pitchSummary = "Nariz baixo na pista — gera downforce e puxa pro lado";
                        for (int i = 0; i < unitCount; i++)
                            if (roles[i] == GearRole.Nose) pitchFlagged.Add(units[i].PartKey);
                    }
                    else if (runwayPitchDeg < -0.2 || runwayPitchDeg > 6.0)
                    {
                        pitchSeverity = GearSeverity.Warning;
                        pitchSummary = "Nivelamento fora do ideal (" + runwayPitchDeg.ToString("0.0") + "°)";
                        for (int i = 0; i < unitCount; i++)
                            if (roles[i] == GearRole.Nose) pitchFlagged.Add(units[i].PartKey);
                    }
                    else
                    {
                        pitchSeverity = GearSeverity.Good;
                        pitchSummary = "Nivelado / leve nariz alto (" + runwayPitchDeg.ToString("0.0") + "°)";
                    }
                }
                else
                {
                    pitchSeverity = GearSeverity.Good;
                    pitchSummary = "Nivelado / leve nariz alto";
                }
            }
            else
            {
                pitchSeverity = GearSeverity.Good;
                pitchSummary = "N/A";
            }
            string pitchAdvice = "";
            if (pitchSeverity != GearSeverity.Good)
            {
                pitchAdvice = runwayPitchDeg < 0.0
                    ? "Use Mover [2] para descer a roda do nariz ou subir as traseiras ate 0° a +2°."
                    : "Use Mover [2] para subir a roda do nariz ou descer as traseiras ate 0° a +3°.";
            }

            if (input.IsSph && noseCount > 0 && mainCount > 0)
            {
                checks.Add(new GearCheckItem("pitch", "Nivelamento na Pista", pitchSeverity, pitchSummary, pitchAdvice, pitchFlagged));
            }

            var tailstrikeFlagged = new List<int>();
            GearSeverity tailstrikeSeverity;
            string tailstrikeSummary;
            double tailstrikeMarginDeg = double.NaN;
            if (input.IsSph && mainCount > 0 && !double.IsNaN(input.LowestAftPartYBelowComMeters) && !double.IsNaN(input.LowestAftPartForwardOffsetMeters))
            {
                double aftDist = mainAvgFwd - input.LowestAftPartForwardOffsetMeters;
                if (aftDist > 0.3)
                {
                    tailstrikeMarginDeg = System.Math.Atan2(input.LowestAftPartYBelowComMeters - mainAvgContactY, aftDist) * (180.0 / System.Math.PI);
                    if (tailstrikeMarginDeg < 6.0)
                    {
                        tailstrikeSeverity = GearSeverity.Danger;
                        tailstrikeSummary = "Risco alto de tailstrike — bocal raspa ao decolar (" + tailstrikeMarginDeg.ToString("0.0") + "°)";
                    }
                    else if (tailstrikeMarginDeg < 10.0)
                    {
                        tailstrikeSeverity = GearSeverity.Warning;
                        tailstrikeSummary = "Margem curta de rotacao (" + tailstrikeMarginDeg.ToString("0.0") + "°)";
                    }
                    else
                    {
                        tailstrikeSeverity = GearSeverity.Good;
                        tailstrikeSummary = "Margem de rotacao OK (" + tailstrikeMarginDeg.ToString("0.0") + "°)";
                    }
                }
                else
                {
                    tailstrikeSeverity = GearSeverity.Good;
                    tailstrikeSummary = "Aft part nao e critico para tailstrike";
                }
            }
            else
            {
                tailstrikeSeverity = GearSeverity.Good;
                tailstrikeSummary = "N/A";
            }
            string tailAdvice = tailstrikeSeverity != GearSeverity.Good
                ? "Desca um pouco as rodas principais ou recue-as mais perto da cauda (meta >= 10°)."
                : "";
            if (!double.IsNaN(tailstrikeMarginDeg))
            {
                checks.Add(new GearCheckItem("tailstrike", "Margem de Tailstrike", tailstrikeSeverity, tailstrikeSummary, tailAdvice, tailstrikeFlagged));
            }

            var trackFlagged = new List<int>();
            GearSeverity trackSeverity;
            string trackSummary;
            double tipOverAngleDeg = double.NaN;
            if (input.IsSph && mainCount >= 2)
            {
                double minMainLat = double.MaxValue, maxMainLat = double.MinValue;
                for (int i = 0; i < unitCount; i++)
                {
                    if (roles[i] == GearRole.Main)
                    {
                        double lat = units[i].LateralOffsetFromComMeters;
                        if (lat < minMainLat) minMainLat = lat;
                        if (lat > maxMainLat) maxMainLat = lat;
                    }
                }
                double halfTrack = (maxMainLat - minMainLat) * 0.5;
                double h = System.Math.Max(0.2, -mainAvgContactY);
                tipOverAngleDeg = System.Math.Atan2(halfTrack, h) * (180.0 / System.Math.PI);
                if (tipOverAngleDeg < 25.0)
                    trackSeverity = GearSeverity.Danger;
                else if (tipOverAngleDeg < 35.0)
                    trackSeverity = GearSeverity.Warning;
                else
                    trackSeverity = GearSeverity.Good;

                if (trackSeverity != GearSeverity.Good)
                {
                    for (int i = 0; i < unitCount; i++)
                        if (roles[i] == GearRole.Main) trackFlagged.Add(units[i].PartKey);
                }

                trackSummary = "Bitola: angulo de tombamento " + tipOverAngleDeg.ToString("0.0") + "°";
            }
            else if (!input.IsSph && layout == GearLayoutType.Legs && legCount >= 2)
            {
                double sumRadius = 0.0;
                double avgLegContactY = 0.0;
                int legCounter = 0;
                for (int i = 0; i < unitCount; i++)
                {
                    if (roles[i] == GearRole.Leg)
                    {
                        double fwd = units[i].ForwardOffsetFromComMeters;
                        double lat = units[i].LateralOffsetFromComMeters;
                        sumRadius += System.Math.Sqrt(fwd * fwd + lat * lat);
                        avgLegContactY += units[i].ContactHeightOffsetFromComMeters;
                        legCounter++;
                    }
                }
                double avgRadius = legCounter > 0 ? sumRadius / legCounter : 0.0;
                avgLegContactY = legCounter > 0 ? avgLegContactY / legCounter : 0.0;
                double h = System.Math.Max(0.2, -avgLegContactY);
                tipOverAngleDeg = System.Math.Atan2(avgRadius, h) * (180.0 / System.Math.PI);
                if (tipOverAngleDeg < 18.0)
                    trackSeverity = GearSeverity.Danger;
                else if (tipOverAngleDeg < 28.0)
                    trackSeverity = GearSeverity.Warning;
                else
                    trackSeverity = GearSeverity.Good;

                if (trackSeverity != GearSeverity.Good)
                {
                    for (int i = 0; i < unitCount; i++)
                        if (roles[i] == GearRole.Leg) trackFlagged.Add(units[i].PartKey);
                }

                trackSummary = "Bitola pernas: angulo de tombamento " + tipOverAngleDeg.ToString("0.0") + "°";
            }
            else
            {
                trackSeverity = GearSeverity.Good;
                trackSummary = "N/A";
            }
            string trackAdvice = "";
            if (trackSeverity != GearSeverity.Good)
            {
                trackAdvice = input.IsSph
                    ? "Afaste um pouco as rodas principais para fora (meta >= 35°)."
                    : "Monte as pernas mais abertas ou baixe o CoM (meta >= 28°).";
            }

            if (!double.IsNaN(tipOverAngleDeg))
            {
                checks.Add(new GearCheckItem("track", "Bitola / Estabilidade", trackSeverity, trackSummary, trackAdvice, trackFlagged));
            }
            var controlsFlagged = new List<int>();
            var suggestedFixes = new List<GearFixAction>();
            bool hasMainSteeringDanger = false;
            if (input.IsSph && hasNonLegWheels)
            {
                for (int i = 0; i < unitCount; i++)
                {
                    if (units[i].Kind == GearUnitKind.LandingLeg) continue;

                    bool needSteerChange = false;
                    bool targetSteering = false;
                    bool needBrakeChange = false;
                    double targetBrake = 0.0;

                    if (roles[i] == GearRole.Main && units[i].HasSteering && units[i].SteeringEnabled)
                    {
                        needSteerChange = true;
                        targetSteering = false;
                        hasMainSteeringDanger = true;
                    }
                    else if ((roles[i] == GearRole.Nose || roles[i] == GearRole.Tail) && units[i].HasSteering && !units[i].SteeringEnabled)
                    {
                        needSteerChange = true;
                        targetSteering = true;
                    }

                    if (roles[i] == GearRole.Nose && units[i].HasBrakes && units[i].BrakePercent > 55.0)
                    {
                        needBrakeChange = true;
                        targetBrake = 30.0;
                    }
                    else if (roles[i] == GearRole.Main && units[i].HasBrakes && units[i].BrakePercent < 70.0)
                    {
                        needBrakeChange = true;
                        targetBrake = 100.0;
                    }

                    if (needSteerChange || needBrakeChange)
                    {
                        suggestedFixes.Add(new GearFixAction(
                            units[i].PartKey,
                            roles[i],
                            needSteerChange,
                            targetSteering,
                            needBrakeChange,
                            targetBrake
                        ));
                        controlsFlagged.Add(units[i].PartKey);
                    }
                }
            }

            GearSeverity controlsSeverity;
            string controlsSummary;
            if (hasMainSteeringDanger)
            {
                controlsSeverity = GearSeverity.Danger;
                controlsSummary = "Direcao ligada nas principais — risco de piao";
            }
            else if (suggestedFixes.Count > 0)
            {
                controlsSeverity = GearSeverity.Warning;
                controlsSummary = "Ajuste recomendado de direcao/freios";
            }
            else
            {
                controlsSeverity = GearSeverity.Good;
                controlsSummary = "Direcao e freios corretos";
            }
            string ctrlAdvice = controlsSeverity != GearSeverity.Good
                ? "Clique em 'Corrigir Direcao/Freios' abaixo para ajustar automaticamente."
                : "";
            if (input.IsSph && hasNonLegWheels)
            {
                checks.Add(new GearCheckItem("controls", "Direcao e Freios", controlsSeverity, controlsSummary, ctrlAdvice, controlsFlagged));
            }

            var legClearanceFlagged = new List<int>();
            GearSeverity legClearanceSeverity;
            string legClearanceSummary;
            if (!input.IsSph && layout == GearLayoutType.Legs && !double.IsNaN(input.LowestEngineYBelowComMeters))
            {
                double avgLegContactY = 0.0;
                int legCounter = 0;
                for (int i = 0; i < unitCount; i++)
                {
                    if (roles[i] == GearRole.Leg)
                    {
                        avgLegContactY += units[i].ContactHeightOffsetFromComMeters;
                        legCounter++;
                    }
                }
                avgLegContactY = legCounter > 0 ? avgLegContactY / legCounter : 0.0;
                double clearance = input.LowestEngineYBelowComMeters - avgLegContactY;
                if (clearance < 0.05)
                {
                    legClearanceSeverity = GearSeverity.Danger;
                    legClearanceSummary = "Motor abaixo das pernas — vai bater no pouso! (" + clearance.ToString("0.00") + "m)";
                }
                else if (clearance < 0.25)
                {
                    legClearanceSeverity = GearSeverity.Warning;
                    legClearanceSummary = "Folga justa entre pernas e motor (" + clearance.ToString("0.00") + "m)";
                }
                else
                {
                    legClearanceSeverity = GearSeverity.Good;
                    legClearanceSummary = "Clearance OK (" + clearance.ToString("0.00") + "m)";
                }
                if (legClearanceSeverity != GearSeverity.Good)
                {
                    for (int i = 0; i < unitCount; i++)
                        if (roles[i] == GearRole.Leg) legClearanceFlagged.Add(units[i].PartKey);
                }
            }
            else
            {
                legClearanceSeverity = GearSeverity.Good;
                legClearanceSummary = "N/A";
            }
            string clearAdvice = legClearanceSeverity != GearSeverity.Good
                ? "Desca as pernas de pouso com Mover [2] para ficarem abaixo do bocal do motor."
                : "";
            if (!input.IsSph && layout == GearLayoutType.Legs && !double.IsNaN(input.LowestEngineYBelowComMeters))
            {
                checks.Add(new GearCheckItem("leg_clearance", "Clearance do Motor", legClearanceSeverity, legClearanceSummary, clearAdvice, legClearanceFlagged));
            }

            int dangerCount = 0, warningCount = 0;
            var allFlagged = new HashSet<int>();
            foreach (var check in checks)
            {
                if (check.Severity == GearSeverity.Danger) dangerCount++;
                else if (check.Severity == GearSeverity.Warning) warningCount++;
                foreach (var key in check.FlaggedPartKeys)
                    allFlagged.Add(key);
            }

            GearSeverity overallSeverity;
            if (dangerCount > 0) overallSeverity = GearSeverity.Danger;
            else if (warningCount > 0) overallSeverity = GearSeverity.Warning;
            else overallSeverity = GearSeverity.Good;

            string headline;
            if (overallSeverity == GearSeverity.Good)
                headline = "OK — Pronto para pista/pouso";
            else if (overallSeverity == GearSeverity.Warning)
                headline = warningCount + " aviso(s) no trem de pouso";
            else
                headline = dangerCount + " problema(s) critico(s) no trem";

            var flaggedList = new List<int>(allFlagged);

            return new GearInspectionReport(
                input.IsSph,
                unitCount,
                layout,
                overallSeverity,
                headline,
                staticRatio,
                mainRatio,
                runwayPitchDeg,
                tailstrikeMarginDeg,
                tipOverAngleDeg,
                dangerCount,
                warningCount,
                checks,
                suggestedFixes,
                flaggedList
            );
        }
    }
}