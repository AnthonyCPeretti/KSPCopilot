using System;
using System.Collections.Generic;
using KSPCopilot.Math.Aerodynamics;
using UnityEngine;

namespace KSPCopilot.Core.Flight
{
    /// <summary>
    /// Servico compartilhado de telemetria em voo (varredura unica de pecas por ciclo, zero-GC).
    /// Consumido por AeroXRay (Fase 2) e LaunchAssist (Fase 3) sem duplicar iteracoes sobre vessel.parts.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class FlightTelemetryService : MonoBehaviour
    {
        public static FlightTelemetryService Instance { get; private set; }

        private readonly List<PartDragSample> _dragSamples = new List<PartDragSample>(128);
        private readonly Dictionary<int, Part> _partsByKey = new Dictionary<int, Part>(128);
        private readonly Dictionary<int, string> _partTitleByKey = new Dictionary<int, string>(128);
        private readonly AeroDragRanker _dragRanker = new AeroDragRanker();
        private readonly DvLossIntegrator _lossIntegrator = new DvLossIntegrator();

        private int _consumerCount;
        private int _lastPartCount = -1;
        private bool _partsMapDirty = true;
        private double _prevApoapsisMeters;
        private bool _hasPrevApoapsis;
        private Guid _trackedVesselId = Guid.Empty;

        public double AltitudeMeters { get; private set; }
        public double DynamicPressureKpa { get; private set; }
        public double SurfacePitchDeg { get; private set; }
        public double ProgradePitchDeg { get; private set; }
        public double AoaDeg { get; private set; }
        public double ApoapsisMeters { get; private set; }
        public double ApoapsisRateMs { get; private set; }
        public double PeriapsisMeters { get; private set; }
        public double VesselMassTon { get; private set; }
        public double TotalDragKN { get; private set; }
        public double TotalThrustKN { get; private set; }
        public bool IsBurning { get; private set; }
        public bool IsInAtmosphere { get; private set; }
        public bool HasAscentStarted { get; private set; }
        public bool HasAscentFinished { get; private set; }

        public int ConsumerCount { get { return _consumerCount; } }
        public int TopDragCount { get { return _dragRanker.TopCount; } }
        public DvLossState LossState { get { return _lossIntegrator.State; } }
        public AscentReportCard ReportCard { get; private set; }

        public void RegisterConsumer()
        {
            _consumerCount++;
        }

        public void UnregisterConsumer()
        {
            if (_consumerCount > 0) _consumerCount--;
        }

        public TopDragEntry GetTopDrag(int rank)
        {
            return _dragRanker.GetTop(rank);
        }

        public Part TryGetPartByKey(int partKey)
        {
            Part p;
            return _partsByKey.TryGetValue(partKey, out p) ? p : null;
        }

        public void ResetAscent()
        {
            _dragRanker.Reset();
            _lossIntegrator.Reset();
            _partsMapDirty = true;
            _lastPartCount = -1;
            ReportCard = null;
            HasAscentStarted = false;
            HasAscentFinished = false;
            _hasPrevApoapsis = false;
            ApoapsisRateMs = 0.0;
        }

        private void Awake()
        {
            Instance = this;
            GameEvents.onVesselChange.Add(OnVesselChange);
            GameEvents.onVesselWasModified.Add(OnVesselModified);
        }

        private void OnDestroy()
        {
            GameEvents.onVesselChange.Remove(OnVesselChange);
            GameEvents.onVesselWasModified.Remove(OnVesselModified);
            if (Instance == this) Instance = null;
        }

        private void OnVesselChange(Vessel vessel)
        {
            _trackedVesselId = vessel != null ? vessel.id : Guid.Empty;
            ResetAscent();
        }

        private void OnVesselModified(Vessel vessel)
        {
            if (vessel == FlightGlobals.ActiveVessel)
            {
                _partsMapDirty = true;
            }
        }

        private void FixedUpdate()
        {
            if (_consumerCount <= 0) return;

            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.parts == null || vessel.mainBody == null) return;

            if (vessel.id != _trackedVesselId)
            {
                _trackedVesselId = vessel.id;
                ResetAscent();
            }

            double dt = TimeWarp.fixedDeltaTime;
            if (dt <= 0.0) return;

            AltitudeMeters = vessel.altitude;
            DynamicPressureKpa = vessel.dynamicPressurekPa;
            VesselMassTon = vessel.totalMass > 0.0 ? vessel.totalMass : vessel.GetTotalMass();

            CelestialBody body = vessel.mainBody;
            bool hasAtm = body.atmosphere;
            double atmDepth = hasAtm ? body.atmosphereDepth : 0.0;
            IsInAtmosphere = hasAtm && AltitudeMeters < atmDepth;

            if (vessel.orbit != null)
            {
                ApoapsisMeters = vessel.orbit.ApA;
                PeriapsisMeters = vessel.orbit.PeA;
                if (_hasPrevApoapsis)
                {
                    ApoapsisRateMs = (ApoapsisMeters - _prevApoapsisMeters) / dt;
                }
                _prevApoapsisMeters = ApoapsisMeters;
                _hasPrevApoapsis = true;
            }

            Vector3d up = vessel.upAxis;
            Vector3d noseDir = vessel.ReferenceTransform != null ? (Vector3d)vessel.ReferenceTransform.up : up;
            Vector3d srfVel = vessel.srf_velocity;
            double srfSpeed = vessel.srfSpeed;

            SurfacePitchDeg = 90.0 - Vector3d.Angle(noseDir, up);
            if (srfSpeed > 1.0)
            {
                Vector3d velDir = srfVel / srfSpeed;
                ProgradePitchDeg = 90.0 - Vector3d.Angle(velDir, up);
                AoaDeg = Vector3d.Angle(noseDir, velDir);
            }
            else
            {
                ProgradePitchDeg = SurfacePitchDeg;
                AoaDeg = 0.0;
            }

            // Passada unica sobre vessel.parts: arrasto + empuxo ativo (mapa flightID->Part atualizado somente quando nave muda)
            _dragSamples.Clear();
            List<Part> parts = vessel.parts;
            bool rebuildPartsMap = _partsMapDirty || parts.Count != _lastPartCount;
            if (rebuildPartsMap)
            {
                _partsByKey.Clear();
                _partTitleByKey.Clear();
                _lastPartCount = parts.Count;
                _partsMapDirty = false;
            }

            double totalDrag = 0.0;
            double totalThrust = 0.0;

            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p == null) continue;

