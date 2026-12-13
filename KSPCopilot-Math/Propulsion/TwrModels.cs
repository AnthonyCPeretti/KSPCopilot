using System.Collections.Generic;

namespace KSPCopilot.Math.Propulsion
{
    public enum TwrStatus
    {
        NoEngines,
        CannotLift,
        RedLow,
        YellowLow,
        Green,
        YellowHigh,
        RedHigh
    }

    public sealed class TwrConfig
    {
        public double TargetTwr { get; set; } = 1.50;
        public double SafetyMarginPercent { get; set; } = 5.0;
        public double MinSrbLimiterPercent { get; set; } = 20.0;
        public double MinLiquidLimiterPercent { get; set; } = 5.0;

        public double RedLowMax { get; set; } = 1.20;
        public double YellowLowMax { get; set; } = 1.35;
        public double GreenMax { get; set; } = 1.75;
        public double YellowHighMax { get; set; } = 2.15;

        public double UpperStageCriticalTwr { get; set; } = 0.70;

        /// <summary>
        /// Alvo efetivo ja aplicando a margem conservadora de seguranca configurada.
        /// </summary>
        public double EffectiveTargetTwr
        {
            get
            {
                double margin = SafetyMarginPercent < 0.0 ? 0.0 : SafetyMarginPercent;
                return TargetTwr * (1.0 + (margin / 100.0));
            }
        }
    }

    public sealed class LimiterSuggestion
    {
        public bool HasSuggestion { get; set; }
        public bool AlreadyOptimal { get; set; }
        public bool HasSrbAdjustment { get; set; }
        public int SuggestedSrbPercent { get; set; }
        public bool HasLiquidAdjustment { get; set; }
        public int SuggestedLiquidPercent { get; set; }
        public double PredictedTwr { get; set; }
        public string Summary { get; set; } = string.Empty;
    }

    public sealed class UpperStageWarning
    {
        public int StageIndex { get; }
        public double VacuumTwr { get; }
        public double StageMassTon { get; }
        public double VacuumThrustKN { get; }

        public UpperStageWarning(int stageIndex, double vacuumTwr, double stageMassTon, double vacuumThrustKN)
        {
            StageIndex = stageIndex;
            VacuumTwr = vacuumTwr;
            StageMassTon = stageMassTon;
            VacuumThrustKN = vacuumThrustKN;
        }
    }

    public sealed class VabTwrReport
    {
        public int LaunchStageIndex { get; set; } = -1;
        public double TotalMassTon { get; set; }
        public double GravityMs2 { get; set; }
        public double CurrentThrustKN { get; set; }
        public double MaxPossibleThrustKN { get; set; }
        public double CurrentTwr { get; set; }
        public double MaxPossibleTwr { get; set; }
        public double EffectiveTargetTwr { get; set; }
        public int SrbCount { get; set; }
        public int LiquidCount { get; set; }
        public TwrStatus Status { get; set; } = TwrStatus.NoEngines;
        public string Headline { get; set; } = string.Empty;
        public string Advice { get; set; } = string.Empty;
        public LimiterSuggestion Suggestion { get; set; } = new LimiterSuggestion();
        public List<UpperStageWarning> UpperStageWarnings { get; } = new List<UpperStageWarning>();
    }
}

