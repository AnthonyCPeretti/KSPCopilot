using System.Collections.Generic;
using KSPCopilot.Math.Propulsion;
using Xunit;

namespace KSPCopilot.Math.Tests
{
    public class TwrAnalyzerTests
    {
        private static readonly double KerbinG = PhysicsConstants.StandardGravity;

        [Fact]
        public void ComputeTwr_KerbinStandard_ReturnsExpectedValue()
        {
            // 150 kN / (10 t * 9.80665) ~= 1.52957
            double twr = TwrAnalyzer.ComputeTwr(150.0, 10.0, KerbinG);
            Assert.Equal(1.52957, twr, precision: 4);
        }

        [Fact]
        public void ComputeGravityAtAltitude_IncreasesRadiusReducesGravity()
        {
            double g0 = KerbinG;
            double g70km = TwrAnalyzer.ComputeGravityAtAltitude(g0, 600000.0, 70000.0);
            // (600/670)^2 * 9.80665 ~= 7.8646
            Assert.InRange(g70km, 7.85, 7.88);
        }

        [Fact]
        public void Analyze_MixedSrbAndLiquidOverpowered_PrioritizesLimitingSrbsFirst()
        {
            // Massa 20 t, g = 9.80665 -> peso ~= 196.133 kN
            // Target 1.50 + 5% margem = 1.575 -> empuxo alvo ~= 308.91 kN
            // Liquido central = 168 kN (100%), 2x SRB = 200 kN cada (total 400 kN) -> TWR atual = 568 / 196.133 = 2.896 (RedHigh)
            // Precisa de SRB: 308.91 - 168 = 140.91 kN => 140.91 / 400 = 35.22% -> Ceiling = 36%
            // Liquido deve permanecer 100%!
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "LV-T45 Swivel", 2, isThrottleLocked: false, isEnabled: true, 168.0, 215.0, 100.0),
                new EngineSpec(1, "BACC Thumper", 2, isThrottleLocked: true, isEnabled: true, 200.0, 250.0, 100.0),
                new EngineSpec(2, "BACC Thumper", 2, isThrottleLocked: true, isEnabled: true, 200.0, 250.0, 100.0)
            };

            var config = new TwrConfig { TargetTwr = 1.50, SafetyMarginPercent = 5.0 };
            VabTwrReport report = TwrAnalyzer.Analyze(20.0, KerbinG, engines, null, config);

