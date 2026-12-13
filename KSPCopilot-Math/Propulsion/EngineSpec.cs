namespace KSPCopilot.Math.Propulsion
{
    /// <summary>
    /// Snapshot puro de um motor no editor, sem dependencia de UnityEngine ou Assembly-CSharp.
    /// </summary>
    public sealed class EngineSpec
    {
        public int EngineKey { get; }
        public string PartTitle { get; }
        public int StageIndex { get; }
        public bool IsThrottleLocked { get; }
        public bool IsEnabled { get; }
        public double MaxThrustAtPressureKN { get; }
        public double MaxThrustVacuumKN { get; }
        public double CurrentThrustPercent { get; }

        public EngineSpec(
            int engineKey,
            string partTitle,
            int stageIndex,
            bool isThrottleLocked,
            bool isEnabled,
            double maxThrustAtPressureKN,
            double maxThrustVacuumKN,
            double currentThrustPercent)
        {
            EngineKey = engineKey;
            PartTitle = partTitle ?? string.Empty;
            StageIndex = stageIndex;
            IsThrottleLocked = isThrottleLocked;
            IsEnabled = isEnabled;
            MaxThrustAtPressureKN = maxThrustAtPressureKN < 0.0 ? 0.0 : maxThrustAtPressureKN;
            MaxThrustVacuumKN = maxThrustVacuumKN < 0.0 ? 0.0 : maxThrustVacuumKN;
            CurrentThrustPercent = Clamp(currentThrustPercent, 0.0, 100.0);
        }

        public double CurrentThrustAtPressureKN
        {
            get { return MaxThrustAtPressureKN * (CurrentThrustPercent / 100.0); }
        }

        public double CurrentThrustVacuumKN
        {
            get { return MaxThrustVacuumKN * (CurrentThrustPercent / 100.0); }
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}