                int key = unchecked((int)p.flightID);
                if (rebuildPartsMap)
                {
                    _partsByKey[key] = p;
                    _partTitleByKey[key] = p.partInfo != null ? p.partInfo.title : p.name;
                }

                double partDrag = p.dragScalar > 0f ? p.dragScalar : 0.0;

                if (p.Modules != null)
                {
                    for (int m = 0; m < p.Modules.Count; m++)
                    {
                        PartModule pm = p.Modules[m];

                        ModuleLiftingSurface mls = pm as ModuleLiftingSurface;
                        if (mls != null && !mls.useInternalDragModel && mls.dragScalar > 0f)
                        {
                            partDrag += mls.dragScalar;
                            continue;
                        }

                        ModuleEngines eng = pm as ModuleEngines;
                        if (eng != null && eng.isOperational && eng.finalThrust > 0.01f)
                        {
                            totalThrust += eng.finalThrust;
                        }
                    }
                }

                if (partDrag > 0.001)
                {
                    totalDrag += partDrag;
                    string title;
                    if (!_partTitleByKey.TryGetValue(key, out title))
                    {
                        title = p.partInfo != null ? p.partInfo.title : p.name;
                        _partTitleByKey[key] = title;
                    }
                    _dragSamples.Add(new PartDragSample(key, title, partDrag));
                }
            }

            TotalDragKN = totalDrag;
            TotalThrustKN = totalThrust;
            IsBurning = totalThrust > 0.1;

            bool isAirborne = vessel.situation == Vessel.Situations.FLYING ||
                              vessel.situation == Vessel.Situations.SUB_ORBITAL;

            if (!HasAscentStarted && isAirborne && (IsBurning || srfSpeed > 5.0))
            {
                HasAscentStarted = true;
            }

            if (HasAscentStarted && !HasAscentFinished)
            {
                _dragRanker.Update(_dragSamples, TotalDragKN, dt);

                double gravMs2 = vessel.graviticAcceleration.magnitude;
                double thrustAccel = VesselMassTon > 0.0 ? (TotalThrustKN / VesselMassTon) : 0.0;

                _lossIntegrator.Step(
                    dt,
                    gravMs2,
                    ProgradePitchDeg,
                    TotalDragKN,
                    VesselMassTon,
                    thrustAccel,
                    AoaDeg,
                    DynamicPressureKpa,
                    IsBurning);

                bool exitedAtmosphere = hasAtm && AltitudeMeters > atmDepth && _lossIntegrator.State.ElapsedAscentSec > 10.0;
                bool reachedOrbit = vessel.situation == Vessel.Situations.ORBITING ||
                                    (hasAtm && PeriapsisMeters > atmDepth);

                if (exitedAtmosphere || reachedOrbit)
                {
                    _lossIntegrator.Freeze();
                    string worstTitle;
                    double worstImpulse;
                    _dragRanker.GetWorstCumulativePart(out worstTitle, out worstImpulse);
                    ReportCard = _lossIntegrator.BuildReportCard(worstTitle, worstImpulse);
                    HasAscentFinished = true;
                }
            }
            else if (IsInAtmosphere)
            {
                // Mesmo fora de uma subida formal (ex.: reentrada/voo atmosferico), mantem o Top-3 atualizado
                _dragRanker.Update(_dragSamples, TotalDragKN, dt);
            }
        }
    }
}

