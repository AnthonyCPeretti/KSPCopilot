using System;
using System.Text;
using UnityEngine;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.Aerodynamics;

namespace KSPCopilot.AeroXRay
{
    internal sealed class VabAeroWindow : CopilotWindowBase
    {
        private readonly Action _onToggleHighlight;

        internal VabAeroInspectionReport Report { get; set; }

        internal bool HighlightEnabled { get; set; }

        public VabAeroWindow(Action onToggleHighlight)
            : base("vab_aero_xray", "Raio-X Aero — Editor", 660f, 120f, 320f, 100f)
        {
            _onToggleHighlight = onToggleHighlight;
            Report = new VabAeroInspectionReport();
            HighlightEnabled = false;
        }

        protected override void DrawContents()
        {
            CopilotTheme.EnsureInitialized();

            var report = Report;
            if (report == null)
                return;

            // 1) Stability status card
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("Estabilidade Aerodinâmica", CopilotTheme.SectionHeaderStyle);

                GUIStyle statusStyle;
                string statusLabel;

                switch (report.StabilityStatus)
                {
                    case AeroStabilityStatus.Good:
                        statusStyle = CopilotTheme.BadgeGreenStyle;
                        statusLabel = "ESTÁVEL";
                        break;
                    case AeroStabilityStatus.WarningNoFins:
                        statusStyle = CopilotTheme.WarningBannerStyle;
                        statusLabel = "AVISO: SEM FINS";
                        break;
                    case AeroStabilityStatus.DangerFinsAboveCom:
                        statusStyle = CopilotTheme.DangerBannerStyle;
                        statusLabel = "PERIGO: FINS ACIMA DO COM";
                        break;
                    case AeroStabilityStatus.DangerUnstable:
                        statusStyle = CopilotTheme.DangerBannerStyle;
                        statusLabel = "PERIGO: INSTÁVEL";
                        break;
                    default:
                        statusStyle = CopilotTheme.BadgeGrayStyle;
                        statusLabel = "DESCONHECIDO";
                        break;
                }

                GUILayout.Label(statusLabel, statusStyle);

                if (!string.IsNullOrEmpty(report.StabilityHeadline))
                    GUILayout.Label(report.StabilityHeadline, CopilotTheme.LabelStyle);

                if (!string.IsNullOrEmpty(report.StabilityAdvice))
                    GUILayout.Label(report.StabilityAdvice, CopilotTheme.MutedLabelStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label($"Fins: {report.FinCount}", CopilotTheme.MutedLabelStyle);
                GUILayout.Label($"Fins de cauda: {report.TailFinCount}", CopilotTheme.MutedLabelStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // 2) Control axes card (aircraft mode with control surfaces)
            if (report.IsAircraftMode && report.ControlSurfaceCount > 0)
            {
                if (report.MixedControlSurfaceCount > 0)
                {
                    GUILayout.BeginVertical(CopilotTheme.WarningBannerStyle);
                    {
                        GUILayout.Label("Eixos de Controle (SPH)", CopilotTheme.SectionHeaderStyle);
                        GUILayout.Label(report.ControlAxesAdvice, CopilotTheme.LabelStyle);
                        if (report.MixedControlSurfaceTitles.Count > 0)
                        {
                            var sb = new StringBuilder();
                            sb.Append("Superfícies mistas: ");
                            for (int i = 0; i < report.MixedControlSurfaceTitles.Count; i++)
                            {
                                if (i > 0) sb.Append(", ");
                                sb.Append(report.MixedControlSurfaceTitles[i]);
                            }
                            GUILayout.Label(sb.ToString(), CopilotTheme.MutedLabelStyle);
                        }
                    }
                    GUILayout.EndVertical();
                }
                else
                {
                    GUILayout.BeginVertical(CopilotTheme.CardStyle);
                    {
                        GUILayout.Label("Eixos de Controle (SPH)", CopilotTheme.SectionHeaderStyle);
                        GUILayout.Label(report.ControlAxesAdvice, CopilotTheme.LabelStyle);
                    }
                    GUILayout.EndVertical();
                }
            }

            // 3) Open top stack nodes alert
            if (report.OpenTopNodeCount > 0)
            {
                GUILayout.BeginVertical(CopilotTheme.DangerBannerStyle);
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"⚠ {report.OpenTopNodeCount} nó(s) de pilha aberto(s) no topo — arrasto de base elevado.");
                    if (report.OpenTopNodePartTitles.Count > 0)
                    {
                        sb.Append("Partes: ");
                        for (int i = 0; i < report.OpenTopNodePartTitles.Count; i++)
                        {
                            if (i > 0) sb.Append(", ");
                            sb.Append(report.OpenTopNodePartTitles[i]);
                        }
                    }
                    GUILayout.Label(sb.ToString(), CopilotTheme.LabelStyle);
                }
                GUILayout.EndVertical();
            }

            // 4) Top 3 drag candidates
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                string topDragTitle = report.IsAircraftMode
                    ? "Top 3 Candidatos de Arrasto (SPH)"
                    : "Top 3 Candidatos de Arrasto (VAB)";
                GUILayout.Label(topDragTitle, CopilotTheme.SectionHeaderStyle);

                var topDrag = report.TopDragCandidates;
                int count = System.Math.Min(3, topDrag.Count);

                for (int i = 0; i < count; i++)
                {
                    var entry = topDrag[i];
                    GUILayout.BeginHorizontal();
                    {
                        GUILayout.Label($"#{i + 1}", CopilotTheme.MutedLabelStyle, GUILayout.Width(30f));
                        GUILayout.Label(entry.PartTitle, CopilotTheme.LabelStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label($"{entry.SharePercent:F1}%", CopilotTheme.ValueLabelStyle, GUILayout.Width(60f));
                    }
                    GUILayout.EndHorizontal();
                }

                if (count == 0)
                {
                    GUILayout.Label("Nenhum dado de arrasto disponível.", CopilotTheme.MutedLabelStyle);
                }

                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                {
                    GUILayout.FlexibleSpace();
                    string btnText = HighlightEnabled ? "Desativar Destaque 3D" : "Ativar Destaque 3D";
                    if (GUILayout.Button(btnText, HighlightEnabled ? CopilotTheme.SelectedButtonStyle : CopilotTheme.AccentButtonStyle, GUILayout.Width(180f)))
                    {
                        _onToggleHighlight?.Invoke();
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
    }
}