using System.Collections.Generic;
using KSPCopilot.Math.LandingGear;
using Xunit;

namespace KSPCopilot.Math.Tests
{
    public class LandingGearTests
    {
        [Fact]
        public void Analyze_EmptyVessel_ReturnsNoneAndGood()
        {
            var input = new GearInspectionInput(isSph: true, vesselMassTons: 10.0, units: new List<GearUnitSpec>());
            var report = GearAnalyzer.Analyze(input);

            Assert.Equal(0, report.UnitCount);
            Assert.Equal(GearLayoutType.None, report.Layout);
            Assert.Equal(GearSeverity.Good, report.OverallSeverity);
        }

        [Fact]
        public void Analyze_HealthySphTricycle_Xf119Profile_ReturnsAllGood()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "LY-10 Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.8, 0.0, -1.45, 0.0, 0.0, true, true, true, 50.0),
                new GearUnitSpec(2, "LY-35 Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.2, -1.6, -1.30, 0.0, 0.0, true, false, true, 80.0),
                new GearUnitSpec(3, "LY-35 Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.2, 1.6, -1.30, 0.0, 0.0, true, false, true, 80.0)
            };

            var input = new GearInspectionInput(
                isSph: true,
                vesselMassTons: 16.47,
                gravityMs2: 9.80665,
                lowestAftPartYBelowComMeters: -0.1,
                lowestAftPartForwardOffsetMeters: -5.5,
                vesselLengthMeters: 12.0,
                units: units);

            var report = GearAnalyzer.Analyze(input);

            Assert.Equal(GearLayoutType.Tricycle, report.Layout);
            Assert.Equal(GearSeverity.Good, report.OverallSeverity);
            Assert.Empty(report.SuggestedFixes);
            Assert.True(report.RunwayPitchDeg > 0.0);
            Assert.True(report.TailstrikeMarginDeg > 10.0);
        }

        [Fact]
        public void Analyze_OverloadedMainGear_FlagsLoadDanger()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "LY-10 Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.0, 0.0, -1.4, 0.0, 0.0, true, true, true, 40.0),
                new GearUnitSpec(2, "LY-10 Main L", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    -1.0, -1.5, -1.3, 0.0, 0.0, false, false, true, 80.0),
                new GearUnitSpec(3, "LY-10 Main R", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    -1.0, 1.5, -1.3, 0.0, 0.0, false, false, true, 80.0)
            };

            var report = GearAnalyzer.Analyze(new GearInspectionInput(true, 50.0, 9.80665, units: units));
            var loadCheck = report.Checks.Find(c => c.Id == "load");

