using System.Collections.Generic;
using KSPCopilot.Math.Aerodynamics;
using KSPCopilot.Math.Propulsion;
using KSPCopilot.Math.LandingGear;
using Xunit;

namespace KSPCopilot.Math.Tests
{
    public sealed class NumericalStabilityBoundaryTests
    {
        [Fact]
        public void AeroDragRanker_NaNPositiveInfinityInputs_DoNotPoisonEmaOrImpulse()
        {
            var ranker = new AeroDragRanker();

            // NaN and PositiveInfinity in DragKN are filtered out (DragKN <= 0.0 check)
            // Only the normal part with positive DragKN should be tracked
            var samples = new List<PartDragSample>
            {
                new PartDragSample(1, "NaN Part", double.NaN),
                new PartDragSample(2, "Inf Part", double.PositiveInfinity),
                new PartDragSample(3, "Normal Part", 10.0)
            };

            ranker.Update(samples, totalDragKN: double.NaN, dtSec: double.PositiveInfinity);
            ranker.Update(samples, totalDragKN: 100.0, dtSec: 1.0);

            // Only 1 part (Normal Part) has DragKN > 0, so TopCount should be 1
            Assert.Equal(1, ranker.TopCount);
            Assert.Equal(3, ranker.GetTop(0).PartKey);
            Assert.False(double.IsNaN(ranker.GetTop(0).SharePercent));
            Assert.False(double.IsInfinity(ranker.GetTop(0).SharePercent));

            string worstTitle;
            double worstImpulse;
            ranker.GetWorstCumulativePart(out worstTitle, out worstImpulse);
            Assert.False(double.IsNaN(worstImpulse));
            Assert.False(double.IsInfinity(worstImpulse));
        }

        [Fact]
        public void AeroDragRanker_ZeroDtSec_IsSafeNoOp()
        {
            var ranker = new AeroDragRanker();
            var samples = new List<PartDragSample>
            {
                new PartDragSample(1, "Part A", 50.0)
            };

            // Zero or negative dtSec should be a no-op
            ranker.Update(samples, totalDragKN: 50.0, dtSec: 0.0);
            Assert.Equal(0, ranker.TopCount);

            ranker.Update(samples, totalDragKN: 50.0, dtSec: -1.0);
            Assert.Equal(0, ranker.TopCount);

            // Positive dtSec should work normally
            ranker.Update(samples, totalDragKN: 50.0, dtSec: 1.0);
            Assert.Equal(1, ranker.TopCount);
            Assert.Equal(1, ranker.GetTop(0).PartKey);
        }

        [Fact]
        public void AeroDragRanker_MoreThan256DistinctPartKeys_DoesNotThrowAndPreservesFiniteTop3()
        {
            var ranker = new AeroDragRanker();
            var samples = new List<PartDragSample>();

            // Add 300 distinct parts
            for (int i = 1; i <= 300; i++)
            {
                samples.Add(new PartDragSample(i, "Part " + i, 1.0 + (i % 10)));
            }

            ranker.Update(samples, totalDragKN: 500.0, dtSec: 1.0);

            Assert.Equal(3, ranker.TopCount);
            Assert.False(double.IsNaN(ranker.GetTop(0).SharePercent));
            Assert.False(double.IsInfinity(ranker.GetTop(0).SharePercent));
            Assert.False(double.IsNaN(ranker.GetTop(1).SharePercent));
            Assert.False(double.IsInfinity(ranker.GetTop(1).SharePercent));
            Assert.False(double.IsNaN(ranker.GetTop(2).SharePercent));
            Assert.False(double.IsInfinity(ranker.GetTop(2).SharePercent));
        }

        [Fact]
        public void DvLossIntegrator_NaNInfinityInputs_DoNotPoisonState()
        {
            var integrator = new DvLossIntegrator();

            // Establish a clean baseline first
            integrator.Step(1.0, 9.8, 90.0, 20.0, 10.0, 15.0, 5.0, 18.5, true);
            double baseGrav = integrator.State.GravityLossMs;
            double baseDrag = integrator.State.DragLossMs;
            double baseSteer = integrator.State.SteeringLossMs;
            double basePeakQ = integrator.State.PeakDynamicPressureKpa;

            // Invalid dtSec (NaN / Infinity) must be a complete no-op
            integrator.Step(double.NaN, 9.8, 90.0, 20.0, 10.0, 15.0, 5.0, 99.0, true);
            integrator.Step(double.PositiveInfinity, 9.8, 90.0, 20.0, 10.0, 15.0, 5.0, 99.0, true);
            Assert.Equal(baseGrav, integrator.State.GravityLossMs, 6);
            Assert.Equal(baseDrag, integrator.State.DragLossMs, 6);
            Assert.Equal(baseSteer, integrator.State.SteeringLossMs, 6);
            Assert.Equal(basePeakQ, integrator.State.PeakDynamicPressureKpa, 6);

            // NaN / Infinity in every telemetry channel must never poison state
            integrator.Step(1.0, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, true);
            integrator.Step(1.0, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, true);
            Assert.Equal(baseGrav, integrator.State.GravityLossMs, 6);
            Assert.Equal(baseDrag, integrator.State.DragLossMs, 6);
            Assert.Equal(baseSteer, integrator.State.SteeringLossMs, 6);
            Assert.Equal(basePeakQ, integrator.State.PeakDynamicPressureKpa, 6);
        }

