using System;
using System.Collections.Generic;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.Propulsion;
using UnityEngine;

namespace KSPCopilot.VabTrafficLight
{
    internal sealed class VabTrafficLightWindow : CopilotWindowBase
    {
        private static readonly string[] QuickBodyNames = { "Kerbin", "Mun", "Minmus", "Duna", "Eve" };
        private static readonly string[] AltitudePresetLabels = { "0 km", "10 km", "25 km", "Vac" };
        private static readonly double[] MarginPresets = { 0.0, 5.0, 10.0 };
        private static readonly string[] MarginPresetLabels = { "0%", "+5%", "+10%" };

        private readonly Action _onApplySuggestion;
        private readonly Action<string> _onSelectBody;
        private readonly Action<int> _onCycleBody;
        private readonly Action<int> _onSelectAltitudePreset;
        private readonly Action<double> _onTargetTwrChanged;
        private readonly Action<double> _onSafetyMarginChanged;
        private readonly Action<VehicleMode> _onModeChanged;

        // Strings cacheadas por evento (evita alocacao de GC a cada passagem de OnGUI)
        private readonly List<string> _cachedUpperWarnings = new List<string>(4);
        private string _twrText = "TWR --";
        private string _massText = "Massa: 0.00 t";
        private string _thrustText = "Empuxo: 0.0 kN";
        private string _stageText = "Sem estágio ativo";
        private string _maxTwrText = string.Empty;
        private string _burnoutTimesText = string.Empty;
        private string _burnoutPostText = string.Empty;
        private string _bodyInfoText = "Kerbin";
        private string _targetTwrText = "1.50";
        private string _effectiveTwrText = "Efetivo: 1.58";
        private string _suggestionLineText = string.Empty;
        private string _applyButtonText = string.Empty;
        private string _alreadyOptimalText = string.Empty;

        public VabTwrReport CurrentReport { get; set; }
        public CelestialBody SelectedBody { get; set; }
        public int SelectedAltitudePreset { get; set; }
        public double SelectedAltitudeMeters { get; set; }
        public double SelectedPressureAtm { get; set; }
        public TwrConfig Config { get; set; }
        public string LastActionFeedback { get; set; }

        // Cached GUILayoutOption arrays to avoid per-frame allocations
        private static readonly GUILayoutOption[] OptW138 = { GUILayout.Width(138f) };
        private static readonly GUILayoutOption[] OptMinW135H28 = { GUILayout.MinWidth(135f), GUILayout.Height(28f) };
        private static readonly GUILayoutOption[] OptW28 = { GUILayout.Width(28f) };
        private static readonly GUILayoutOption[] OptW72 = { GUILayout.Width(72f) };
        private static readonly GUILayoutOption[] OptW42 = { GUILayout.Width(42f) };
        private static readonly GUILayoutOption[] OptW26 = { GUILayout.Width(26f) };

        public void SetState(
            VabTwrReport report,
            CelestialBody body,
            int altitudePreset,
            double altitudeMeters,
            double pressureAtm,
            TwrConfig config)
        {
            CurrentReport = report;
            SelectedBody = body;
            SelectedAltitudePreset = altitudePreset;
            SelectedAltitudeMeters = altitudeMeters;
            SelectedPressureAtm = pressureAtm;
            Config = config;
            RebuildCachedStrings();
            InvalidateLayout();
        }

        public void SetFeedback(string feedback)
        {
            if (string.Equals(LastActionFeedback, feedback, StringComparison.Ordinal)) return;
            LastActionFeedback = feedback;
            InvalidateLayout();
        }