            Assert.NotNull(loadCheck);
            Assert.Equal(GearSeverity.Danger, loadCheck.Severity);
            Assert.Equal(GearSeverity.Danger, report.OverallSeverity);
        }

        [Fact]
        public void Analyze_TiltedWheel_FlagsAlignmentDangerAndPartKey()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(10, "Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.0, 0.0, -1.3, 0.0, 0.0, true, true, true, 30.0),
                new GearUnitSpec(20, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, -1.5, -1.3, 6.5, 0.0, false, false, true, 100.0),
                new GearUnitSpec(30, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, 1.5, -1.3, 0.0, 0.0, false, false, true, 100.0)
            };

            var report = GearAnalyzer.Analyze(new GearInspectionInput(true, 15.0, 9.80665, units: units));
            var alignCheck = report.Checks.Find(c => c.Id == "alignment");

            Assert.NotNull(alignCheck);
            Assert.Equal(GearSeverity.Danger, alignCheck.Severity);
            Assert.Contains(20, report.FlaggedPartKeys);
        }

        [Fact]
        public void Analyze_MainGearAheadOfCom_FlagsTailSitterDanger()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    5.0, 0.0, -1.3, 0.0, 0.0, true, true, true, 30.0),
                new GearUnitSpec(2, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    0.5, -1.5, -1.3, 0.0, 0.0, false, false, true, 100.0),
                new GearUnitSpec(3, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    0.5, 1.5, -1.3, 0.0, 0.0, false, false, true, 100.0)
            };

            var report = GearAnalyzer.Analyze(new GearInspectionInput(true, 12.0, 9.80665, units: units));
            var comCheck = report.Checks.Find(c => c.Id == "com");

            Assert.NotNull(comCheck);
            Assert.Equal(GearSeverity.Danger, comCheck.Severity);
        }

        [Fact]
        public void Analyze_NoseLowAndTailstrike_FlagsPitchAndTailstrikeDanger()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.0, 0.0, -1.0, 0.0, 0.0, true, true, true, 30.0),
                new GearUnitSpec(2, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, -1.5, -1.4, 0.0, 0.0, false, false, true, 100.0),
                new GearUnitSpec(3, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, 1.5, -1.4, 0.0, 0.0, false, false, true, 100.0)
            };

            var input = new GearInspectionInput(
                isSph: true,
                vesselMassTons: 12.0,
                gravityMs2: 9.80665,
                lowestAftPartYBelowComMeters: -1.25,
                lowestAftPartForwardOffsetMeters: -5.0,
                units: units);

            var report = GearAnalyzer.Analyze(input);
            var pitchCheck = report.Checks.Find(c => c.Id == "pitch");
            var tailCheck = report.Checks.Find(c => c.Id == "tailstrike");

            Assert.NotNull(pitchCheck);
            Assert.NotNull(tailCheck);
            Assert.Equal(GearSeverity.Danger, pitchCheck.Severity);
            Assert.Equal(GearSeverity.Danger, tailCheck.Severity);
        }

        [Fact]
        public void Analyze_MainSteeringEnabledAndHighNoseBrake_GeneratesOneClickFixes()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(1, "Nose", GearUnitKind.RetractableOrFixedWheel, 10.0, 5600.0, 2000.0,
                    4.0, 0.0, -1.4, 0.0, 0.0, true, false, true, 100.0),
                new GearUnitSpec(2, "Main L", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, -1.5, -1.3, 0.0, 0.0, true, true, true, 50.0),
                new GearUnitSpec(3, "Main R", GearUnitKind.RetractableOrFixedWheel, 30.0, 9000.0, 3000.0,
                    -1.0, 1.5, -1.3, 0.0, 0.0, true, true, true, 50.0)
            };

            var report = GearAnalyzer.Analyze(new GearInspectionInput(true, 12.0, 9.80665, units: units));
            var ctrlCheck = report.Checks.Find(c => c.Id == "controls");

            Assert.NotNull(ctrlCheck);
            Assert.Equal(GearSeverity.Danger, ctrlCheck.Severity);
            Assert.Equal(3, report.SuggestedFixes.Count);

            var noseFix = report.SuggestedFixes.Find(f => f.PartKey == 1);
            Assert.True(noseFix.ChangeSteering && noseFix.TargetSteeringEnabled);
            Assert.True(noseFix.ChangeBrakes && noseFix.TargetBrakePercent == 30.0);

            var mainFix = report.SuggestedFixes.Find(f => f.PartKey == 2);
            Assert.True(mainFix.ChangeSteering && !mainFix.TargetSteeringEnabled);
            Assert.True(mainFix.ChangeBrakes && mainFix.TargetBrakePercent == 100.0);
        }

        [Fact]
        public void Analyze_VabLander_ShortLegsAndNarrowBase_FlagsClearanceAndTrackDanger()
        {
            var units = new List<GearUnitSpec>
            {
                new GearUnitSpec(101, "LT-1", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0, 0.8, 0.0, -2.5, 0.0, 0.0, false, false, false, 0.0),
                new GearUnitSpec(102, "LT-1", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0, -0.8, 0.0, -2.5, 0.0, 0.0, false, false, false, 0.0),
                new GearUnitSpec(103, "LT-1", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0, 0.0, 0.8, -2.5, 0.0, 0.0, false, false, false, 0.0),
                new GearUnitSpec(104, "LT-1", GearUnitKind.LandingLeg, 20.0, 99999999.0, 150.0, 0.0, -0.8, -2.5, 0.0, 0.0, false, false, false, 0.0)
            };

            var input = new GearInspectionInput(
                isSph: false,
                vesselMassTons: 12.0,
                gravityMs2: 1.63,
                lowestEngineYBelowComMeters: -2.8,
                units: units);

            var report = GearAnalyzer.Analyze(input);
            var clearCheck = report.Checks.Find(c => c.Id == "leg_clearance");
            var trackCheck = report.Checks.Find(c => c.Id == "track");

            Assert.Equal(GearLayoutType.Legs, report.Layout);
            Assert.NotNull(clearCheck);
            Assert.NotNull(trackCheck);
            Assert.Equal(GearSeverity.Danger, clearCheck.Severity);
            Assert.Equal(GearSeverity.Danger, trackCheck.Severity);
        }
    }
}