        [Fact]
        public void DvLossIntegrator_Freeze_StopsFurtherAccumulation()
        {
            var integrator = new DvLossIntegrator();
            integrator.Step(2.0, 9.8, 90.0, 20.0, 10.0, 15.0, 0.0, 18.5, true);

            double gravityBefore = integrator.State.GravityLossMs;
            double dragBefore = integrator.State.DragLossMs;
            double steeringBefore = integrator.State.SteeringLossMs;
            double peakBefore = integrator.State.PeakDynamicPressureKpa;

            integrator.Freeze();

            // After freeze, further steps should not change state
            integrator.Step(5.0, 9.8, 90.0, 50.0, 10.0, 30.0, 45.0, 40.0, true);

            Assert.Equal(gravityBefore, integrator.State.GravityLossMs, 6);
            Assert.Equal(dragBefore, integrator.State.DragLossMs, 6);
            Assert.Equal(steeringBefore, integrator.State.SteeringLossMs, 6);
            Assert.Equal(peakBefore, integrator.State.PeakDynamicPressureKpa, 6);
            Assert.True(integrator.State.IsFrozen);
        }

        [Fact]
        public void TwrAnalyzer_ComputeTwr_NaNInfinityZeroMassZeroGravity_ReturnsZero()
        {
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(double.NaN, 10.0, 9.80665));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(double.PositiveInfinity, 10.0, 9.80665));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, double.NaN, 9.80665));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, double.PositiveInfinity, 9.80665));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, 10.0, double.NaN));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, 10.0, double.PositiveInfinity));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, 0.0, 9.80665));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(150.0, 10.0, 0.0));
            Assert.Equal(0.0, TwrAnalyzer.ComputeTwr(0.0, 10.0, 9.80665));
        }

        [Fact]
        public void TwrAnalyzer_ComputeGravityAtAltitude_NaNInfinityZeroGravity_ReturnsZero()
        {
            // NaN/Infinity surfaceGravity returns 0.0 (first check in method)
            Assert.Equal(0.0, TwrAnalyzer.ComputeGravityAtAltitude(double.NaN, 600000.0, 70000.0));
            Assert.Equal(0.0, TwrAnalyzer.ComputeGravityAtAltitude(double.PositiveInfinity, 600000.0, 70000.0));
            
            // NaN/Infinity bodyRadiusMeters or altitudeMeters returns surfaceGravityMs2 (second check)
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, double.NaN, 70000.0));
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, double.PositiveInfinity, 70000.0));
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, 600000.0, double.NaN));
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, 600000.0, double.PositiveInfinity));
            
            // Zero surfaceGravity returns 0.0
            Assert.Equal(0.0, TwrAnalyzer.ComputeGravityAtAltitude(0.0, 600000.0, 70000.0));
            
            // Zero bodyRadiusMeters or altitudeMeters returns surfaceGravityMs2 (no altitude adjustment)
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, 0.0, 70000.0));
            Assert.Equal(9.80665, TwrAnalyzer.ComputeGravityAtAltitude(9.80665, 600000.0, 0.0));
        }

        [Fact]
        public void TwrAnalyzer_Analyze_ZeroMassAndNaNGravity_ProducesFiniteTwr()
        {
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Test", 0, false, true, 150.0, 200.0, 100.0)
            };

            var config = new TwrConfig();

            // Zero mass triggers early return with NoEngines status (totalMassTon <= 0.0 check)
            var report1 = TwrAnalyzer.Analyze(0.0, 9.80665, engines, null, config);
            Assert.Equal(TwrStatus.NoEngines, report1.Status);
            Assert.Equal(0.0, report1.CurrentTwr);
            Assert.False(double.IsNaN(report1.CurrentTwr));
            Assert.False(double.IsInfinity(report1.CurrentTwr));

            // NaN gravity produces NoEngines with finite TWR and sanitized GravityMs2 (0.0)
            var report2 = TwrAnalyzer.Analyze(10.0, double.NaN, engines, null, config);
            Assert.Equal(0.0, report2.CurrentTwr);
            Assert.Equal(0.0, report2.GravityMs2);
            Assert.False(double.IsNaN(report2.CurrentTwr));
            Assert.False(double.IsInfinity(report2.CurrentTwr));
            Assert.Equal(TwrStatus.NoEngines, report2.Status);
        }

        [Fact]
        public void TwrAnalyzer_Analyze_MixedSrbLiquidEqualBurnTimes_DoesNotTriggerFalseLiquidRunsOutBeforeSrb()
        {
            // Equal burn times at 100%: SRB 60s, Liquid 60s -> k = 1.0
            // Liquid at 100%, SRB at 50% -> t_SRB = 120s, t_Liq = 60s -> SRB burns longer
            // But at equal limiter (both 100%), they should burn out together
            var engines = new List<EngineSpec>
            {
                new EngineSpec(0, "Liquid", 0, false, true, 300.0, 340.0, 100.0, 0.20, 0.0, hasActiveGimbal: true),
                new EngineSpec(1, "SRB", 0, true, true, 250.0, 300.0, 100.0, 0.15, 9.0, hasActiveGimbal: false)
            };

            var config = new TwrConfig();
            var report = TwrAnalyzer.Analyze(40.0, 9.80665, engines, null, config, launchStageLiquidPropellantTon: 12.0);

            // At 100% both, burn times are equal, so LiquidRunsOutBeforeSrb should be false
            Assert.False(report.Burnout.LiquidRunsOutBeforeSrb);
        }

        [Fact]
        public void GearAnalyzer_ZeroTrackWidth_ProducesFiniteTipOverAngle()
        {
            // Coincident main wheels at LateralOffsetMeters == 0
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.0, 0.0, -1.3, 0.0, 0.0, true, true, true, 30.0),
                new GearUnitSpec(2, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, 0.0, -1.3, 0.0, 0.0, false, false, true, 100.0),
                new GearUnitSpec(3, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, 0.0, -1.3, 0.0, 0.0, false, false, true, 100.0)
            };

            var input = new GearInspectionInput(true, 15.0, 9.80665, units: units);
            var report = GearAnalyzer.Analyze(input);

            Assert.Equal(GearLayoutType.Tricycle, report.Layout);
            Assert.False(double.IsNaN(report.TipOverAngleDeg));
            Assert.False(double.IsInfinity(report.TipOverAngleDeg));
            // Zero track width should give 0° tip-over angle (Danger)
            Assert.Equal(GearSeverity.Danger, report.Checks.Find(c => c.Id == "track").Severity);
        }

        [Fact]
        public void GearAnalyzer_LowGravityMun_LowersStaticLoadRatioProportionallyVsKerbin()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Main L", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0,
                    0.8, 0.0, -2.5, 0.0, 0.0, false, false, false, 0.0),
                new GearUnitSpec(2, "Main R", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0,
                    -0.8, 0.0, -2.5, 0.0, 0.0, false, false, false, 0.0)
            };

            var inputKerbin = new GearInspectionInput(
                isSph: false,
                vesselMassTons: 12.0,
                gravityMs2: 9.80665,
                lowestEngineYBelowComMeters: -2.8,
                units: units);

            var inputMun = new GearInspectionInput(
                isSph: false,
                vesselMassTons: 12.0,
                gravityMs2: 1.63,
                lowestEngineYBelowComMeters: -2.8,
                units: units);

            var reportKerbin = GearAnalyzer.Analyze(inputKerbin);
            var reportMun = GearAnalyzer.Analyze(inputMun);

            // Mun gravity is 1.63/9.80665 ≈ 0.166 of Kerbin
            // Static load ratio should scale proportionally
            double expectedRatio = 1.63 / 9.80665;
            Assert.Equal(reportKerbin.StaticLoadRatio * expectedRatio, reportMun.StaticLoadRatio, 4);
        }

        [Fact]
        public void GearAnalyzer_TaildraggerSphLayout_ClassifiesAsTaildragger()
        {
            // Main wheels forward of CoM, auxiliary wheel aft of CoM
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Tail Wheel", GearUnitKind.RetractableOrFixedWheel, 5.0, 5600.0, 2000.0,
                    -4.0, 0.0, -1.3, 0.0, 0.0, true, true, true, 30.0),
                new GearUnitSpec(2, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    1.0, -1.5, -1.3, 0.0, 0.0, false, false, true, 100.0),
                new GearUnitSpec(3, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    1.0, 1.5, -1.3, 0.0, 0.0, false, false, true, 100.0)
            };

            var input = new GearInspectionInput(true, 12.0, 9.80665, units: units);
            var report = GearAnalyzer.Analyze(input);

            Assert.Equal(GearLayoutType.Taildragger, report.Layout);
        }
    }
}