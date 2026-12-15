using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.Propulsion
{
    /// <summary>
    /// Analisador puro de TWR no VAB com margem conservadora, validacao de tempo de queima (SRB vs. liquido)
    /// e solver de Thrust Limiter SRB-first.
    /// </summary>
    public static class TwrAnalyzer
    {
        private const int OversizedLiquidFloorPercent = 25;

        /// <summary>
        /// Calcula gravidade local ajustada por altitude: g(h) = g0 * (R / (R + h))^2.
        /// </summary>
        public static double ComputeGravityAtAltitude(double surfaceGravityMs2, double bodyRadiusMeters, double altitudeMeters)
        {
            if (double.IsNaN(surfaceGravityMs2) || double.IsInfinity(surfaceGravityMs2) || surfaceGravityMs2 <= 0.0) return 0.0;
            if (double.IsNaN(bodyRadiusMeters) || double.IsInfinity(bodyRadiusMeters) || bodyRadiusMeters <= 0.0 ||
                double.IsNaN(altitudeMeters) || double.IsInfinity(altitudeMeters) || altitudeMeters <= 0.0)
            {
                return surfaceGravityMs2;
            }

            double ratio = bodyRadiusMeters / (bodyRadiusMeters + altitudeMeters);
            return surfaceGravityMs2 * ratio * ratio;
        }

        /// <summary>
        /// Em KSP: thrust em kN (1000 N) e massa em toneladas metricas (1000 kg) se cancelam diretamente.
        /// </summary>
        public static double ComputeTwr(double thrustKN, double massTon, double gravityMs2)
        {
            if (double.IsNaN(thrustKN) || double.IsInfinity(thrustKN) ||
                double.IsNaN(massTon) || double.IsInfinity(massTon) ||
                double.IsNaN(gravityMs2) || double.IsInfinity(gravityMs2) ||
                massTon <= 0.0 || gravityMs2 <= 0.0 || thrustKN <= 0.0)
            {
                return 0.0;
            }

            return thrustKN / (massTon * gravityMs2);
        }

        public static TwrStatus ClassifyTwr(double twr, int activeEngineCount, TwrConfig config)
        {
            if (double.IsNaN(twr) || double.IsInfinity(twr)) return TwrStatus.NoEngines;
            if (activeEngineCount <= 0) return TwrStatus.NoEngines;
            if (config == null) config = new TwrConfig();

            if (config.Mode == VehicleMode.Aircraft)
            {
                if (twr < 0.25) return TwrStatus.CannotLift;
                if (twr < 0.40) return TwrStatus.YellowLow;
                return TwrStatus.Green;
            }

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
            return Analyze(totalMassTon, gravityMs2, allEngines, stageMassByIndex, config, 0.0);
        }

        public static VabTwrReport Analyze(
            double totalMassTon,
            double gravityMs2,
            IList<EngineSpec> allEngines,
            IDictionary<int, double> stageMassByIndex,
            TwrConfig config,
            double launchStageLiquidPropellantTon)
        {
            if (config == null) config = new TwrConfig();

            double safeMassTon = (double.IsNaN(totalMassTon) || double.IsInfinity(totalMassTon) || totalMassTon <= 0.0) ? 0.0 : totalMassTon;
            double safeGravityMs2 = (double.IsNaN(gravityMs2) || double.IsInfinity(gravityMs2) || gravityMs2 <= 0.0) ? 0.0 : gravityMs2;

            var report = new VabTwrReport
            {
                TotalMassTon = safeMassTon,
                GravityMs2 = safeGravityMs2,
                EffectiveTargetTwr = config.EffectiveTargetTwr
            };

            if (safeMassTon <= 0.0 || safeGravityMs2 <= 0.0 || allEngines == null || allEngines.Count == 0)
            {
                report.Status = TwrStatus.NoEngines;
                report.Headline = "SEM MOTORES";
                report.Advice = "Adicione um motor ativo ao estágio de decolagem.";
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
                report.Advice = "Todos os motores estão desligados.";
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
            report.Burnout = ComputeBurnoutAnalysis(
                launchEngines,
                totalMassTon,
                gravityMs2,
                launchStageLiquidPropellantTon,
                config);
            report.Suggestion = config.Mode == VehicleMode.Aircraft
                ? new LimiterSuggestion
                {
                    HasSuggestion = false,
                    PredictedTwr = report.CurrentTwr,
                    Summary = "Modo Avião: ajuste a potência diretamente no acelerador em voo."
                }
                : ComputeSrbFirstSuggestion(
                    launchEngines,
                    totalMassTon,
                    gravityMs2,
                    config,
                    report.Burnout);

            AnalyzeUpperStages(report, allEngines, stageMassByIndex, launchStage, config);

            return report;
        }

        public static BurnoutAnalysis ComputeBurnoutAnalysis(
            IList<EngineSpec> launchEngines,
            double totalMassTon,
            double gravityMs2,
            double launchStageLiquidPropellantTon,
            TwrConfig config)
        {
            var analysis = new BurnoutAnalysis();
            if (launchEngines == null || launchEngines.Count == 0 || totalMassTon <= 0.0 || gravityMs2 <= 0.0)
            {
                return analysis;
            }

            if (config == null) config = new TwrConfig();

            int srbCount = 0;
            int liquidCount = 0;
            double maxSrbBurn100 = 0.0;
            double maxSrbBurnCurrent = 0.0;
            double totalSrbPropMass = 0.0;
            double totalSrbCurrentThrust = 0.0;
            double totalLiquidMaxFlow = 0.0;
            double totalLiquidCurrentFlow = 0.0;
            double totalLiquidCurrentThrust = 0.0;
            bool anySrbGimbal = false;
            bool anyLiquidGimbal = false;

            for (int i = 0; i < launchEngines.Count; i++)
            {
                EngineSpec e = launchEngines[i];
                if (!e.IsEnabled) continue;

                double pctFrac = e.CurrentThrustPercent / 100.0;

                if (e.IsThrottleLocked)
                {
                    srbCount++;
                    totalSrbCurrentThrust += e.CurrentThrustAtPressureKN;
                    totalSrbPropMass += e.OwnPropellantMassTon;
                    if (e.HasActiveGimbal) anySrbGimbal = true;

                    if (e.MaxMassFlowTonPerSec > 0.0 && e.OwnPropellantMassTon > 0.0)
                    {
                        double burn100 = e.OwnPropellantMassTon / e.MaxMassFlowTonPerSec;
                        if (burn100 > maxSrbBurn100) maxSrbBurn100 = burn100;

                        if (pctFrac > 0.001)
                        {
                            double burnCur = burn100 / pctFrac;
                            if (burnCur > maxSrbBurnCurrent) maxSrbBurnCurrent = burnCur;
                        }
                    }
                }
                else
                {
                    liquidCount++;
                    totalLiquidCurrentThrust += e.CurrentThrustAtPressureKN;
                    totalLiquidMaxFlow += e.MaxMassFlowTonPerSec;
                    totalLiquidCurrentFlow += e.MaxMassFlowTonPerSec * pctFrac;
                    if (e.HasActiveGimbal) anyLiquidGimbal = true;
                }
            }

            analysis.HasMixedStage = srbCount > 0 && liquidCount > 0;
            analysis.SrbBurnTimeAt100Sec = maxSrbBurn100;
            analysis.SrbBurnTimeSec = maxSrbBurnCurrent;

            if (launchStageLiquidPropellantTon > 0.0 && totalLiquidMaxFlow > 0.0)
            {
                analysis.LiquidBurnTimeAt100Sec = launchStageLiquidPropellantTon / totalLiquidMaxFlow;
            }

            if (launchStageLiquidPropellantTon > 0.0 && totalLiquidCurrentFlow > 0.0)
            {
                analysis.LiquidBurnTimeSec = launchStageLiquidPropellantTon / totalLiquidCurrentFlow;
            }

            if (!analysis.HasMixedStage || analysis.SrbBurnTimeSec <= 0.0 || analysis.LiquidBurnTimeSec <= 0.0)
            {
                return analysis;
            }

            if (analysis.SrbBurnTimeSec > analysis.LiquidBurnTimeSec + 1.0)
            {
                // Cenario critico: combustivel liquido acaba enquanto os SRBs ainda estao queimando.
                analysis.LiquidRunsOutBeforeSrb = true;
                double tFirst = analysis.LiquidBurnTimeSec;

                double srbBurned = 0.0;
                for (int i = 0; i < launchEngines.Count; i++)
                {
                    EngineSpec e = launchEngines[i];
                    if (!e.IsEnabled || !e.IsThrottleLocked) continue;

                    double flowCur = e.MaxMassFlowTonPerSec * (e.CurrentThrustPercent / 100.0);
                    double burned = flowCur * tFirst;
                    if (burned > e.OwnPropellantMassTon) burned = e.OwnPropellantMassTon;
                    srbBurned += burned;
                }

                double remainingMass = totalMassTon - launchStageLiquidPropellantTon - srbBurned;
                if (remainingMass < 0.01) remainingMass = 0.01;

                analysis.RemainingTwrAfterFirstBurnout = ComputeTwr(totalSrbCurrentThrust, remainingMass, gravityMs2);
                analysis.RemainingGroupLosesGimbal = !anySrbGimbal;

                analysis.WarningHeadline = analysis.RemainingGroupLosesGimbal
                    ? "RISCO DE QUEDA E PERDA DE CONTROLE"
                    : "LÍQUIDO ACABA ANTES DOS SRBs";

                string gimbalNote = analysis.RemainingGroupLosesGimbal ? " sem gimbal" : string.Empty;
                analysis.WarningDetail = string.Format(
                    "Líquido acaba em ~{0:F0}s enquanto SRBs queimam por ~{1:F0}s (restaria TWR {2:F2}{3}).",
                    analysis.LiquidBurnTimeSec,
                    analysis.SrbBurnTimeSec,
                    analysis.RemainingTwrAfterFirstBurnout,
                    gimbalNote);
            }
            else
            {
                // Cenario saudavel: SRBs acabam antes ou junto do liquido. Confere TWR pos-descarte.
                double tFirst = analysis.SrbBurnTimeSec;
                double liquidBurned = totalLiquidCurrentFlow * tFirst;
                if (liquidBurned > launchStageLiquidPropellantTon) liquidBurned = launchStageLiquidPropellantTon;

                double remainingMass = totalMassTon - totalSrbPropMass - liquidBurned;
                if (remainingMass < 0.01) remainingMass = 0.01;

                analysis.RemainingTwrAfterFirstBurnout = ComputeTwr(totalLiquidCurrentThrust, remainingMass, gravityMs2);
                analysis.RemainingGroupLosesGimbal = !anyLiquidGimbal;

                if (analysis.RemainingTwrAfterFirstBurnout > 0.0 &&
                    analysis.RemainingTwrAfterFirstBurnout < config.MinPostSrbLiquidTwr)
                {
                    analysis.PostSrbLiquidTwrLow = true;
                    analysis.WarningHeadline = "TWR PÓS-SRB BAIXO";
                    analysis.WarningDetail = string.Format(
                        "Após os SRBs (~{0:F0}s), o motor líquido sozinho fica com TWR {1:F2} (< {2:F2}).",
                        analysis.SrbBurnTimeSec,
                        analysis.RemainingTwrAfterFirstBurnout,
                        config.MinPostSrbLiquidTwr);
                }
            }

            return analysis;
        }

        public static LimiterSuggestion ComputeSrbFirstSuggestion(
            IList<EngineSpec> launchEngines,
            double totalMassTon,
            double gravityMs2,
            TwrConfig config)
        {
            return ComputeSrbFirstSuggestion(launchEngines, totalMassTon, gravityMs2, config, null);
        }

        /// <summary>
        /// Calcula o ajuste otimo de Thrust Limiter priorizando SRBs primeiro (preservando 100% dos liquidos),
        /// respeitando t_SRB &lt;= t_Liq em estagios mistos e arredondando para cima pela margem conservadora.
        /// </summary>
        public static LimiterSuggestion ComputeSrbFirstSuggestion(
            IList<EngineSpec> launchEngines,
            double totalMassTon,
            double gravityMs2,
            TwrConfig config,
            BurnoutAnalysis burnout)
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

            int minSrbPct = ClampInt((int)System.Math.Ceiling(config.MinSrbLimiterPercent), 5, 100);
            int minLiqPct = ClampInt((int)System.Math.Ceiling(config.MinLiquidLimiterPercent), 5, 100);

            int srbTargetPct = 100;
            int liquidTargetPct = 100;

            bool hasBurnTimeConstraint =
                burnout != null &&
                burnout.HasMixedStage &&
                burnout.SrbBurnTimeAt100Sec > 0.0 &&
                burnout.LiquidBurnTimeAt100Sec > 0.0;

            if (totalMaxThrust <= requiredThrust)
            {
                if (!anyLimitedBelowMax)
                {
                    result.HasSuggestion = false;
                    result.PredictedTwr = ComputeTwr(totalMaxThrust, totalMassTon, gravityMs2);
                    result.Summary = "Empuxo máximo abaixo do alvo — adicione empuxo ou reduza massa.";
                    return result;
                }

                srbTargetPct = 100;
                liquidTargetPct = 100;
            }
            else if (srbCount > 0 && srbMaxThrust > 0.0)
            {
                if (hasBurnTimeConstraint)
                {
                    // k = t_SRB(100%) / t_Liq(100%). Para t_SRB <= t_Liq, exige srbPct >= k * liquidPct.
                    double k = burnout.SrbBurnTimeAt100Sec / burnout.LiquidBurnTimeAt100Sec;
                    bool solved = false;

                    if (k <= 1.0)
                    {
                        int syncMinSrbAt100 = ClampInt((int)System.Math.Ceiling(100.0 * k), minSrbPct, 100);
                        double srbFloorThrust = srbMaxThrust * (syncMinSrbAt100 / 100.0);
                        double neededFromSrb = requiredThrust - liquidMaxThrust;

                        if (neededFromSrb >= srbFloorThrust)
                        {
                            double rawPct = (neededFromSrb / srbMaxThrust) * 100.0;
                            srbTargetPct = ClampInt((int)System.Math.Ceiling(rawPct), syncMinSrbAt100, 100);
                            liquidTargetPct = 100;
                            solved = true;
                        }
                    }

                    if (!solved)
                    {
                        // Escala sincronizada na fronteira t_SRB == t_Liq (srbPct = k * liquidPct)
                        double denom = liquidMaxThrust + (k * srbMaxThrust);
                        double rawLiq = denom > 0.0 ? (requiredThrust / denom) * 100.0 : 100.0;
                        int candidateLiq = (int)System.Math.Ceiling(rawLiq);
                        int candidateSrb = (int)System.Math.Ceiling(candidateLiq * k);

                        if (candidateSrb < minSrbPct)
                        {
                            candidateSrb = minSrbPct;
                            double neededFromLiq = requiredThrust - (srbMaxThrust * (candidateSrb / 100.0));
                            candidateLiq = neededFromLiq > 0.0
                                ? (int)System.Math.Ceiling((neededFromLiq / liquidMaxThrust) * 100.0)
                                : minLiqPct;
                        }

                        bool violatesSync = (candidateSrb < candidateLiq * k - 0.5) || candidateSrb > 100;
                        bool chokesLiquid = candidateLiq < OversizedLiquidFloorPercent;

                        int clampedLiq = ClampInt(candidateLiq, minLiqPct, 100);
                        int clampedSrb = ClampInt(candidateSrb, minSrbPct, 100);
                        double candidateThrust = (srbMaxThrust * (clampedSrb / 100.0)) + (liquidMaxThrust * (clampedLiq / 100.0));
                        double candidateTwr = ComputeTwr(candidateThrust, totalMassTon, gravityMs2);

                        if (violatesSync || chokesLiquid || candidateTwr > config.YellowHighMax)
                        {
                            result.HasSuggestion = false;
                            result.IsOversizedForLimiter = true;
                            result.PredictedTwr = candidateTwr;
                            result.Summary = "Estágio superdimensionado para Thrust Limiter — troque por um motor menor ou remova os SRBs (limitar mais faria o líquido acabar antes dos SRBs).";
                            return result;
                        }

                        srbTargetPct = clampedSrb;
                        liquidTargetPct = clampedLiq;
                    }
                }
                else
                {
                    // Sem dados de tempo de queima (ou estagio 100% SRB): logica SRB-first classica.
                    double srbFloorThrust = srbMaxThrust * (minSrbPct / 100.0);
                    double neededFromSrb = requiredThrust - liquidMaxThrust;

                    if (neededFromSrb >= srbFloorThrust)
                    {
                        double rawPct = (neededFromSrb / srbMaxThrust) * 100.0;
                        srbTargetPct = ClampInt((int)System.Math.Ceiling(rawPct), minSrbPct, 100);
                        liquidTargetPct = 100;
                    }
                    else
                    {
                        srbTargetPct = minSrbPct;
                        if (liquidCount > 0 && liquidMaxThrust > 0.0)
                        {
                            double neededFromLiquid = requiredThrust - srbFloorThrust;
                            if (neededFromLiquid <= 0.0)
                            {
                                liquidTargetPct = minLiqPct;
                            }
                            else
                            {
                                double rawLiq = (neededFromLiquid / liquidMaxThrust) * 100.0;
                                liquidTargetPct = ClampInt((int)System.Math.Ceiling(rawLiq), minLiqPct, 100);
                            }
                        }
                    }
                }
            }
            else
            {
                // Estagio 100% liquido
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
                result.Summary = string.Format("SRBs -> {0}% | Líquidos -> {1}%", srbTargetPct, liquidTargetPct);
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
            if (config != null && config.Mode == VehicleMode.Aircraft)
            {
                bool inFlightAltitude = config.AltitudeMeters > 500.0;
                switch (report.Status)
                {
                    case TwrStatus.CannotLift:
                        if (inFlightAltitude && report.CurrentThrustKN <= 0.01)
                        {
                            report.Headline = "SEM AR / FLAMEOUT";
                            report.Advice = "Motores a jato não geram empuxo nesta altitude — requer motor foguete/RAPIER.";
                        }
                        else if (inFlightAltitude)
                        {
                            report.Headline = "EMPUXO FRACO";
                            report.Advice = "TWR < 0.25 nesta altitude — difícil sustentar velocidade ou subir.";
                        }
                        else
                        {
                            report.Headline = "EMPUXO INSUFICIENTE";
                            report.Advice = "TWR < 0.25 — difícil acelerar na pista mesmo com boa sustentação.";
                        }
                        break;
                    case TwrStatus.YellowLow:
                        if (inFlightAltitude)
                        {
                            report.Headline = "CRUZEIRO LEVE";
                            report.Advice = "Mantém voo nivelado nesta altitude, mas com pouca sobra para subir.";
                        }
                        else
                        {
                            report.Headline = "PISTA LONGA";
                            report.Advice = "Decola horizontalmente, mas exige pista longa e boa área de asa.";
                        }
                        break;
                    case TwrStatus.Green:
                        if (report.CurrentTwr >= 1.0)
                        {
                            report.Headline = inFlightAltitude ? "EMPUXO SOBRANDO" : "ALTA PERFORMANCE";
                            report.Advice = inFlightAltitude
                                ? "TWR ≥ 1.00 nesta altitude — acelera forte mesmo em subida íngreme."
                                : "TWR ≥ 1.00 — potência de caça (capaz de acelerar subindo na vertical).";
                        }
                        else
                        {
                            report.Headline = inFlightAltitude ? "CRUZEIRO FORTE" : "CRUZEIRO / SSTO";
                            report.Advice = inFlightAltitude
                                ? "Boa aceleração e sustentação de subida nesta altitude."
                                : "Boa relação empuxo/peso para decolagem horizontal na pista.";
                        }
                        break;
                    default:
                        report.Headline = "SEM MOTORES";
                        report.Advice = "Adicione motores ativos ao avião.";
                        break;
                }
                return;
            }

            switch (report.Status)
            {
                case TwrStatus.CannotLift:
                    report.Headline = "NÃO DECOLA";
                    report.Advice = "TWR < 1.00 — adicione empuxo ou alivie o foguete.";
                    break;
                case TwrStatus.RedLow:
                    report.Headline = "SUBMOTORIZADO";
                    report.Advice = "Perda gravitacional severa na subida. Reforce o estágio 1.";
                    break;
                case TwrStatus.YellowLow:
                    report.Headline = "TWR BAIXO";
                    report.Advice = "Decola, mas sobe lento (mais perda por gravidade).";
                    break;
                case TwrStatus.Green:
                    report.Headline = "PONTO DOCE";
                    report.Advice = "Equilíbrio ideal entre gravidade, arrasto e margem de erro.";
                    break;
                case TwrStatus.YellowHigh:
                    report.Headline = "TWR ALTO";
                    report.Advice = "Risco de Max Q / arrasto elevado. Considere ajustar o limiter.";
                    break;
                case TwrStatus.RedHigh:
                    report.Headline = "EXCESSO DE EMPUXO";
                    report.Advice = "Arrasto e estresse aerodinâmico altos. Reduza o empuxo ou o motor.";
                    break;
                default:
                    report.Headline = "SEM MOTORES";
                    report.Advice = "Adicione motores ao estágio de decolagem.";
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

            var vacuumThrustByStage = new Dictionary<int, double>();
            for (int i = 0; i < allEngines.Count; i++)
            {
                EngineSpec e = allEngines[i];
                if (!e.IsEnabled || e.StageIndex >= launchStage || e.StageIndex < 0) continue;

                double prev;
                vacuumThrustByStage.TryGetValue(e.StageIndex, out prev);
                vacuumThrustByStage[e.StageIndex] = prev + e.CurrentThrustVacuumKN;
            }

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
