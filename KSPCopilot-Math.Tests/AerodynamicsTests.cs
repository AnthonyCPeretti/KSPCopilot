using System.Collections.Generic;
using KSPCopilot.Math.Aerodynamics;
using Xunit;

namespace KSPCopilot.Math.Tests
{
    public class AerodynamicsTests
    {
        [Fact]
        public void AeroDragRanker_OrdersTop3AndTracksWorstCumulativePart()
        {
            var ranker = new AeroDragRanker();
            var samples = new List<PartDragSample>
            {
                new PartDragSample(101, "Tanque Aberto", 40.0),
                new PartDragSample(102, "Aleta Cauda", 5.0),
                new PartDragSample(103, "Booster Lateral", 25.0),
                new PartDragSample(104, "Coifa", 15.0)
            };

            ranker.Update(samples, totalDragKN: 100.0, dtSec: 1.0);

            Assert.Equal(3, ranker.TopCount);
            Assert.Equal(101, ranker.GetTop(0).PartKey);
            Assert.Equal("Tanque Aberto", ranker.GetTop(0).PartTitle);
            Assert.Equal(40.0, ranker.GetTop(0).SharePercent, precision: 2);
            Assert.Equal(103, ranker.GetTop(1).PartKey);
            Assert.Equal(104, ranker.GetTop(2).PartKey);

            string worstTitle;
            double worstImpulse;
            ranker.GetWorstCumulativePart(out worstTitle, out worstImpulse);
            Assert.Equal("Tanque Aberto", worstTitle);
            Assert.Equal(40.0, worstImpulse, precision: 2);
        }

        [Fact]
        public void AeroDragRanker_DecaysRemovedPartsWhenStagedAway()
        {
            var ranker = new AeroDragRanker();
            ranker.Update(new List<PartDragSample>
            {
                new PartDragSample(1, "SRB Descartado", 50.0),
                new PartDragSample(2, "Núcleo", 10.0)
            }, totalDragKN: 60.0, dtSec: 1.0);

            for (int i = 0; i < 15; i++)
            {
                ranker.Update(new List<PartDragSample>
                {
                    new PartDragSample(2, "Núcleo", 10.0)
                }, totalDragKN: 10.0, dtSec: 1.0);
            }

            Assert.Equal(2, ranker.GetTop(0).PartKey);
        }

        [Fact]
        public void DvLossIntegrator_IntegratesGravityDragSteeringAndRespectsFreeze()
        {
            var integrator = new DvLossIntegrator();

            // Subida vertical 90 deg por 2s: gravidade = 9.8 * 2 = 19.6 m/s; arrasto = (20/10)*2 = 4 m/s; AoA 0 -> steering 0
            integrator.Step(2.0, 9.8, 90.0, 20.0, 10.0, 15.0, 0.0, 18.5, isBurning: true);

            Assert.Equal(19.6, integrator.State.GravityLossMs, precision: 3);
            Assert.Equal(4.0, integrator.State.DragLossMs, precision: 3);
            Assert.Equal(0.0, integrator.State.SteeringLossMs, precision: 5);
            Assert.Equal(18.5, integrator.State.PeakDynamicPressureKpa, precision: 3);

            // Coasting em atmosfera: nao soma gravidade/steering, mas continua somando arrasto
            integrator.Step(1.0, 9.8, 45.0, 10.0, 10.0, 0.0, 15.0, 22.0, isBurning: false);
            Assert.Equal(19.6, integrator.State.GravityLossMs, precision: 3);
            Assert.Equal(5.0, integrator.State.DragLossMs, precision: 3);
            Assert.Equal(22.0, integrator.State.PeakDynamicPressureKpa, precision: 3);

            // Steering com AoA 60 deg (1 - cos(60) = 0.5): 20 * 0.5 * 1 = 10 m/s
            integrator.Step(1.0, 9.8, 0.0, 0.0, 10.0, 20.0, 60.0, 5.0, isBurning: true);
            Assert.Equal(10.0, integrator.State.SteeringLossMs, precision: 3);

            integrator.Freeze();
            double totalBefore = integrator.State.TotalLossMs;
            integrator.Step(5.0, 9.8, 90.0, 50.0, 10.0, 30.0, 45.0, 40.0, isBurning: true);
            Assert.Equal(totalBefore, integrator.State.TotalLossMs, precision: 6);

            AscentReportCard card = integrator.BuildReportCard("Tanque Aberto", 120.0);
            Assert.Equal("Tanque Aberto", card.TopCumulativePartTitle);
            Assert.Equal(totalBefore, card.TotalLossMs, precision: 6);
            Assert.False(string.IsNullOrEmpty(card.Diagnosis));
        }

