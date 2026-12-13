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
        public double MaxMassFlowTonPerSec { get; }
        public double OwnPropellantMassTon { get; }
        public bool HasActiveGimbal { get; }

        /// <summary>
        /// Construtor legado de 8 argumentos (compatibilidade com testes existentes).
        /// </summary>
        public EngineSpec(
            int engineKey,
            string partTitle,
            int stageIndex,
            bool isThrottleLocked,
            bool isEnabled,
            double maxThrustAtPressureKN,
            double maxThrustVacuumKN,
            double currentThrustPercent)
            : this(engineKey, partTitle, stageIndex, isThrottleLocked, isEnabled,
                   maxThrustAtPressureKN, maxThrustVacuumKN, currentThrustPercent,
                   0.0, 0.0, false)
        {
        }

        /// <summary>
        /// Construtor completo com 11 argumentos incluindo fluxo de massa, massa de propelente proprio e status de gimbal.
        /// </summary>
        public EngineSpec(
            int engineKey,
            string partTitle,
            int stageIndex,
            bool isThrottleLocked,
            bool isEnabled,
            double maxThrustAtPressureKN,
            double maxThrustVacuumKN,
            double currentThrustPercent,
            double maxMassFlowTonPerSec,
            double ownPropellantMassTon,
            bool hasActiveGimbal)
        {
            EngineKey = engineKey;
            PartTitle = partTitle ?? string.Empty;
            StageIndex = stageIndex;
            IsThrottleLocked = isThrottleLocked;
            IsEnabled = isEnabled;
            MaxThrustAtPressureKN = maxThrustAtPressureKN < 0.0 ? 0.0 : maxThrustAtPressureKN;
            MaxThrustVacuumKN = maxThrustVacuumKN < 0.0 ? 0.0 : maxThrustVacuumKN;
            CurrentThrustPercent = Clamp(currentThrustPercent, 0.0, 100.0);
            MaxMassFlowTonPerSec = maxMassFlowTonPerSec < 0.0 ? 0.0 : maxMassFlowTonPerSec;
            OwnPropellantMassTon = ownPropellantMassTon < 0.0 ? 0.0 : ownPropellantMassTon;
            HasActiveGimbal = hasActiveGimbal;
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