        private void RebuildCachedStrings()
        {
            VabTwrReport report = CurrentReport;
            if (report != null)
            {
                _twrText = report.Status == TwrStatus.NoEngines
                    ? "TWR --"
                    : "TWR " + report.CurrentTwr.ToString("F2");
                _massText = "Massa: " + report.TotalMassTon.ToString("F2") + " t";
                _thrustText = "Empuxo: " + report.CurrentThrustKN.ToString("F1") + " kN";
                _stageText = report.LaunchStageIndex >= 0
                    ? "Estágio S" + report.LaunchStageIndex + " (" + report.SrbCount + " SRB, " + report.LiquidCount + " Líq)"
                    : "Sem estágio ativo";
                _maxTwrText = report.Status != TwrStatus.NoEngines
                    ? "Máx: " + report.MaxPossibleTwr.ToString("F2")
                    : string.Empty;

                BurnoutAnalysis b = report.Burnout;
                if (b != null && b.HasMixedStage && b.SrbBurnTimeSec > 0.0 && b.LiquidBurnTimeSec > 0.0)
                {
                    _burnoutTimesText = string.Format("Queima: SRB ~{0:F0}s | Líq ~{1:F0}s", b.SrbBurnTimeSec, b.LiquidBurnTimeSec);
                    _burnoutPostText = string.Format("Pós: TWR {0:F2}", b.RemainingTwrAfterFirstBurnout);
                }
                else
                {
                    _burnoutTimesText = string.Empty;
                    _burnoutPostText = string.Empty;
                }

                LimiterSuggestion sug = report.Suggestion;
                if (sug != null && sug.HasSuggestion)
                {
                    _suggestionLineText = string.Format("Sugestão: {0}  ->  TWR ~{1:F2}", sug.Summary, sug.PredictedTwr);
                    _applyButtonText = "Aplicar Thrust Limiter no Estágio S" + report.LaunchStageIndex;
                    _alreadyOptimalText = string.Empty;
                }
                else if (sug != null && sug.AlreadyOptimal)
                {
                    _suggestionLineText = string.Empty;
                    _applyButtonText = string.Empty;
                    _alreadyOptimalText = "Thrust Limiter já ajustado no ponto ideal (" + sug.Summary + ").";
                }
                else
                {
                    _suggestionLineText = string.Empty;
                    _applyButtonText = string.Empty;
                    _alreadyOptimalText = string.Empty;
                }

                _cachedUpperWarnings.Clear();
                if (report.UpperStageWarnings != null)
                {
                    double crit = Config != null ? Config.UpperStageCriticalTwr : 0.70;
                    for (int i = 0; i < report.UpperStageWarnings.Count; i++)
                    {
                        UpperStageWarning w = report.UpperStageWarnings[i];
                        _cachedUpperWarnings.Add(string.Format(
                            "ALERTA Estágio S{0}: TWR vácuo {1:F2} (< {2:F2}) — risco na inserção orbital.",
                            w.StageIndex, w.VacuumTwr, crit));
                    }
                }
            }

            _bodyInfoText = SelectedBody != null
                ? string.Format("{0}  ({1:F2}g | {2:F2} atm)", SelectedBody.bodyName, SelectedBody.GeeASL, SelectedPressureAtm)
                : "Kerbin";

            if (Config != null)
            {
                _targetTwrText = Config.TargetTwr.ToString("F2");
                _effectiveTwrText = "Efetivo: " + Config.EffectiveTargetTwr.ToString("F2");
            }
        }

        public VabTrafficLightWindow(
            Action onApplySuggestion,
            Action<string> onSelectBody,
            Action<int> onCycleBody,
            Action<int> onSelectAltitudePreset,
            Action<double> onTargetTwrChanged,
            Action<double> onSafetyMarginChanged,
            Action<VehicleMode> onModeChanged)
            : base("vab_traffic_light", "Semáforo Editor — TWR", 320f, 120f, 326f, 100f)
        {
            _onApplySuggestion = onApplySuggestion;
            _onSelectBody = onSelectBody;
            _onCycleBody = onCycleBody;
            _onSelectAltitudePreset = onSelectAltitudePreset;
            _onTargetTwrChanged = onTargetTwrChanged;
            _onSafetyMarginChanged = onSafetyMarginChanged;
            _onModeChanged = onModeChanged;
        }

        protected override void DrawContents()
        {
            VabTwrReport report = CurrentReport;
            if (report == null)
            {
                GUILayout.Label("Monte uma nave no editor para iniciar o diagnóstico.", CopilotTheme.MutedLabelStyle);
                return;
            }

            DrawModeSelector();
            DrawTrafficLightHeader(report);
            DrawBurnoutWarning(report);
            DrawTelemetrySummary(report);
            DrawBodyAndAltitudeControls();
            if (Config == null || Config.Mode == VehicleMode.Rocket)
            {
                DrawTargetAndMarginControls();
                DrawSuggestionCard(report);
                DrawUpperStageWarnings(report);
            }
        }

