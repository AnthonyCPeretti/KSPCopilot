using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.LandingGear
{
    public enum GearSeverity { Good, Warning, Danger }
    public enum GearUnitKind { RetractableOrFixedWheel, RoverWheel, LandingLeg }
    public enum GearLayoutType { None, Tricycle, Taildragger, Legs, Other }
    public enum GearRole { Unknown, Nose, Main, Tail, Leg }

    public sealed class GearUnitSpec
    {
        public int PartKey { get; }
        public string PartTitle { get; }
        public GearUnitKind Kind { get; }
        public double MaxLoadTons { get; }
        public double StressTolerance { get; }
        public double ImpactTolerance { get; }
        public double ForwardOffsetFromComMeters { get; }
        public double LateralOffsetFromComMeters { get; }
        public double ContactHeightOffsetFromComMeters { get; }
        public double CamberDeg { get; }
        public double ToeDeg { get; }
        public bool HasSteering { get; }
        public bool SteeringEnabled { get; }
        public bool HasBrakes { get; }
        public double BrakePercent { get; }

        public GearUnitSpec(int partKey, string partTitle, GearUnitKind kind, double maxLoadTons, double stressTolerance, double impactTolerance, double forwardOffsetFromComMeters, double lateralOffsetFromComMeters, double contactHeightOffsetFromComMeters, double camberDeg, double toeDeg, bool hasSteering, bool steeringEnabled, bool hasBrakes, double brakePercent)
        {
            PartKey = partKey;
            PartTitle = partTitle;
            Kind = kind;
            MaxLoadTons = maxLoadTons;
            StressTolerance = stressTolerance;
            ImpactTolerance = impactTolerance;
            ForwardOffsetFromComMeters = forwardOffsetFromComMeters;
            LateralOffsetFromComMeters = lateralOffsetFromComMeters;
            ContactHeightOffsetFromComMeters = contactHeightOffsetFromComMeters;
            CamberDeg = camberDeg;
            ToeDeg = toeDeg;
            HasSteering = hasSteering;
            SteeringEnabled = steeringEnabled;
            HasBrakes = hasBrakes;
            BrakePercent = brakePercent;
        }
    }

    public sealed class GearCheckItem
    {
        public string Id { get; }
        public string Title { get; }
        public GearSeverity Severity { get; }
        public string Summary { get; }
        public string Advice { get; }
        public List<int> FlaggedPartKeys { get; }

        public GearCheckItem(string id, string title, GearSeverity severity, string summary, string advice, List<int> flaggedPartKeys)
        {
            Id = id;
            Title = title;
            Severity = severity;
            Summary = summary;
            Advice = advice;
            FlaggedPartKeys = flaggedPartKeys ?? new List<int>();
        }
    }

    public sealed class GearFixAction
    {
        public int PartKey { get; }
        public GearRole Role { get; }
        public bool ChangeSteering { get; }
        public bool TargetSteeringEnabled { get; }
        public bool ChangeBrakes { get; }
        public double TargetBrakePercent { get; }

        public GearFixAction(int partKey, GearRole role, bool changeSteering, bool targetSteeringEnabled, bool changeBrakes, double targetBrakePercent)
        {
            PartKey = partKey;
            Role = role;
            ChangeSteering = changeSteering;
            TargetSteeringEnabled = targetSteeringEnabled;
            ChangeBrakes = changeBrakes;
            TargetBrakePercent = targetBrakePercent;
        }
    }

    public sealed class GearInspectionInput
    {
        public bool IsSph { get; }
        public double VesselMassTons { get; }
        public double GravityMs2 { get; }
        public double LowestAftPartYBelowComMeters { get; }
        public double LowestAftPartForwardOffsetMeters { get; }
        public double LowestEngineYBelowComMeters { get; }
        public double VesselLengthMeters { get; }
        public IList<GearUnitSpec> Units { get; }

        public GearInspectionInput(bool isSph, double vesselMassTons, double gravityMs2 = 9.80665, double lowestAftPartYBelowComMeters = double.NaN, double lowestAftPartForwardOffsetMeters = double.NaN, double lowestEngineYBelowComMeters = double.NaN, double vesselLengthMeters = 10.0, IList<GearUnitSpec> units = null)
        {
            IsSph = isSph;
            VesselMassTons = vesselMassTons;
            GravityMs2 = gravityMs2;
            LowestAftPartYBelowComMeters = lowestAftPartYBelowComMeters;
            LowestAftPartForwardOffsetMeters = lowestAftPartForwardOffsetMeters;
            LowestEngineYBelowComMeters = lowestEngineYBelowComMeters;
            VesselLengthMeters = vesselLengthMeters;
            Units = units ?? new List<GearUnitSpec>();
        }
    }

    public sealed class GearInspectionReport
    {
        public bool IsSph { get; }
        public int UnitCount { get; }
        public GearLayoutType Layout { get; }
        public GearSeverity OverallSeverity { get; }
        public string Headline { get; }
        public double StaticLoadRatio { get; }
        public double MainGroupLoadRatio { get; }
        public double RunwayPitchDeg { get; }
        public double TailstrikeMarginDeg { get; }
        public double TipOverAngleDeg { get; }
        public int DangerCount { get; }
        public int WarningCount { get; }
        public List<GearCheckItem> Checks { get; }
        public List<GearFixAction> SuggestedFixes { get; }
        public List<int> FlaggedPartKeys { get; }

        public GearInspectionReport(bool isSph, int unitCount, GearLayoutType layout, GearSeverity overallSeverity, string headline, double staticLoadRatio, double mainGroupLoadRatio, double runwayPitchDeg, double tailstrikeMarginDeg = double.NaN, double tipOverAngleDeg = double.NaN, int dangerCount = 0, int warningCount = 0, List<GearCheckItem> checks = null, List<GearFixAction> suggestedFixes = null, List<int> flaggedPartKeys = null)
        {
            IsSph = isSph;
            UnitCount = unitCount;
            Layout = layout;
            OverallSeverity = overallSeverity;
            Headline = headline;
            StaticLoadRatio = staticLoadRatio;
            MainGroupLoadRatio = mainGroupLoadRatio;
            RunwayPitchDeg = runwayPitchDeg;
            TailstrikeMarginDeg = tailstrikeMarginDeg;
            TipOverAngleDeg = tipOverAngleDeg;
            DangerCount = dangerCount;
            WarningCount = warningCount;
            Checks = checks ?? new List<GearCheckItem>();
            SuggestedFixes = suggestedFixes ?? new List<GearFixAction>();
            FlaggedPartKeys = flaggedPartKeys ?? new List<int>();
        }
    }
}