            Assert.Equal(TwrStatus.RedHigh, report.Status);
            Assert.True(report.Suggestion.HasSuggestion);
            Assert.Equal(36, report.Suggestion.SuggestedSrbPercent);
            Assert.Equal(100, report.Suggestion.SuggestedLiquidPercent);
            Assert.True(report.Suggestion.PredictedTwr >= config.EffectiveTargetTwr);
        }

        [Fact]
        public void Analyze_MixedSrbExceedsTargetEvenAtFloor_CapsSrbAtFloorAndLimitsLiquid()
        {
            // Massa 10 t -> peso = 98.0665 kN; alvo 1.575 -> empuxo alvo = 154.45 kN
            // 2x SRBs gigantes = 400 kN total; piso 20% = 80 kN
            // Liquido = 150 kN; precisa de 154.45 - 80 = 74.45 kN -> 74.45 / 150 = 49.63% -> Ceiling = 50%
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Mainsail", 1, isThrottleLocked: false, isEnabled: true, 150.0, 180.0, 100.0),
                new EngineSpec(1, "Kickback", 1, isThrottleLocked: true, isEnabled: true, 200.0, 250.0, 100.0),
                new EngineSpec(2, "Kickback", 1, isThrottleLocked: true, isEnabled: true, 200.0, 250.0, 100.0)
            };

            var config = new TwrConfig { TargetTwr = 1.50, SafetyMarginPercent = 5.0, MinSrbLimiterPercent = 20.0 };
            VabTwrReport report = TwrAnalyzer.Analyze(10.0, KerbinG, engines, null, config);

            Assert.True(report.Suggestion.HasSuggestion);
            Assert.Equal(20, report.Suggestion.SuggestedSrbPercent);
            Assert.Equal(50, report.Suggestion.SuggestedLiquidPercent);
            Assert.True(report.Suggestion.PredictedTwr >= config.EffectiveTargetTwr);
        }

        [Fact]
        public void Analyze_PureLiquidOverpowered_RoundsUpConservatively()
        {
            // Massa 10 t -> peso = 98.0665 kN; alvo 1.50 sem margem -> empuxo alvo = 147.10 kN
            // Motor 200 kN -> 147.10 / 200 = 73.55% -> Ceiling = 74%
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Reliant", 1, isThrottleLocked: false, isEnabled: true, 200.0, 240.0, 100.0)
            };

            var config = new TwrConfig { TargetTwr = 1.50, SafetyMarginPercent = 0.0 };
            VabTwrReport report = TwrAnalyzer.Analyze(10.0, KerbinG, engines, null, config);

            Assert.Equal(TwrStatus.YellowHigh, report.Status);
            Assert.True(report.Suggestion.HasSuggestion);
            Assert.Equal(74, report.Suggestion.SuggestedLiquidPercent);
            Assert.True(report.Suggestion.PredictedTwr >= 1.50);
        }

        [Fact]
        public void Analyze_UnderpoweredAt100Percent_CannotLiftAndNoLimiterSuggestion()
        {
            // Massa 30 t, empuxo 200 kN -> TWR ~= 0.68
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Swivel", 0, isThrottleLocked: false, isEnabled: true, 200.0, 240.0, 100.0)
            };

            VabTwrReport report = TwrAnalyzer.Analyze(30.0, KerbinG, engines, null, new TwrConfig());

            Assert.Equal(TwrStatus.CannotLift, report.Status);
            Assert.False(report.Suggestion.HasSuggestion);
        }

        [Fact]
        public void Analyze_OverLimitedByPlayerBelowSweetSpot_SuggestsRaisingTo100()
        {
            // Motor 140 kN em 10 t (max TWR 1.43 < 1.575), mas jogador deixou em 50% (TWR 0.71)
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Swivel", 0, isThrottleLocked: false, isEnabled: true, 140.0, 180.0, 50.0)
            };

            VabTwrReport report = TwrAnalyzer.Analyze(10.0, KerbinG, engines, null, new TwrConfig());

            Assert.Equal(TwrStatus.CannotLift, report.Status);
            Assert.True(report.Suggestion.HasSuggestion);
            Assert.Equal(100, report.Suggestion.SuggestedLiquidPercent);
        }

        [Fact]
        public void Analyze_UpperStageCriticalVacuumTwr_EmitsWarningBadge()
        {
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Booster", 2, isThrottleLocked: false, isEnabled: true, 300.0, 340.0, 100.0),
                new EngineSpec(1, "Terrier", 1, isThrottleLocked: false, isEnabled: true, 15.0, 60.0, 100.0)
            };

            // Estagio 1 superior pesa 12 t -> TWR vac = 60 / (12 * 9.80665) ~= 0.51 (< 0.70)
            var stageMass = new Dictionary<int, double>
            {
                { 2, 20.0 },
                { 1, 12.0 }
            };

            VabTwrReport report = TwrAnalyzer.Analyze(20.0, KerbinG, engines, stageMass, new TwrConfig());

            Assert.Equal(2, report.LaunchStageIndex);
            Assert.Equal(TwrStatus.Green, report.Status);
            Assert.Single(report.UpperStageWarnings);
            Assert.Equal(1, report.UpperStageWarnings[0].StageIndex);
            Assert.InRange(report.UpperStageWarnings[0].VacuumTwr, 0.50, 0.52);
        }

        [Fact]
        public void Analyze_MammothPlusKickbacksAt20And34_DetectsLiquidBurnoutBeforeSrbAndGimbalLoss()
        {
            // Cenario real do teste em voo: 95.62 t, Mammoth em 34% (tanque liquido 30 t, fluxo 1.3 t/s => ~68s),
            // 2x Kickbacks em 20% (19.5 t cada, fluxo 0.31 t/s => ~314s cada), SRBs sem gimbal.
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Mammoth", 3, false, true, 3746.0, 4000.0, 34.0, 1.30, 0.0, hasActiveGimbal: true),
                new EngineSpec(1, "Kickback", 3, true, true, 594.0, 670.0, 20.0, 0.31, 19.5, hasActiveGimbal: false),
                new EngineSpec(2, "Kickback", 3, true, true, 594.0, 670.0, 20.0, 0.31, 19.5, hasActiveGimbal: false)
            };

            VabTwrReport report = TwrAnalyzer.Analyze(95.62, KerbinG, engines, null, new TwrConfig(), launchStageLiquidPropellantTon: 30.0);

            Assert.True(report.Burnout.HasMixedStage);
            Assert.True(report.Burnout.LiquidRunsOutBeforeSrb);
            Assert.True(report.Burnout.RemainingGroupLosesGimbal);
            Assert.True(report.Burnout.RemainingTwrAfterFirstBurnout < 1.0);
            Assert.False(string.IsNullOrEmpty(report.Burnout.WarningHeadline));
            Assert.True(report.Suggestion.IsOversizedForLimiter);
            Assert.False(report.Suggestion.HasSuggestion);
        }

        [Fact]
        public void Analyze_WellProportionedMixedStage_RespectsDynamicBurnTimeFloorForSrbs()
        {
            // Foguete equilibrado: 40 t, liquido central 300 kN (tanque 24 t, fluxo 0.20 t/s => 120s a 100%),
            // 2x SRBs 250 kN cada (9 t SolidFuel cada, fluxo 0.15 t/s => 60s a 100%).
            // k = 60 / 120 = 0.50 -> SRB nao pode cair abaixo de 50% com liquido em 100%!
            // Peso = 40 * 9.80665 = 392.27 kN; alvo 1.575 => F_req = 617.82 kN
            // Needed from SRB = 617.82 - 300 = 317.82 kN / 500 kN = 63.56% -> 64% (>= 50% floor, t_SRB ~= 94s <= 120s!)
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Mainsail", 2, false, true, 300.0, 340.0, 100.0, 0.20, 0.0, hasActiveGimbal: true),
                new EngineSpec(1, "Thumper", 2, true, true, 250.0, 300.0, 100.0, 0.15, 9.0, hasActiveGimbal: false),
                new EngineSpec(2, "Thumper", 2, true, true, 250.0, 300.0, 100.0, 0.15, 9.0, hasActiveGimbal: false)
            };

            VabTwrReport report = TwrAnalyzer.Analyze(40.0, KerbinG, engines, null, new TwrConfig(), launchStageLiquidPropellantTon: 24.0);

            Assert.False(report.Burnout.LiquidRunsOutBeforeSrb);
            Assert.True(report.Suggestion.HasSuggestion);
            Assert.False(report.Suggestion.IsOversizedForLimiter);
            Assert.Equal(64, report.Suggestion.SuggestedSrbPercent);
            Assert.Equal(100, report.Suggestion.SuggestedLiquidPercent);
            Assert.True(report.Suggestion.PredictedTwr >= 1.575);
        }

        [Fact]
        public void Analyze_PostSrbBurnoutWeakLiquidEngine_EmitsPostSrbLowTwrWarning()
        {
            // SRBs acabam em 40s (antes do liquido de 120s), mas motor liquido central de 200 kN
            // sobrando com ~30 t de nave fica com TWR ~= 0.68 (< 1.10) -> alerta de TWR pos-SRB baixo.
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Swivel", 2, false, true, 200.0, 240.0, 100.0, 0.10, 0.0, hasActiveGimbal: true),
                new EngineSpec(1, "Hammer", 2, true, true, 250.0, 300.0, 100.0, 0.15, 6.0, hasActiveGimbal: false),
                new EngineSpec(2, "Hammer", 2, true, true, 250.0, 300.0, 100.0, 0.15, 6.0, hasActiveGimbal: false)
            };

            VabTwrReport report = TwrAnalyzer.Analyze(46.0, KerbinG, engines, null, new TwrConfig(), launchStageLiquidPropellantTon: 12.0);

            Assert.False(report.Burnout.LiquidRunsOutBeforeSrb);
            Assert.True(report.Burnout.PostSrbLiquidTwrLow);
            Assert.False(report.Burnout.RemainingGroupLosesGimbal);
            Assert.Equal("TWR PÓS-SRB BAIXO", report.Burnout.WarningHeadline);
        }

        [Fact]
        public void Analyze_AircraftModeJetFighter_ClassifiesTwr105AsHighPerformanceWithoutRocketLimiter()
        {
            // Cenario XF-119 no SPH: 16.47 t, 2x Panther = 170 kN -> TWR ~1.05
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Panther", 1, false, true, 85.0, 0.0, 100.0),
                new EngineSpec(1, "Panther", 1, false, true, 85.0, 0.0, 100.0)
            };
            var config = new TwrConfig { Mode = VehicleMode.Aircraft };
            VabTwrReport report = TwrAnalyzer.Analyze(16.47, KerbinG, engines, null, config);

            Assert.Equal(TwrStatus.Green, report.Status);
            Assert.Equal("ALTA PERFORMANCE", report.Headline);
            Assert.False(report.Suggestion.HasSuggestion);
        }

        [Fact]
        public void Analyze_AircraftMode_At10KmAltitude_UsesCruiseLabelNotRunway()
        {
            var engines = new List<EngineSpec>
            {
                new EngineSpec(1, "Panther L", 1, false, true, 100.0, 24.15, 24.15, 0.0, 0.0, true),
                new EngineSpec(2, "Panther R", 1, false, true, 100.0, 24.15, 24.15, 0.0, 0.0, true)
            };

            var config = new TwrConfig
            {
                Mode = VehicleMode.Aircraft,
                AltitudeMeters = 10000.0
            };

            VabTwrReport report = TwrAnalyzer.Analyze(16.47, PhysicsConstants.StandardGravity, engines, null, config);

            Assert.Equal(TwrStatus.YellowLow, report.Status);
            Assert.Equal("CRUZEIRO LEVE", report.Headline);
            Assert.DoesNotContain("pista", report.Advice, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}

