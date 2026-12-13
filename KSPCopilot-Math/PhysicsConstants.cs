namespace KSPCopilot.Math
{
    /// <summary>
    /// Constantes fisicas padrao usadas pelos calculos puros do KSP Copilot.
    /// </summary>
    public static class PhysicsConstants
    {
        /// <summary>
        /// Gravidade padrao de referencia do KSP (m/s^2).
        /// </summary>
        public const double StandardGravity = 9.80665;

        /// <summary>
        /// Pressao atmosferica padrao ao nivel do mar em kPa (1 atm).
        /// </summary>
        public const double StandardAtmosphereKpa = 101.325;

        /// <summary>
        /// Converte pressao em kPa para atmosferas padrao (atm).
        /// </summary>
        public static double KpaToAtmospheres(double kpa)
        {
            return kpa <= 0.0 ? 0.0 : kpa / StandardAtmosphereKpa;
        }
    }
}

