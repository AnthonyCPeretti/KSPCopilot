using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.Aerodynamics
{
    public static class VabAeroInspector
    {
        public static VabAeroInspectionReport Inspect(IList<VabAeroPartInfo> parts)
        {
            return Inspect(parts, isAircraftMode: false);
        }

        public static VabAeroInspectionReport Inspect(IList<VabAeroPartInfo> parts, bool isAircraftMode)
        {
            var report = new VabAeroInspectionReport
            {
                IsAircraftMode = isAircraftMode
            };

            if (parts == null || parts.Count == 0)
            {
                report.StabilityStatus = AeroStabilityStatus.WarningNoFins;
                report.StabilityHeadline = "Sem partes";
                report.StabilityAdvice = "Adicione partes para analisar estabilidade.";
                report.DragHeadline = "Sem dados de arrasto";
                report.DragAdvice = "Nenhuma parte exposta encontrada.";
                return report;
            }

            var exposedParts = new List<VabAeroPartInfo>();
            foreach (var p in parts)
            {
                if (p != null && !p.IsShielded)
                {
                    exposedParts.Add(p);
                }
            }

            var scoredParts = new List<KeyValuePair<VabAeroPartInfo, double>>();
            double totalExposedScore = 0.0;

            foreach (var p in exposedParts)
            {
                double score = p.FrontalAreaDragScore;
                if (p.HasOpenTopStackNode)
                {
                    score += 1.5 + p.OpenTopNodeSize * 1.2;
                }
                if (score > 0.01)
                {
                    scoredParts.Add(new KeyValuePair<VabAeroPartInfo, double>(p, score));
                    totalExposedScore += score;
                }

                if (p.HasOpenTopStackNode)
                {
                    report.OpenTopNodeCount++;
                    if (!string.IsNullOrEmpty(p.PartTitle))
                    {
                        report.OpenTopNodePartTitles.Add(p.PartTitle);
                    }
                }

                if (p.IsAeroFinOrControlSurface)
                {
                    report.FinCount++;
                    if (p.VerticalOffsetFromComMeters < 0)
                    {
                        report.TailFinCount++;
                    }
                }

                if (p.IsControlSurface)
                {
                    report.ControlSurfaceCount++;
                    int activeAxes = (p.PitchEnabled ? 1 : 0) + (p.YawEnabled ? 1 : 0) + (p.RollEnabled ? 1 : 0);
                    if (activeAxes >= 2)
                    {
                        report.MixedControlSurfaceCount++;
                        if (!string.IsNullOrEmpty(p.PartTitle) &&
                            report.MixedControlSurfaceTitles.Count < 4 &&
                            !report.MixedControlSurfaceTitles.Contains(p.PartTitle))
                        {
                            report.MixedControlSurfaceTitles.Add(p.PartTitle);
                        }
                    }
                }
            }

            if (isAircraftMode && report.ControlSurfaceCount > 0)
            {
                if (report.MixedControlSurfaceCount > 0)
                {
                    report.ControlAxesAdvice = string.Format(
                        "{0} superfície(s) com arfagem/rolagem/guinada misturados — isole cada eixo (só Roll nas asas, só Pitch nos profundores/canards, só Yaw no leme) para evitar tremor no SAS.",
                        report.MixedControlSurfaceCount);
                }
                else
                {
                    report.ControlAxesAdvice = "Eixos de controle separados (arfagem, rolagem e guinada isolados).";
                }
            }

            scoredParts.Sort((a, b) => b.Value.CompareTo(a.Value));

            int topCount = System.Math.Min(3, scoredParts.Count);
            for (int i = 0; i < topCount; i++)
            {
                var kvp = scoredParts[i];
                double sharePercent = totalExposedScore > 0.0 ? (kvp.Value / totalExposedScore) * 100.0 : 0.0;
                report.TopDragCandidates.Add(new TopDragEntry(
                    kvp.Key.PartKey,
                    kvp.Key.PartTitle ?? string.Empty,
                    kvp.Value,
                    sharePercent,
                    0.0
                ));
            }

            if (report.FinCount == 0)
            {
                report.StabilityStatus = AeroStabilityStatus.WarningNoFins;
                report.StabilityHeadline = "Sem superfícies de controle";
                report.StabilityAdvice = "Adicione asas ou lemes na traseira para garantir estabilidade direcional.";
            }
            else if (report.TailFinCount == 0)
            {
                report.StabilityStatus = AeroStabilityStatus.DangerFinsAboveCom;
                report.StabilityHeadline = "Fins acima do centro de massa";
                report.StabilityAdvice = "Mova superfícies de controle para trás do CoM; caso contrário o foguete tombará.";
            }
            else
            {
                double weightedSum = 0.0;
                double weightTotal = 0.0;
                foreach (var p in exposedParts)
                {
                    if (p.IsAeroFinOrControlSurface)
                    {
                        double w = p.FinLiftRating > 0.0 ? p.FinLiftRating : 1.0;
                        weightedSum += p.VerticalOffsetFromComMeters * w;
                        weightTotal += w;
                    }
                }
                double weightedAvgOffset = weightTotal > 0.0 ? weightedSum / weightTotal : 0.0;

                if (weightedAvgOffset > 0.0)
                {
                    report.StabilityStatus = AeroStabilityStatus.DangerUnstable;
                    report.StabilityHeadline = "Instável: centro de pressão à frente";
                    report.StabilityAdvice = "Aumente área de leme traseiro ou mova fins para trás até o CP ficar atrás do CoM.";
                }
                else
                {
                    report.StabilityStatus = AeroStabilityStatus.Good;
                    report.StabilityHeadline = "Estável";
                    report.StabilityAdvice = "Configuração aerodinamicamente estável para subida.";
                }
            }

            if (report.TopDragCandidates.Count == 0)
            {
                report.DragHeadline = "Arrasto insignificante";
                report.DragAdvice = "Nenhuma parte exposta com arrasto relevante detectada.";
            }
            else
            {
                var top = report.TopDragCandidates[0];
                report.DragHeadline = "Maior fonte de arrasto: " + (string.IsNullOrEmpty(top.PartTitle) ? "parte desconhecida" : top.PartTitle);
                report.DragAdvice = top.SharePercent >= 30.0
                    ? "Esta parte domina o arrasto. Considere fairing, nariz mais afilado ou reposicionamento."
                    : "Arrasto distribuído. Otimize carenagens e perfis frontais onde possível.";
            }

            return report;
        }
    }
}