        private void DrawModeSelector()
        {
            if (Config == null) return;
            GUILayout.BeginHorizontal();
            bool isRocket = Config.Mode == VehicleMode.Rocket;
            if (GUILayout.Button("Foguete (VAB)", isRocket ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
            {
                _onModeChanged(VehicleMode.Rocket);
            }
            if (GUILayout.Button("Avião (SPH)", !isRocket ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
            {
                _onModeChanged(VehicleMode.Aircraft);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTrafficLightHeader(VabTwrReport report)
        {
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            GUILayout.BeginHorizontal();

            Color prevColor = GUI.contentColor;
            GUI.contentColor = GetStatusColor(report.Status);
            GUILayout.Label(_twrText, CopilotTheme.BigMetricStyle, OptW138);
            GUI.contentColor = prevColor;

            GUILayout.FlexibleSpace();
            GUILayout.Label(report.Headline, GetBadgeStyle(report.Status), OptMinW135H28);

            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(report.Advice))
            {
                GUILayout.Space(2f);
                GUILayout.Label(report.Advice, CopilotTheme.MutedLabelStyle);
            }
            GUILayout.EndVertical();
        }

        private void DrawBurnoutWarning(VabTwrReport report)
        {
            BurnoutAnalysis b = report.Burnout;
            if (b == null || string.IsNullOrEmpty(b.WarningHeadline)) return;

            GUIStyle bannerStyle = (b.LiquidRunsOutBeforeSrb || b.RemainingGroupLosesGimbal)
                ? CopilotTheme.DangerBannerStyle
                : CopilotTheme.WarningBannerStyle;

            GUILayout.BeginVertical(bannerStyle);
            GUILayout.Label(b.WarningHeadline, CopilotTheme.LabelStyle);
            if (!string.IsNullOrEmpty(b.WarningDetail))
            {
                GUILayout.Label(b.WarningDetail, CopilotTheme.LabelStyle);
            }
            GUILayout.EndVertical();
        }

        private void DrawTelemetrySummary(VabTwrReport report)
        {
            GUILayout.BeginVertical(CopilotTheme.CardStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label(_massText, CopilotTheme.LabelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(_thrustText, CopilotTheme.ValueLabelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label(_stageText, CopilotTheme.MutedLabelStyle);
            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(_maxTwrText))
            {
                GUILayout.Label(_maxTwrText, CopilotTheme.MutedLabelStyle);
            }
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_burnoutTimesText))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(_burnoutTimesText, CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(_burnoutPostText, CopilotTheme.MutedLabelStyle);
                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
        }

        private void DrawBodyAndAltitudeControls()
        {
            GUILayout.Label("CORPO CELESTE & ALTITUDE", CopilotTheme.SectionHeaderStyle);
            GUILayout.BeginVertical(CopilotTheme.CardStyle);

            string activeBodyName = SelectedBody != null ? SelectedBody.bodyName : "Kerbin";
            GUILayout.BeginHorizontal();
            for (int i = 0; i < QuickBodyNames.Length; i++)
            {
                string bName = QuickBodyNames[i];
                bool selected = string.Equals(activeBodyName, bName, StringComparison.OrdinalIgnoreCase);
                if (GUILayout.Button(bName, selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                {
                    _onSelectBody(bName);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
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
            GUILayout.EndHorizontal();

            if (SelectedBody != null && SelectedBody.atmosphere)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Alt:", CopilotTheme.MutedLabelStyle, OptW28);
                for (int i = 0; i < AltitudePresetLabels.Length; i++)
                {
                    bool selected = SelectedAltitudePreset == i;
                    if (GUILayout.Button(AltitudePresetLabels[i], selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                    {
                        _onSelectAltitudePreset(i);
                    }
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
        }

        private void DrawTargetAndMarginControls()
        {
            if (Config == null) return;

            GUILayout.Label("PONTO DOCE & MARGEM DE SEGURANÇA", CopilotTheme.SectionHeaderStyle);
            GUILayout.BeginVertical(CopilotTheme.CardStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Alvo TWR:", CopilotTheme.LabelStyle, OptW72);
            if (GUILayout.Button("-", CopilotTheme.ButtonStyle, OptW26))
            {
                double next = System.Math.Max(1.10, System.Math.Round(Config.TargetTwr - 0.05, 2));
                _onTargetTwrChanged(next);
            }
            GUILayout.Label(_targetTwrText, CopilotTheme.ValueLabelStyle, OptW42);
            if (GUILayout.Button("+", CopilotTheme.ButtonStyle, OptW26))
            {
                double next = System.Math.Min(2.20, System.Math.Round(Config.TargetTwr + 0.05, 2));
                _onTargetTwrChanged(next);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(_effectiveTwrText, CopilotTheme.MutedLabelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Margem:", CopilotTheme.LabelStyle, OptW72);
            for (int i = 0; i < MarginPresets.Length; i++)
            {
                double m = MarginPresets[i];
                bool selected = System.Math.Abs(Config.SafetyMarginPercent - m) < 0.1;
                if (GUILayout.Button(MarginPresetLabels[i], selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                {
                    _onSafetyMarginChanged(m);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawSuggestionCard(VabTwrReport report)
        {
            LimiterSuggestion sug = report.Suggestion;
            if (sug == null || report.Status == TwrStatus.NoEngines) return;

            GUILayout.Label("AJUSTE DE THRUST LIMITER (SRB-FIRST)", CopilotTheme.SectionHeaderStyle);
            GUILayout.BeginVertical(sug.IsOversizedForLimiter ? CopilotTheme.WarningBannerStyle : CopilotTheme.CardStyle);

            if (sug.HasSuggestion)
            {
                GUILayout.Label(_suggestionLineText, CopilotTheme.LabelStyle);

                GUILayout.Space(4f);
                if (GUILayout.Button(_applyButtonText, CopilotTheme.AccentButtonStyle))
                {
                    _onApplySuggestion();
                }
            }
            else if (sug.AlreadyOptimal)
            {
                GUILayout.Label(_alreadyOptimalText, CopilotTheme.MutedLabelStyle);
            }
            else if (!string.IsNullOrEmpty(sug.Summary))
            {
                GUILayout.Label(sug.Summary, sug.IsOversizedForLimiter ? CopilotTheme.LabelStyle : CopilotTheme.MutedLabelStyle);
            }

            if (!string.IsNullOrEmpty(LastActionFeedback))
            {
                GUILayout.Space(2f);
                GUILayout.Label(LastActionFeedback, CopilotTheme.MutedLabelStyle);
            }

            GUILayout.EndVertical();
        }

        private void DrawUpperStageWarnings(VabTwrReport report)
        {
            if (_cachedUpperWarnings.Count == 0) return;

            GUILayout.Space(2f);
            for (int i = 0; i < _cachedUpperWarnings.Count; i++)
            {
                GUILayout.Label(_cachedUpperWarnings[i], CopilotTheme.WarningBannerStyle);
            }
        }

        private static Color GetStatusColor(TwrStatus status)
        {
            switch (status)
            {
                case TwrStatus.Green: return CopilotTheme.GreenColor;
                case TwrStatus.YellowLow:
                case TwrStatus.YellowHigh: return CopilotTheme.YellowColor;
                case TwrStatus.CannotLift:
                case TwrStatus.RedLow:
                case TwrStatus.RedHigh: return CopilotTheme.RedColor;
                default: return CopilotTheme.MutedColor;
            }
        }

        private static GUIStyle GetBadgeStyle(TwrStatus status)
        {
            switch (status)
            {
                case TwrStatus.Green: return CopilotTheme.BadgeGreenStyle;
                case TwrStatus.YellowLow:
                case TwrStatus.YellowHigh: return CopilotTheme.BadgeYellowStyle;
                case TwrStatus.CannotLift:
                case TwrStatus.RedLow:
                case TwrStatus.RedHigh: return CopilotTheme.BadgeRedStyle;
                default: return CopilotTheme.BadgeGrayStyle;
            }
        }
    }
}
