using System;
using UnityEngine;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.LandingGear;

namespace KSPCopilot.GearCheck
{
    internal sealed class GearCheckWindow : CopilotWindowBase
    {
        private readonly Action _onApplyFixes;
        private readonly Action _onToggleHighlight;
        private readonly Action<string> _onSelectBody;
        private readonly Action<int> _onCycleBody;

        private static readonly string[] QuickBodyNames = { "Kerbin", "Mun", "Minmus", "Duna", "Eve" };

        // Strings cacheadas por evento (zero alocacao em OnGUI)
        private string _layoutLineText = string.Empty;
        private string _bodyInfoText = "Kerbin";
        private string _totalLoadText = string.Empty;
        private string _mainLoadText = string.Empty;
        private string _runwayPitchText = string.Empty;
        private string _tailstrikeText = string.Empty;
        private string _tipOverText = string.Empty;

        internal GearInspectionReport Report { get; private set; }
        internal CelestialBody SelectedBody { get; set; }
        internal bool HighlightEnabled { get; set; }
        internal string LastActionFeedback { get; private set; }

        // Cached GUILayoutOption arrays to avoid per-frame allocations
        private static readonly GUILayoutOption[] OptW60 = { GUILayout.Width(60f) };
        private static readonly GUILayoutOption[] OptW28 = { GUILayout.Width(28f) };
        private static readonly GUILayoutOption[] OptW160 = { GUILayout.Width(160f) };

        internal void SetState(GearInspectionReport report, CelestialBody body, bool highlightEnabled)
        {
            Report = report;
            SelectedBody = body;
            HighlightEnabled = highlightEnabled;
            RebuildCachedStrings();
            InvalidateLayout();
        }

        internal void SetFeedback(string feedback)
        {
            if (string.Equals(LastActionFeedback, feedback, StringComparison.Ordinal)) return;
            LastActionFeedback = feedback;
            InvalidateLayout();
        }

        private void RebuildCachedStrings()
        {
            _bodyInfoText = SelectedBody != null
                ? string.Format("{0}  ({1:F2}g)", SelectedBody.bodyName, SelectedBody.GeeASL)
                : "Kerbin";

            GearInspectionReport report = Report;
            if (report == null) return;

            _layoutLineText = string.Format("Layout: {0}  |  Unidades: {1}", GetLayoutName(report.Layout), report.UnitCount);
            _totalLoadText = string.Format("Carga Total: {0:F0}%", report.StaticLoadRatio * 100.0);
            _mainLoadText = report.MainGroupLoadRatio > 0.0
                ? string.Format("Principais: {0:F0}%", report.MainGroupLoadRatio * 100.0)
                : string.Empty;
            _runwayPitchText = report.IsSph
                ? string.Format("Pitch Pista: {0:+0.0;-0.0;0.0}°", report.RunwayPitchDeg)
                : string.Empty;
            _tailstrikeText = (report.IsSph && !double.IsNaN(report.TailstrikeMarginDeg))
                ? string.Format("Tailstrike: {0:F1}°", report.TailstrikeMarginDeg)
                : string.Empty;
            _tipOverText = !double.IsNaN(report.TipOverAngleDeg)
                ? string.Format("Angulo Lateral: {0:F0}°", report.TipOverAngleDeg)
                : string.Empty;
        }

        public GearCheckWindow(
            Action onApplyFixes,
            Action onToggleHighlight,
            Action<string> onSelectBody,
            Action<int> onCycleBody)
            : base("gear_check", "Trem de Pouso — Editor", 300f, 80f, 340f, 120f)
        {
            _onApplyFixes = onApplyFixes;
            _onToggleHighlight = onToggleHighlight;
            _onSelectBody = onSelectBody;
            _onCycleBody = onCycleBody;
            HighlightEnabled = false;
        }

        protected override void DrawContents()
        {
            CopilotTheme.EnsureInitialized();

            var report = Report;
            if (report == null)
                return;

            // 1) Overall status card
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUIStyle bannerStyle;
                if (report.UnitCount == 0)
                {
                    bannerStyle = CopilotTheme.BadgeGrayStyle;
                }
                else
                {
                    switch (report.OverallSeverity)
                    {
                        case GearSeverity.Danger:
                            bannerStyle = CopilotTheme.DangerBannerStyle;
                            break;
                        case GearSeverity.Warning:
                            bannerStyle = CopilotTheme.WarningBannerStyle;
                            break;
                        case GearSeverity.Good:
                            bannerStyle = CopilotTheme.BadgeGreenStyle;
                            break;
                        default:
                            bannerStyle = CopilotTheme.BadgeGrayStyle;
                            break;
                    }
                }

                GUILayout.Label(report.Headline, bannerStyle);

                GUILayout.Label(_layoutLineText, CopilotTheme.MutedLabelStyle);
            }
            GUILayout.EndVertical();

