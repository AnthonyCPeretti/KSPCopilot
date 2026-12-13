using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.Propulsion
{
    /// <summary>
    /// Analisador puro de TWR no VAB com margem conservadora e solver de Thrust Limiter SRB-first.
    /// </summary>
    public static class TwrAnalyzer
    {
        /// <summary>
        /// Calcula gravidade local ajustada por altitude: g(h) = g0 * (R / (R + h))^2.
        /// </summary>
        public static double ComputeGravityAtAltitude(double surfaceGravityMs2, double bodyRadiusMeters, double altitudeMeters)
        {
            if (surfaceGravityMs2 <= 0.0) return 0.0;
            if (bodyRadiusMeters <= 0.0 || altitudeMeters <= 0.0) return surfaceGravityMs2;

            double ratio = bodyRadiusMeters / (bodyRadiusMeters + altitudeMeters);
            return surfaceGravityMs2 * ratio * ratio;
        }

        /// <summary>
        /// Em KSP: thrust em kN (1000 N) e massa em toneladas metricas (1000 kg) se cancelam diretamente.
        /// </summary>
        public static double ComputeTwr(double thrustKN, double massTon, double gravityMs2)
        {
            if (massTon <= 0.0 || gravityMs2 <= 0.0 || thrustKN <= 0.0)
            {
                return 0.0;
            }

            return thrustKN / (massTon * gravityMs2);
        }

        public static TwrStatus ClassifyTwr(double twr, int activeEngineCount, TwrConfig config)
        {
            if (activeEngineCount <= 0) return TwrStatus.NoEngines;
            if (config == null) config = new TwrConfig();

            if (twr < 1.0) return TwrStatus.CannotLift;
            if (twr < config.RedLowMax) return TwrStatus.RedLow;
            if (twr < config.YellowLowMax) return TwrStatus.YellowLow;
            if (twr <= config.GreenMax) return TwrStatus.Green;
            if (twr <= config.YellowHighMax) return TwrStatus.YellowHigh;
            return TwrStatus.RedHigh;
        }

        public static VabTwrReport Analyze(
            double totalMassTon,
            double gravityMs2,
            IList<EngineSpec> allEngines,
            IDictionary<int, double> stageMassByIndex,
            TwrConfig config)
        {
            if (config == null) config = new TwrConfig();

            var report = new VabTwrReport
            {
                TotalMassTon = totalMassTon,
                GravityMs2 = gravityMs2,
                EffectiveTargetTwr = config.EffectiveTargetTwr
            };

            if (allEngines == null || allEngines.Count == 0 || totalMassTon <= 0.0)
            {
                report.Status = TwrStatus.NoEngines;
                report.Headline = "SEM MOTORES";
                report.Advice = "Adicione um motor ativo ao estagio de decolagem.";
                return report;
            }

            // Encontra o estagio de decolagem = maior inverseStage com pelo menos 1 motor ativo.
            int launchStage = -1;
            for (int i = 0; i < allEngines.Count; i++)
            {
                EngineSpec e = allEngines[i];
                if (!e.IsEnabled) continue;
                if (e.StageIndex > launchStage)
                {
                    launchStage = e.StageIndex;
                }
            }

            if (launchStage < 0)
            {
                report.Status = TwrStatus.NoEngines;
                report.Headline = "SEM MOTORES ATIVOS";
                report.Advice = "Todos os motores estao desligados.";
                return report;
            }

            report.LaunchStageIndex = launchStage;

            var launchEngines = new List<EngineSpec>();
            double currentThrust = 0.0;
            double maxThrust = 0.0;
            int srbCount = 0;
            int liquidCount = 0;

            for (int i = 0; i < allEngines.Count; i++)
            {
                EngineSpec e = allEngines[i];
                if (!e.IsEnabled || e.StageIndex != launchStage) continue;

                launchEngines.Add(e);
                currentThrust += e.CurrentThrustAtPressureKN;
                maxThrust += e.MaxThrustAtPressureKN;

                if (e.IsThrottleLocked) srbCount++;
                else liquidCount++;
            }

            report.SrbCount = srbCount;
            report.LiquidCount = liquidCount;
            report.CurrentThrustKN = currentThrust;
            report.MaxPossibleThrustKN = maxThrust;
            report.CurrentTwr = ComputeTwr(currentThrust, totalMassTon, gravityMs2);
            report.MaxPossibleTwr = ComputeTwr(maxThrust, totalMassTon, gravityMs2);
            report.Status = ClassifyTwr(report.CurrentTwr, launchEngines.Count, config);

            PopulateDiagnostics(report, config);
            report.Suggestion = ComputeSrbFirstSuggestion(launchEngines, totalMassTon, gravityMs2, config);

            // Verifica estagios superiores (inverseStage < launchStage) em vacuo contra gravidade de Kerbin (g0)
            // para emitir badge discreto caso algum estagio de insercao tenha TWR critico.
            AnalyzeUpperStages(report, allEngines, stageMassByIndex, launchStage, config);

            return report;
        }

        /// <summary>
        /// Calcula o ajuste otimo de Thrust Limiter priorizando SRBs primeiro (preservando 100% dos liquidos),
        /// arredondando sempre para cima (Math.Ceiling) pela margem conservadora de seguranca.
        /// </summary>
        public static LimiterSuggestion ComputeSrbFirstSuggestion(
            IList<EngineSpec> launchEngines,
            double totalMassTon,
            double gravityMs2,
            TwrConfig config)
        {
            var result = new LimiterSuggestion();
            if (launchEngines == null || launchEngines.Count == 0 || totalMassTon <= 0.0 || gravityMs2 <= 0.0)
            {
                return result;
            }

            if (config == null) config = new TwrConfig();

            double srbMaxThrust = 0.0;
            double liquidMaxThrust = 0.0;
            int srbCount = 0;
            int liquidCount = 0;
            bool anyLimitedBelowMax = false;

            for (int i = 0; i < launchEngines.Count; i++)
            {
                EngineSpec e = launchEngines[i];
                if (!e.IsEnabled) continue;

                if (e.CurrentThrustPercent < 99.5)
                {
                    anyLimitedBelowMax = true;
                }

                if (e.IsThrottleLocked)
                {
                    srbMaxThrust += e.MaxThrustAtPressureKN;
                    srbCount++;
                }
                else
                {
                    liquidMaxThrust += e.MaxThrustAtPressureKN;
                    liquidCount++;
                }
            }

            double totalMaxThrust = srbMaxThrust + liquidMaxThrust;
            if (totalMaxThrust <= 0.0)
            {
                return result;
            }

            double targetTwr = config.EffectiveTargetTwr;
            double requiredThrust = targetTwr * totalMassTon * gravityMs2;

            int srbTargetPct = 100;
            int liquidTargetPct = 100;

            if (totalMaxThrust <= requiredThrust)
            {
                // Mesmo a 100% nao ultrapassa o alvo: se o jogador tiver limitado demais antes, sugere restaurar 100%.
                if (!anyLimitedBelowMax)
                {
                    result.HasSuggestion = false;
                    result.PredictedTwr = ComputeTwr(totalMaxThrust, totalMassTon, gravityMs2);
                    result.Summary = "Empuxo maximo abaixo do alvo — adicione empuxo ou reduza massa.";
                    return result;
                }

                srbTargetPct = 100;
                liquidTargetPct = 100;
            }
            else if (srbCount > 0 && srbMaxThrust > 0.0)
            {
                // Estrategia SRB-first: mantem liquidos em 100% para controle no throttle em voo.
                double minSrbPct = ClampInt((int)System.Math.Ceiling(config.MinSrbLimiterPercent), 5, 100);
                double srbFloorThrust = srbMaxThrust * (minSrbPct / 100.0);
                double neededFromSrb = requiredThrust - liquidMaxThrust;

                if (neededFromSrb >= srbFloorThrust)
                {
                    double rawPct = (neededFromSrb / srbMaxThrust) * 100.0;
                    srbTargetPct = ClampInt((int)System.Math.Ceiling(rawPct), (int)minSrbPct, 100);
                    liquidTargetPct = 100;
                }
                else
                {
                    // Mesmo com SRBs no piso minimo ainda sobra empuxo: trava SRBs no piso e reduz liquidos.
                    srbTargetPct = (int)minSrbPct;
                    if (liquidCount > 0 && liquidMaxThrust > 0.0)
                    {
                        double minLiqPct = ClampInt((int)System.Math.Ceiling(config.MinLiquidLimiterPercent), 5, 100);
                        double neededFromLiquid = requiredThrust - srbFloorThrust;
                        if (neededFromLiquid <= 0.0)
                        {
                            liquidTargetPct = (int)minLiqPct;
                        }
                        else
                        {
                            double rawLiq = (neededFromLiquid / liquidMaxThrust) * 100.0;
                            liquidTargetPct = ClampInt((int)System.Math.Ceiling(rawLiq), (int)minLiqPct, 100);
                        }
                    }
                }
            }
            else
            {
                // Estagio 100% liquido
                int minLiqPct = ClampInt((int)System.Math.Ceiling(config.MinLiquidLimiterPercent), 5, 100);
                double rawLiq = (requiredThrust / liquidMaxThrust) * 100.0;
                liquidTargetPct = ClampInt((int)System.Math.Ceiling(rawLiq), minLiqPct, 100);
            }

            double predictedThrust =
                (srbMaxThrust * (srbTargetPct / 100.0)) +
                (liquidMaxThrust * (liquidTargetPct / 100.0));

            result.HasSrbAdjustment = srbCount > 0;
            result.SuggestedSrbPercent = srbTargetPct;
            result.HasLiquidAdjustment = liquidCount > 0;
            result.SuggestedLiquidPercent = liquidTargetPct;
            result.PredictedTwr = ComputeTwr(predictedThrust, totalMassTon, gravityMs2);

            // Checa se todos os motores ja estao dentro de +/-1% da sugestao
            bool allMatch = true;
            for (int i = 0; i < launchEngines.Count; i++)
            {
                EngineSpec e = launchEngines[i];
                if (!e.IsEnabled) continue;

                int expected = e.IsThrottleLocked ? srbTargetPct : liquidTargetPct;
                if (System.Math.Abs(e.CurrentThrustPercent - expected) > 1.0)
                {
                    allMatch = false;
                    break;
                }
            }

            result.AlreadyOptimal = allMatch;
            result.HasSuggestion = !allMatch;

            if (srbCount > 0 && liquidCount > 0)
            {
                result.Summary = string.Format("SRBs -> {0}% | Liquidos -> {1}%", srbTargetPct, liquidTargetPct);
            }
            else if (srbCount > 0)
            {
                result.Summary = string.Format("SRBs -> {0}%", srbTargetPct);
            }
            else
            {
                result.Summary = string.Format("Motores -> {0}%", liquidTargetPct);
            }

            return result;
        }

        private static void PopulateDiagnostics(VabTwrReport report, TwrConfig config)
        {
            switch (report.Status)
            {
                case TwrStatus.CannotLift:
                    report.Headline = "NAO DECOLA";
                    report.Advice = "TWR < 1.00 — adicione empuxo ou alivie o foguete.";
                    break;
                case TwrStatus.RedLow:
                    report.Headline = "SUBMOTORIZADO";
                    report.Advice = "Perda gravitacional severa na subida. Reforce o estagio 1.";
                    break;
                case TwrStatus.YellowLow:
                    report.Headline = "TWR BAIXO";
                    report.Advice = "Decola, mas sobe lento (mais perda por gravidade).";
                    break;
                case TwrStatus.Green:
                    report.Headline = "PONTO DOCE";
                    report.Advice = "Equilibrio ideal entre gravidade, arrasto e margem de erro.";
                    break;
                case TwrStatus.YellowHigh:
                    report.Headline = "TWR ALTO";
                    report.Advice = "Risco de Max Q / arrasto elevado. Considere aplicar o limiter.";
                    break;
                case TwrStatus.RedHigh:
                    report.Headline = "EXCESSO DE EMPUXO";
                    report.Advice = "Arrasto e estresse aerodinamico altos. Reduza o Thrust Limiter.";
                    break;
                default:
                    report.Headline = "SEM MOTORES";
                    report.Advice = "Adicione motores ao estagio de decolagem.";
                    break;
            }
        }

        private static void AnalyzeUpperStages(
            VabTwrReport report,
            IList<EngineSpec> allEngines,
            IDictionary<int, double> stageMassByIndex,
            int launchStage,
            TwrConfig config)
        {
            if (stageMassByIndex == null || stageMassByIndex.Count == 0)
            {
                return;
            }

            // Agrupa empuxo em vacuo por estagio superior (inverseStage < launchStage)
            var vacuumThrustByStage = new Dictionary<int, double>();
            for (int i = 0; i < allEngines.Count; i++)
            {
                EngineSpec e = allEngines[i];
                if (!e.IsEnabled || e.StageIndex >= launchStage || e.StageIndex < 0) continue;

                double prev;
                vacuumThrustByStage.TryGetValue(e.StageIndex, out prev);
                vacuumThrustByStage[e.StageIndex] = prev + e.CurrentThrustVacuumKN;
            }

            // Ordena do primeiro estagio superior para o ultimo (decrescente em inverseStage)
            var stages = new List<int>(vacuumThrustByStage.Keys);
            stages.Sort((a, b) => b.CompareTo(a));

            for (int i = 0; i < stages.Count; i++)
            {
                int stage = stages[i];
                double stageMass;
                if (!stageMassByIndex.TryGetValue(stage, out stageMass) || stageMass <= 0.0)
                {
                    continue;
                }

                double vacThrust = vacuumThrustByStage[stage];
                double vacTwr = ComputeTwr(vacThrust, stageMass, PhysicsConstants.StandardGravity);
                if (vacTwr > 0.0 && vacTwr < config.UpperStageCriticalTwr)
                {
                    report.UpperStageWarnings.Add(new UpperStageWarning(stage, vacTwr, stageMass, vacThrust));
                }
            }
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}

