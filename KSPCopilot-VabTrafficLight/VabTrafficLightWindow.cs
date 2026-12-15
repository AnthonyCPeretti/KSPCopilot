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

        private readonly Action _onApplySuggestion;
        private readonly Action<string> _onSelectBody;
        private readonly Action<int> _onCycleBody;
        private readonly Action<int> _onSelectAltitudePreset;
        private readonly Action<double> _onTargetTwrChanged;
        private readonly Action<double> _onSafetyMarginChanged;
        private readonly Action<VehicleMode> _onModeChanged;

        public VabTwrReport CurrentReport { get; set; }
        public CelestialBody SelectedBody { get; set; }
        public int SelectedAltitudePreset { get; set; }
        public double SelectedAltitudeMeters { get; set; }
        public double SelectedPressureAtm { get; set; }
        public TwrConfig Config { get; set; }
        public string LastActionFeedback { get; set; }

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
            string twrText = report.Status == TwrStatus.NoEngines
                ? "TWR --"
                : "TWR " + report.CurrentTwr.ToString("F2");
            GUILayout.Label(twrText, CopilotTheme.BigMetricStyle, GUILayout.Width(138f));
            GUI.contentColor = prevColor;

            GUILayout.FlexibleSpace();
            GUILayout.Label(report.Headline, GetBadgeStyle(report.Status), GUILayout.MinWidth(135f), GUILayout.Height(28f));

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
            GUILayout.Label("Massa: " + report.TotalMassTon.ToString("F2") + " t", CopilotTheme.LabelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label("Empuxo: " + report.CurrentThrustKN.ToString("F1") + " kN", CopilotTheme.ValueLabelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string stageText = report.LaunchStageIndex >= 0
                ? "Estágio S" + report.LaunchStageIndex + " (" + report.SrbCount + " SRB, " + report.LiquidCount + " Líq)"
                : "Sem estágio ativo";
            GUILayout.Label(stageText, CopilotTheme.MutedLabelStyle);
            GUILayout.FlexibleSpace();
            if (report.Status != TwrStatus.NoEngines)
            {
                GUILayout.Label("Máx: " + report.MaxPossibleTwr.ToString("F2"), CopilotTheme.MutedLabelStyle);
            }
            GUILayout.EndHorizontal();

            BurnoutAnalysis b = report.Burnout;
            if (b != null && b.HasMixedStage && b.SrbBurnTimeSec > 0.0 && b.LiquidBurnTimeSec > 0.0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(
                    string.Format("Queima: SRB ~{0:F0}s | Líq ~{1:F0}s", b.SrbBurnTimeSec, b.LiquidBurnTimeSec),
                    CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(
                    string.Format("Pós: TWR {0:F2}", b.RemainingTwrAfterFirstBurnout),
                    CopilotTheme.MutedLabelStyle);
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
            if (GUILayout.Button("<", CopilotTheme.ButtonStyle, GUILayout.Width(28f)))
            {
                _onCycleBody(-1);
            }
            string bodyInfo = SelectedBody != null
                ? string.Format("{0}  ({1:F2}g | {2:F2} atm)", SelectedBody.bodyName, SelectedBody.GeeASL, SelectedPressureAtm)
                : activeBodyName;
            GUILayout.Label(bodyInfo, CopilotTheme.LabelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(">", CopilotTheme.ButtonStyle, GUILayout.Width(28f)))
            {
                _onCycleBody(1);
            }
            GUILayout.EndHorizontal();

            if (SelectedBody != null && SelectedBody.atmosphere)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Alt:", CopilotTheme.MutedLabelStyle, GUILayout.Width(28f));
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
            GUILayout.Label("Alvo TWR:", CopilotTheme.LabelStyle, GUILayout.Width(72f));
            if (GUILayout.Button("-", CopilotTheme.ButtonStyle, GUILayout.Width(26f)))
            {
                double next = System.Math.Max(1.10, System.Math.Round(Config.TargetTwr - 0.05, 2));
                _onTargetTwrChanged(next);
            }
            GUILayout.Label(Config.TargetTwr.ToString("F2"), CopilotTheme.ValueLabelStyle, GUILayout.Width(42f));
            if (GUILayout.Button("+", CopilotTheme.ButtonStyle, GUILayout.Width(26f)))
            {
                double next = System.Math.Min(2.20, System.Math.Round(Config.TargetTwr + 0.05, 2));
                _onTargetTwrChanged(next);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label("Efetivo: " + Config.EffectiveTargetTwr.ToString("F2"), CopilotTheme.MutedLabelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Margem:", CopilotTheme.LabelStyle, GUILayout.Width(72f));
            for (int i = 0; i < MarginPresets.Length; i++)
            {
                double m = MarginPresets[i];
                bool selected = System.Math.Abs(Config.SafetyMarginPercent - m) < 0.1;
                string label = m <= 0.0 ? "0%" : "+" + m.ToString("F0") + "%";
                if (GUILayout.Button(label, selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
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
                GUILayout.Label(
                    string.Format("Sugestão: {0}  ->  TWR ~{1:F2}", sug.Summary, sug.PredictedTwr),
                    CopilotTheme.LabelStyle);

                GUILayout.Space(4f);
                if (GUILayout.Button("Aplicar Thrust Limiter no Estágio S" + report.LaunchStageIndex, CopilotTheme.AccentButtonStyle))
                {
                    _onApplySuggestion();
                }
            }
            else if (sug.AlreadyOptimal)
            {
                GUILayout.Label("Thrust Limiter já ajustado no ponto ideal (" + sug.Summary + ").", CopilotTheme.MutedLabelStyle);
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
            List<UpperStageWarning> warnings = report.UpperStageWarnings;
            if (warnings == null || warnings.Count == 0) return;

            GUILayout.Space(2f);
            for (int i = 0; i < warnings.Count; i++)
            {
                UpperStageWarning w = warnings[i];
                GUILayout.Label(
                    string.Format("ALERTA Estágio S{0}: TWR vácuo {1:F2} (< {2:F2}) — risco na inserção orbital.",
                        w.StageIndex, w.VacuumTwr, Config != null ? Config.UpperStageCriticalTwr : 0.70),
                    CopilotTheme.WarningBannerStyle);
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
