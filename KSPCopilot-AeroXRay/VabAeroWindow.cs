using System;
using System.Text;
using UnityEngine;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.Aerodynamics;

namespace KSPCopilot.AeroXRay
{
    internal sealed class VabAeroWindow : CopilotWindowBase
    {
        private static readonly string[] RankTags = { "#1", "#2", "#3" };

        private readonly Action _onToggleHighlight;
        private readonly StringBuilder _sb = new StringBuilder(128);
        private readonly string[] _topDragPercents = { string.Empty, string.Empty, string.Empty };

        private string _finsText = "Fins: 0";
        private string _tailFinsText = "Fins de cauda: 0";
        private string _mixedSurfacesText = string.Empty;
        private string _openNodesText = string.Empty;

        internal VabAeroInspectionReport Report { get; private set; }

        internal bool HighlightEnabled { get; set; }

        // Cached GUILayoutOption arrays to avoid per-frame allocations
        private static readonly GUILayoutOption[] OptW30 = { GUILayout.Width(30f) };
        private static readonly GUILayoutOption[] OptW60 = { GUILayout.Width(60f) };
        private static readonly GUILayoutOption[] OptW180 = { GUILayout.Width(180f) };

        public VabAeroWindow(Action onToggleHighlight)
            : base("vab_aero_xray", "Raio-X Aero — Editor", 660f, 120f, 320f, 100f)
        {
            _onToggleHighlight = onToggleHighlight;
            SetReport(new VabAeroInspectionReport());
            HighlightEnabled = false;
        }

        internal void SetReport(VabAeroInspectionReport report)
        {
            Report = report;
            RebuildCachedStrings(report);
            InvalidateLayout();
        }

        public void DrawEmbeddedContents()
        {
            DrawContents();
        }

        private void RebuildCachedStrings(VabAeroInspectionReport report)
        {
            if (report == null) return;

            _finsText = "Fins: " + report.FinCount;
            _tailFinsText = "Fins de cauda: " + report.TailFinCount;

            if (report.MixedControlSurfaceTitles.Count > 0)
            {
                _sb.Length = 0;
                _sb.Append("Superfícies mistas: ");
                for (int i = 0; i < report.MixedControlSurfaceTitles.Count; i++)
                {
                    if (i > 0) _sb.Append(", ");
                    _sb.Append(report.MixedControlSurfaceTitles[i]);
                }
                _mixedSurfacesText = _sb.ToString();
            }
            else
            {
                _mixedSurfacesText = string.Empty;
            }

            if (report.OpenTopNodeCount > 0)
            {
                _sb.Length = 0;
                _sb.Append("⚠ ");
                _sb.Append(report.OpenTopNodeCount);
                _sb.AppendLine(" nó(s) de pilha aberto(s) no topo — arrasto de base elevado.");
                if (report.OpenTopNodePartTitles.Count > 0)
                {
                    _sb.Append("Partes: ");
                    for (int i = 0; i < report.OpenTopNodePartTitles.Count; i++)
                    {
                        if (i > 0) _sb.Append(", ");
                        _sb.Append(report.OpenTopNodePartTitles[i]);
                    }
                }
                _openNodesText = _sb.ToString();
            }
            else
            {
                _openNodesText = string.Empty;
            }

            int count = System.Math.Min(3, report.TopDragCandidates.Count);
            for (int i = 0; i < 3; i++)
            {
                _topDragPercents[i] = i < count
                    ? report.TopDragCandidates[i].SharePercent.ToString("F1") + "%"
                    : string.Empty;
            }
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
                GUILayout.Label(_finsText, CopilotTheme.MutedLabelStyle);
                GUILayout.Label(_tailFinsText, CopilotTheme.MutedLabelStyle);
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
                        if (!string.IsNullOrEmpty(_mixedSurfacesText))
                        {
                            GUILayout.Label(_mixedSurfacesText, CopilotTheme.MutedLabelStyle);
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
            if (report.OpenTopNodeCount > 0 && !string.IsNullOrEmpty(_openNodesText))
            {
                GUILayout.BeginVertical(CopilotTheme.DangerBannerStyle);
                {
                    GUILayout.Label(_openNodesText, CopilotTheme.LabelStyle);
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
                        GUILayout.Label(RankTags[i], CopilotTheme.MutedLabelStyle, OptW30);
                        GUILayout.Label(entry.PartTitle, CopilotTheme.LabelStyle);
                        GUILayout.FlexibleSpace();
                        GUILayout.Label(_topDragPercents[i], CopilotTheme.ValueLabelStyle, OptW60);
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
                    if (GUILayout.Button(btnText, HighlightEnabled ? CopilotTheme.SelectedButtonStyle : CopilotTheme.AccentButtonStyle, OptW180))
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