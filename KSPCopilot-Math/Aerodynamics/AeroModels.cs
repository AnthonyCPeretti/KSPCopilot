using System.Collections.Generic;

namespace KSPCopilot.Math.Aerodynamics
{
    /// <summary>
    /// Amostra de arrasto de uma parte num frame de voo.
    /// </summary>
    public struct PartDragSample
    {
        public int PartKey;
        public string PartTitle;
        public double DragKN;

        public PartDragSample(int partKey, string partTitle, double dragKN)
        {
            PartKey = partKey;
            PartTitle = partTitle ?? string.Empty;
            DragKN = dragKN;
        }
    }

    /// <summary>
    /// Entrada de ranking de arrasto (Top-3) com EMA e impulso cumulativo.
    /// </summary>
    public sealed class TopDragEntry
    {
        public int PartKey { get; private set; }
        public string PartTitle { get; private set; }
        public double DragKN { get; private set; }
        public double SharePercent { get; private set; }
        public double CumulativeDragImpulseKNs { get; private set; }

        public TopDragEntry(int partKey, string partTitle, double dragKN, double sharePercent, double cumulativeDragImpulseKNs)
        {
            PartKey = partKey;
            PartTitle = partTitle ?? string.Empty;
            DragKN = dragKN;
            SharePercent = sharePercent;
            CumulativeDragImpulseKNs = cumulativeDragImpulseKNs;
        }

        internal void Set(int partKey, string partTitle, double dragKN, double sharePercent, double cumulativeDragImpulseKNs)
        {
            PartKey = partKey;
            PartTitle = partTitle ?? string.Empty;
            DragKN = dragKN;
            SharePercent = sharePercent;
            CumulativeDragImpulseKNs = cumulativeDragImpulseKNs;
        }
    }

    /// <summary>
    /// Estado das perdas de dV durante a subida.
    /// </summary>
    public struct DvLossState
    {
        public double GravityLossMs;
        public double DragLossMs;
        public double SteeringLossMs;
        public double TotalLossMs => GravityLossMs + DragLossMs + SteeringLossMs;
        public double ElapsedAscentSec;
        public double PeakDynamicPressureKpa;
        public bool IsFrozen;
    }

    /// <summary>
    /// Relatório final de perdas de dV na subida.
    /// </summary>
    public sealed class AscentReportCard
    {
        public double GravityLossMs { get; }
        public double DragLossMs { get; }
        public double SteeringLossMs { get; }
        public double TotalLossMs { get; }
        public double PeakDynamicPressureKpa { get; }
        public double ElapsedAscentSec { get; }
        public string TopCumulativePartTitle { get; }
        public double TopCumulativeImpulseKNs { get; }
        public string Diagnosis { get; }

        public AscentReportCard(
            double gravityLossMs,
            double dragLossMs,
            double steeringLossMs,
            double totalLossMs,
            double peakDynamicPressureKpa,
            double elapsedAscentSec,
            string topCumulativePartTitle,
            double topCumulativeImpulseKNs,
            string diagnosis)
        {
            GravityLossMs = gravityLossMs;
            DragLossMs = dragLossMs;
            SteeringLossMs = steeringLossMs;
            TotalLossMs = totalLossMs;
            PeakDynamicPressureKpa = peakDynamicPressureKpa;
            ElapsedAscentSec = elapsedAscentSec;
            TopCumulativePartTitle = topCumulativePartTitle ?? string.Empty;
            TopCumulativeImpulseKNs = topCumulativeImpulseKNs;
            Diagnosis = diagnosis ?? string.Empty;
        }
    }

    /// <summary>
    /// Informação aerodinâmica de uma parte no VAB.
    /// </summary>
    public sealed class VabAeroPartInfo
    {
        public int PartKey { get; set; }
        public string PartTitle { get; set; }
        public bool IsShielded { get; set; }
        public bool HasOpenTopStackNode { get; set; }
        public int OpenTopNodeSize { get; set; }
        public double FrontalAreaDragScore { get; set; }
        public bool IsAeroFinOrControlSurface { get; set; }
        public bool IsControlSurface { get; set; }
        public bool PitchEnabled { get; set; }
        public bool YawEnabled { get; set; }
        public bool RollEnabled { get; set; }
        public double VerticalOffsetFromComMeters { get; set; }
        public double FinLiftRating { get; set; }

        public VabAeroPartInfo()
        {
            PartTitle = string.Empty;
        }
    }

    /// <summary>
    /// Status de estabilidade aerodinâmica no VAB.
    /// </summary>
    public enum AeroStabilityStatus
    {
        Good,
        WarningNoFins,
        DangerFinsAboveCom,
        DangerUnstable
    }

    /// <summary>
    /// Relatório de inspeção aerodinâmica no VAB.
    /// </summary>
    public sealed class VabAeroInspectionReport
    {
        public List<TopDragEntry> TopDragCandidates { get; } = new List<TopDragEntry>();
        public int OpenTopNodeCount { get; set; }
        public List<string> OpenTopNodePartTitles { get; } = new List<string>();
        public int FinCount { get; set; }
        public int TailFinCount { get; set; }
        public bool IsAircraftMode { get; set; }
        public int ControlSurfaceCount { get; set; }
        public int MixedControlSurfaceCount { get; set; }
        public List<string> MixedControlSurfaceTitles { get; } = new List<string>();
        public string ControlAxesAdvice { get; set; }
        public AeroStabilityStatus StabilityStatus { get; set; }
        public string StabilityHeadline { get; set; }
        public string StabilityAdvice { get; set; }
        public string DragHeadline { get; set; }
        public string DragAdvice { get; set; }

        public VabAeroInspectionReport()
        {
            ControlAxesAdvice = string.Empty;
            StabilityHeadline = string.Empty;
            StabilityAdvice = string.Empty;
            DragHeadline = string.Empty;
            DragAdvice = string.Empty;
        }
    }
}