        [Fact]
        public void VabAeroInspector_RanksOpenTopNodeFirstAndIgnoresShieldedParts()
        {
            var parts = new List<VabAeroPartInfo>
            {
                new VabAeroPartInfo { PartKey = 1, PartTitle = "Carga Protegida", IsShielded = true, HasOpenTopStackNode = true, OpenTopNodeSize = 2, FrontalAreaDragScore = 10.0 },
                new VabAeroPartInfo { PartKey = 2, PartTitle = "Tanque Sem Cone", IsShielded = false, HasOpenTopStackNode = true, OpenTopNodeSize = 2, FrontalAreaDragScore = 2.0 },
                new VabAeroPartInfo { PartKey = 3, PartTitle = "Cone Aerodinâmico", IsShielded = false, HasOpenTopStackNode = false, FrontalAreaDragScore = 0.35 }
            };

            VabAeroInspectionReport report = VabAeroInspector.Inspect(parts);

            Assert.Equal(1, report.OpenTopNodeCount);
            Assert.Equal(2, report.TopDragCandidates.Count);
            Assert.Equal(2, report.TopDragCandidates[0].PartKey);
            Assert.Equal(AeroStabilityStatus.WarningNoFins, report.StabilityStatus);
        }

        [Fact]
        public void VabAeroInspector_DetectsFinsAboveComAndGoodTailFins()
        {
            var badParts = new List<VabAeroPartInfo>
            {
                new VabAeroPartInfo { PartKey = 1, PartTitle = "Aleta Dianteira", IsAeroFinOrControlSurface = true, VerticalOffsetFromComMeters = 3.0, FinLiftRating = 0.8, FrontalAreaDragScore = 0.1 }
            };
            VabAeroInspectionReport bad = VabAeroInspector.Inspect(badParts);
            Assert.Equal(AeroStabilityStatus.DangerFinsAboveCom, bad.StabilityStatus);

            var goodParts = new List<VabAeroPartInfo>
            {
                new VabAeroPartInfo { PartKey = 1, PartTitle = "Aleta Cauda 1", IsAeroFinOrControlSurface = true, VerticalOffsetFromComMeters = -4.0, FinLiftRating = 0.8, FrontalAreaDragScore = 0.1 },
                new VabAeroPartInfo { PartKey = 2, PartTitle = "Aleta Cauda 2", IsAeroFinOrControlSurface = true, VerticalOffsetFromComMeters = -4.0, FinLiftRating = 0.8, FrontalAreaDragScore = 0.1 }
            };
            VabAeroInspectionReport good = VabAeroInspector.Inspect(goodParts);
            Assert.Equal(AeroStabilityStatus.Good, good.StabilityStatus);
            Assert.Equal(2, good.TailFinCount);
        }

        [Fact]
        public void VabAeroInspector_SphAircraftMode_DetectsMixedVsSeparatedControlAxes()
        {
            var mixedPlane = new List<VabAeroPartInfo>
            {
                new VabAeroPartInfo { PartKey = 1, PartTitle = "Elevon 2", IsAeroFinOrControlSurface = true, IsControlSurface = true, PitchEnabled = true, YawEnabled = true, RollEnabled = true, VerticalOffsetFromComMeters = -2.0, FinLiftRating = 0.6 },
                new VabAeroPartInfo { PartKey = 2, PartTitle = "Tail Fin", IsAeroFinOrControlSurface = true, IsControlSurface = true, PitchEnabled = false, YawEnabled = true, RollEnabled = false, VerticalOffsetFromComMeters = -4.0, FinLiftRating = 0.8 }
            };
            VabAeroInspectionReport mixedReport = VabAeroInspector.Inspect(mixedPlane, isAircraftMode: true);
            Assert.True(mixedReport.IsAircraftMode);
            Assert.Equal(1, mixedReport.MixedControlSurfaceCount);
            Assert.Contains("Elevon 2", mixedReport.MixedControlSurfaceTitles);

            var cleanXf119 = new List<VabAeroPartInfo>
            {
                new VabAeroPartInfo { PartKey = 1, PartTitle = "Elevon 2", IsAeroFinOrControlSurface = true, IsControlSurface = true, PitchEnabled = false, YawEnabled = false, RollEnabled = true, VerticalOffsetFromComMeters = -2.0, FinLiftRating = 0.6 },
                new VabAeroPartInfo { PartKey = 2, PartTitle = "Canard", IsAeroFinOrControlSurface = true, IsControlSurface = true, PitchEnabled = true, YawEnabled = false, RollEnabled = false, VerticalOffsetFromComMeters = 2.0, FinLiftRating = 0.3 },
                new VabAeroPartInfo { PartKey = 3, PartTitle = "Tail Fin", IsAeroFinOrControlSurface = true, IsControlSurface = true, PitchEnabled = false, YawEnabled = true, RollEnabled = false, VerticalOffsetFromComMeters = -4.0, FinLiftRating = 1.0 }
            };
            VabAeroInspectionReport cleanReport = VabAeroInspector.Inspect(cleanXf119, isAircraftMode: true);
            Assert.Equal(0, cleanReport.MixedControlSurfaceCount);
            Assert.Equal(AeroStabilityStatus.Good, cleanReport.StabilityStatus);
        }
    }
}

