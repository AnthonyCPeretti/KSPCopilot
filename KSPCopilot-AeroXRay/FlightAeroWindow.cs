using System;
using UnityEngine;
using KSPCopilot.Core.Flight;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.Aerodynamics;

namespace KSPCopilot.AeroXRay
{
    internal sealed class FlightAeroWindow : CopilotWindowBase
    {
        private readonly Action _onToggleHighlight;
        private readonly Action _onResetAscent;

        public FlightTelemetryService Telemetry { get; set; }
        public bool HighlightEnabled { get; set; }

        public FlightAeroWindow(Action onToggleHighlight, Action onResetAscent)
            : base("flight_aero_xray", "Raio-X Aerodinâmico", 40f, 120f, 326f, 100f)
        {
            _onToggleHighlight = onToggleHighlight;
            _onResetAscent = onResetAscent;
        }

        protected override void DrawContents()
        {
            if (Telemetry == null)
            {
                GUILayout.Label("Telemetria indisponível", CopilotTheme.MutedLabelStyle);
                return;
            }

            CopilotTheme.EnsureInitialized();

            DrawLiveDragSummary();
            GUILayout.Space(6);
            DrawTopDragVillains();
            GUILayout.Space(6);
            DrawDvLossCard();
            GUILayout.Space(6);

            if (Telemetry.ReportCard != null)
            {
                DrawReportCard();
            }
        }

        private void DrawLiveDragSummary()
        {
            GUILayout.BeginHorizontal(CopilotTheme.CardStyle);
            {
                GUILayout.BeginVertical();
                {
                    GUILayout.Label("ARRASTO AO VIVO", CopilotTheme.SectionHeaderStyle);

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Arrast. Total:", CopilotTheme.LabelStyle, GUILayout.Width(90));
                    GUILayout.Label($"{Telemetry.TotalDragKN:F2} kN", CopilotTheme.ValueLabelStyle, GUILayout.Width(80));
                    GUILayout.Label("Press. Din.:", CopilotTheme.LabelStyle, GUILayout.Width(70));
                    GUILayout.Label($"{Telemetry.DynamicPressureKpa:F2} kPa", CopilotTheme.ValueLabelStyle, GUILayout.Width(80));
                    GUILayout.Label("AoA:", CopilotTheme.LabelStyle, GUILayout.Width(30));
                    GUILayout.Label($"{Telemetry.AoaDeg:F1}°", CopilotTheme.ValueLabelStyle, GUILayout.Width(50));
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();

                GUILayout.BeginVertical(GUILayout.Width(100));
                {
                    var highlightLabel = $"Highlight 3D [Alt+P]: {(HighlightEnabled ? "ON" : "OFF")}";
                    var highlightStyle = HighlightEnabled ? CopilotTheme.AccentButtonStyle : CopilotTheme.ButtonStyle;
                    if (GUILayout.Button(highlightLabel, highlightStyle))
                    {
                        _onToggleHighlight?.Invoke();
                    }

                    if (GUILayout.Button("Reset Subida", CopilotTheme.ButtonStyle))
                    {
                        _onResetAscent?.Invoke();
                    }
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTopDragVillains()
        {
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("TOP 3 VILÕES DE ARRASTO", CopilotTheme.SectionHeaderStyle);

                for (int i = 0; i < 3; i++)
                {
                    var entry = Telemetry.GetTopDrag(i);
                    if (entry == null || entry.DragKN <= 0.001)
                    {
                        GUILayout.Label($"#{i + 1} — (sem dados)", CopilotTheme.MutedLabelStyle);
                        continue;
                    }

                    var badgeStyle = i == 0 ? CopilotTheme.BadgeRedStyle
                        : i == 1 ? CopilotTheme.BadgeYellowStyle
                        : CopilotTheme.BadgeGrayStyle;

                    GUILayout.BeginHorizontal();
                    {
                        GUILayout.Label($"#{i + 1}", badgeStyle, GUILayout.Width(30));
                        GUILayout.Label(entry.PartTitle, CopilotTheme.LabelStyle, GUILayout.Width(150));
                        GUILayout.Label($"{entry.DragKN:F2} kN", CopilotTheme.ValueLabelStyle, GUILayout.Width(70));
                        GUILayout.Label($"({entry.SharePercent:F1}%)", CopilotTheme.MutedLabelStyle, GUILayout.Width(50));
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawDvLossCard()
        {
            var state = Telemetry.LossState;

            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("PERDAS DE ΔV (m/s)", CopilotTheme.SectionHeaderStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Gravidade:", CopilotTheme.LabelStyle, GUILayout.Width(75));
                GUILayout.Label($"{state.GravityLossMs:F1}", CopilotTheme.ValueLabelStyle, GUILayout.Width(60));
                GUILayout.Label("Arrasto:", CopilotTheme.LabelStyle, GUILayout.Width(55));
                GUILayout.Label($"{state.DragLossMs:F1}", CopilotTheme.ValueLabelStyle, GUILayout.Width(60));
                GUILayout.Label("Direção:", CopilotTheme.LabelStyle, GUILayout.Width(50));
                GUILayout.Label($"{state.SteeringLossMs:F1}", CopilotTheme.ValueLabelStyle, GUILayout.Width(60));
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Total:", CopilotTheme.LabelStyle, GUILayout.Width(45));
                GUILayout.Label($"{state.TotalLossMs:F1}", CopilotTheme.BigMetricStyle, GUILayout.Width(100));
                GUILayout.Label("Q máx:", CopilotTheme.LabelStyle, GUILayout.Width(45));
                GUILayout.Label($"{state.PeakDynamicPressureKpa:F1} kPa", CopilotTheme.ValueLabelStyle, GUILayout.Width(90));
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawReportCard()
        {
            var card = Telemetry.ReportCard;

            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("BOLETIM PÓS-ASCENSÃO (CONGELADO)", CopilotTheme.SectionHeaderStyle);

                GUILayout.Label(card.Diagnosis, CopilotTheme.LabelStyle);

                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Maior vilão:", CopilotTheme.MutedLabelStyle, GUILayout.Width(76));
                GUILayout.Label(card.TopCumulativePartTitle, CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Impulso arrasto:", CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{card.TopCumulativeImpulseKNs:F1} kN·s  |  Q máx: {card.PeakDynamicPressureKpa:F1} kPa", CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label($"Grav: {card.GravityLossMs:F1}", CopilotTheme.LabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"Arr: {card.DragLossMs:F1}", CopilotTheme.LabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"Dir: {card.SteeringLossMs:F1} m/s", CopilotTheme.LabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Perda total:", CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{card.TotalLossMs:F1} m/s", CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
    }
}