            // 2) Celestial body selector row (inside a compact card)
            string activeBodyName = SelectedBody != null ? SelectedBody.bodyName : "Kerbin";
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                // Quick buttons
                GUILayout.BeginHorizontal();
                {
                    for (int i = 0; i < QuickBodyNames.Length; i++)
                    {
                        string bName = QuickBodyNames[i];
                        bool selected = string.Equals(activeBodyName, bName, StringComparison.OrdinalIgnoreCase);
                        if (GUILayout.Button(bName, selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                        {
                            _onSelectBody(bName);
                        }
                    }
                }
                GUILayout.EndHorizontal();

                // Second row: < button, label, > button
                GUILayout.BeginHorizontal();
                {
                    if (GUILayout.Button("<", CopilotTheme.ButtonStyle, OptW28))
                    {
                        _onCycleBody(-1);
                    }

                    GUILayout.Label(_bodyInfoText, CopilotTheme.LabelStyle);

                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button(">", CopilotTheme.ButtonStyle, OptW28))
                    {
                        _onCycleBody(1);
                    }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // 3) If no units, show message and return
            if (report.UnitCount == 0)
            {
                GUILayout.Label("Adicione trens de pouso ou pernas para validar.", CopilotTheme.MutedLabelStyle);
                return;
            }

            // 4) Compact metrics card
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                // Line 1: Total load + Main group load
                GUILayout.BeginHorizontal();
                {
                    GUILayout.Label(_totalLoadText, CopilotTheme.LabelStyle);
                    GUILayout.FlexibleSpace();
                    if (!string.IsNullOrEmpty(_mainLoadText))
                    {
                        GUILayout.Label(_mainLoadText, CopilotTheme.ValueLabelStyle);
                    }
                }
                GUILayout.EndHorizontal();

                // Line 2: SPH-specific metrics
                if (report.IsSph)
                {
                    GUILayout.BeginHorizontal();
                    {
                        GUILayout.Label(_runwayPitchText, CopilotTheme.LabelStyle);
                        GUILayout.FlexibleSpace();
                        if (!string.IsNullOrEmpty(_tailstrikeText))
                        {
                            GUILayout.Label(_tailstrikeText, CopilotTheme.ValueLabelStyle);
                        }
                    }
                    GUILayout.EndHorizontal();
                }

                // Line 3: Tip over angle
                if (!string.IsNullOrEmpty(_tipOverText))
                {
                    GUILayout.BeginHorizontal();
                    {
                        GUILayout.Label(_tipOverText, CopilotTheme.LabelStyle);
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndVertical();

            // 5) Checks list card
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("Validacoes", CopilotTheme.SectionHeaderStyle);

                for (int i = 0; i < report.Checks.Count; i++)
                {
                    var check = report.Checks[i];

                    GUILayout.BeginHorizontal();
                    {
                        GUIStyle statusStyle;
                        string statusTag;
                        switch (check.Severity)
                        {
                            case GearSeverity.Good:
                                statusStyle = CopilotTheme.BadgeGreenStyle;
                                statusTag = "[OK]";
                                break;
                            case GearSeverity.Warning:
                                statusStyle = CopilotTheme.BadgeYellowStyle;
                                statusTag = "[AVISO]";
                                break;
                            case GearSeverity.Danger:
                                statusStyle = CopilotTheme.BadgeRedStyle;
                                statusTag = "[ERRO]";
                                break;
                            default:
                                statusStyle = CopilotTheme.BadgeGrayStyle;
                                statusTag = "[?]";
                                break;
                        }

                        GUILayout.Label(statusTag, statusStyle, OptW60);
                        GUILayout.Label(check.Title, CopilotTheme.LabelStyle);
                        GUILayout.FlexibleSpace();

                        GUIStyle summaryStyle = (check.Severity == GearSeverity.Good) ? CopilotTheme.MutedLabelStyle : CopilotTheme.ValueLabelStyle;
                        GUILayout.Label(check.Summary, summaryStyle);
                    }
                    GUILayout.EndHorizontal();

                    if (check.Severity != GearSeverity.Good && !string.IsNullOrEmpty(check.Advice))
                    {
                        GUILayout.Label(check.Advice, CopilotTheme.MutedLabelStyle);
                    }
                }
            }
            GUILayout.EndVertical();

            // 6) Action row
            GUILayout.BeginHorizontal();
            {
                if (report.SuggestedFixes.Count > 0)
                {
                    if (GUILayout.Button("Corrigir Direcao/Freios", CopilotTheme.AccentButtonStyle))
                    {
                        _onApplyFixes?.Invoke();
                    }
                }

                if (report.FlaggedPartKeys.Count > 0)
                {
                    string btnText = HighlightEnabled ? "Desativar Destaque 3D" : "Destaque 3D";
                    if (GUILayout.Button(btnText, HighlightEnabled ? CopilotTheme.SelectedButtonStyle : CopilotTheme.AccentButtonStyle, OptW160))
                    {
                        _onToggleHighlight?.Invoke();
                    }
                }

                GUILayout.FlexibleSpace();
            }
            GUILayout.EndHorizontal();

            // 7) Last action feedback
            if (!string.IsNullOrEmpty(LastActionFeedback))
            {
                GUILayout.Label(LastActionFeedback, CopilotTheme.MutedLabelStyle);
            }
        }

        private static string GetLayoutName(GearLayoutType layout)
        {
            switch (layout)
            {
                case GearLayoutType.Tricycle: return "Triciclo";
                case GearLayoutType.Taildragger: return "Taildragger";
                case GearLayoutType.Legs: return "Pernas VAB";
                case GearLayoutType.Other: return "Outro";
                default: return "Nenhum";
            }
        }
    }
}