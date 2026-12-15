using System;

namespace KSPCopilot.Math.Aerodynamics
{
    /// <summary>
    /// Integrador de perdas de dV durante a subida atmosférica.
    /// </summary>
    public sealed class DvLossIntegrator
    {
        private DvLossState _state;
        private bool _frozen;

        public DvLossState State => _state;

        public DvLossIntegrator()
        {
            Reset();
        }

        public void Reset()
        {
            _state = new DvLossState
            {
                GravityLossMs = 0.0,
                DragLossMs = 0.0,
                SteeringLossMs = 0.0,
                ElapsedAscentSec = 0.0,
                PeakDynamicPressureKpa = 0.0,
                IsFrozen = false
            };
            _frozen = false;
        }

        public void Freeze()
        {
            _frozen = true;
            _state.IsFrozen = true;
        }

        public void Step(
            double dtSec,
            double gravityMs2,
            double velocityPitchDeg,
            double totalDragKN,
            double vesselMassTon,
            double thrustAccelMs2,
            double aoaDeg,
            double dynamicPressureKpa,
            bool isBurning)
        {
            if (_frozen || double.IsNaN(dtSec) || double.IsInfinity(dtSec) || dtSec <= 0.0)
                return;

            // Atualiza tempo decorrido
            _state.ElapsedAscentSec += dtSec;

            // Atualiza pico de pressão dinâmica
            if (!double.IsNaN(dynamicPressureKpa) && !double.IsInfinity(dynamicPressureKpa))
            {
                if (dynamicPressureKpa > _state.PeakDynamicPressureKpa)
                    _state.PeakDynamicPressureKpa = dynamicPressureKpa;
            }

            // Perda por arrasto ocorre mesmo em coasting na atmosfera: (D_kN / m_ton) * dt
            if (!double.IsNaN(vesselMassTon) && !double.IsInfinity(vesselMassTon) && vesselMassTon > 0.0 &&
                !double.IsNaN(totalDragKN) && !double.IsInfinity(totalDragKN) && totalDragKN > 0.0)
            {
                _state.DragLossMs += (totalDragKN / vesselMassTon) * dtSec;
            }

            if (!isBurning)
                return;

            // Perda por gravidade: max(0, g * sin(pitch)) * dt
            if (!double.IsNaN(gravityMs2) && !double.IsInfinity(gravityMs2) && gravityMs2 > 0.0 &&
                !double.IsNaN(velocityPitchDeg) && !double.IsInfinity(velocityPitchDeg))
            {
                double pitchRad = velocityPitchDeg * (System.Math.PI / 180.0);
                double sinPitch = System.Math.Sin(pitchRad);
                if (sinPitch > 0.0)
                {
                    _state.GravityLossMs += gravityMs2 * sinPitch * dtSec;
                }
            }

            // Perda por steering: thrustAccel * (1 - cos(clamp(aoa, 0, 90))) * dt
            if (!double.IsNaN(thrustAccelMs2) && !double.IsInfinity(thrustAccelMs2) && thrustAccelMs2 > 0.0 &&
                !double.IsNaN(aoaDeg) && !double.IsInfinity(aoaDeg))
            {
                double clampedAoa = aoaDeg < 0.0 ? -aoaDeg : aoaDeg;
                if (clampedAoa > 90.0) clampedAoa = 90.0;
                if (clampedAoa > 0.0)
                {
                    double aoaRad = clampedAoa * (System.Math.PI / 180.0);
                    _state.SteeringLossMs += thrustAccelMs2 * (1.0 - System.Math.Cos(aoaRad)) * dtSec;
                }
            }
        }

        public static string DiagnoseAscent(DvLossState state)
        {
            double total = state.TotalLossMs;
            if (total <= 0.0)
                return "Sem perdas registradas.";

            double gRatio = state.GravityLossMs / total;
            double dRatio = state.DragLossMs / total;
            double sRatio = state.SteeringLossMs / total;

            string diagnosis;

            if (gRatio >= 0.55)
            {
                diagnosis = "Perda predominantemente por gravidade. Suba mais agressivamente (pitch-over mais cedo) ou use TWR inicial maior.";
            }
            else if (dRatio >= 0.40)
            {
                diagnosis = "Perda predominantemente por arrasto. Reduza a velocidade na atmosfera densa, melhore a aerodinâmica (fairings, menos partes expostas) ou aumente TWR.";
            }
            else if (sRatio >= 0.25)
            {
                diagnosis = "Perda significativa por steering (desvio do vetor de empuxo). Verifique se o controle de atitude está oscilando ou se há instabilidade aerodinâmica.";
            }
            else if (gRatio >= 0.40 && dRatio >= 0.30)
            {
                diagnosis = "Perdas equilibradas entre gravidade e arrasto. Otimize o perfil de pitch e a aerodinâmica em conjunto.";
            }
            else
            {
                diagnosis = "Perdas dentro do esperado para o perfil de voo.";
            }

            return $"Perda total: {total:F1} m/s (Gravidade: {state.GravityLossMs:F1} m/s {gRatio:P0}, Arrasto: {state.DragLossMs:F1} m/s {dRatio:P0}, Steering: {state.SteeringLossMs:F1} m/s {sRatio:P0}). {diagnosis}";
        }

        public AscentReportCard BuildReportCard(string topPartTitle, double topPartImpulseKNs)
        {
            return new AscentReportCard(
                _state.GravityLossMs,
                _state.DragLossMs,
                _state.SteeringLossMs,
                _state.TotalLossMs,
                _state.PeakDynamicPressureKpa,
                _state.ElapsedAscentSec,
                topPartTitle,
                topPartImpulseKNs,
                DiagnoseAscent(_state));
        }
    }
}