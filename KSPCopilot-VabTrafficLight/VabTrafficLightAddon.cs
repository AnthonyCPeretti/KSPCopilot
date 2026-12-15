using System;
using System.Collections.Generic;
using KSPCopilot.Core;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.Propulsion;
using KSPCopilot.Core.Settings;
using KSPCopilot.Math;
using KSPCopilot.Math.Propulsion;
using UnityEngine;

namespace KSPCopilot.VabTrafficLight
{
    /// <summary>
    /// Pilar 1 (MVP #1): Semaforo de Engenharia no VAB/SPH.
    /// Roda exclusivamente em EditorAny, orientado a eventos (zero varredura pesada por frame).
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public sealed class VabTrafficLightAddon : MonoBehaviour, ICopilotModule
    {
        private const string ModuleId = "vab_traffic_light";
        private const string PrefVisible = "vab_tl_visible";
        private const string PrefBody = "vab_tl_body";
        private const string PrefAltPreset = "vab_tl_alt_preset";
        private const string PrefTargetTwr = "vab_tl_target_twr";
        private const string PrefSafetyMargin = "vab_tl_safety_margin";

        private readonly List<IEngineHandle> _engineHandles = new List<IEngineHandle>(32);
        private readonly List<EngineSpec> _engineSpecs = new List<EngineSpec>(32);
        private readonly Dictionary<int, double> _stageMasses = new Dictionary<int, double>(16);
        private readonly HashSet<int> _engineStages = new HashSet<int>();

        private readonly TwrConfig _config = new TwrConfig();
        private VabTrafficLightWindow _window;
        private VabTwrReport _latestReport;
        private string _cachedStatusBadge = "Sem motores";

        private CelestialBody _selectedBody;
        private int _selectedAltitudePreset; // 0 = 0km, 1 = 10km, 2 = 25km, 3 = Vac
        private bool _dirty = true;
        private float _nextAllowedRecalcTime;
        private float _nextSliderPollTime;
        private float _lastThrustPercentChecksum = -1f;
        private float _feedbackClearTime;

        public string Id { get { return ModuleId; } }
        public string DisplayName
        {
            get { return EditorDriver.editorFacility == EditorFacility.SPH ? "Semáforo SPH (TWR)" : "Semáforo VAB (TWR)"; }
        }
        public CopilotScene SupportedScenes { get { return CopilotScene.Editor; } }

        public bool IsVisible
        {
            get { return _window != null && _window.IsVisible; }
            set
            {
                if (_window == null) return;
                _window.IsVisible = value;
                CopilotSettings.Instance.SetBool(PrefVisible, value, saveImmediately: true);
                if (value) MarkDirty();
            }
        }

        public string StatusBadge
        {
            get { return _cachedStatusBadge; }
        }

        private void Start()
        {
            LoadPreferences();
            _config.Mode = EditorDriver.editorFacility == EditorFacility.SPH
                ? VehicleMode.Aircraft
                : VehicleMode.Rocket;
            SelectBodyByName(CopilotSettings.Instance.GetString(PrefBody, "Kerbin"), save: false);

            _window = new VabTrafficLightWindow(
                onApplySuggestion: ApplySuggestedThrustLimiter,
                onSelectBody: name => SelectBodyByName(name, save: true),
                onCycleBody: CycleBody,
                onSelectAltitudePreset: SelectAltitudePreset,
                onTargetTwrChanged: SetTargetTwr,
                onSafetyMarginChanged: SetSafetyMargin,
                onModeChanged: SetVehicleMode)
            {
                Config = _config,
                IsVisible = false
            };

            CopilotRegistry.Register(this);
            HookEditorEvents();
            MarkDirty();
        }

        private void OnDestroy()
        {
            UnhookEditorEvents();
            CopilotRegistry.Unregister(this);
            if (_window != null) _window.Cleanup();
        }

        private void Update()
        {
            if (_window != null && !string.IsNullOrEmpty(_window.LastActionFeedback) && Time.unscaledTime >= _feedbackClearTime)
            {
                _window.SetFeedback(string.Empty);
            }

            bool isVisible = _window != null && _window.IsVisible;

            // Detecta arraste manual do slider Thrust Limiter no PAW (que as vezes nao dispara onEditorShipModified)
            if (isVisible && !_dirty && Time.unscaledTime >= _nextSliderPollTime)
            {
                _nextSliderPollTime = Time.unscaledTime + 0.35f;
                float checksum = ComputeCurrentLimiterChecksum();
                if (Mathf.Abs(checksum - _lastThrustPercentChecksum) > 0.05f)
                {
                    _dirty = true;
                }
            }

            // Nao varre a nave em segundo plano se o painel e o Hub estiverem fechados
            if (_dirty && (isVisible || CopilotCoreBootstrap.IsHubVisible) && Time.unscaledTime >= _nextAllowedRecalcTime)
            {
                _dirty = false;
                _nextAllowedRecalcTime = Time.unscaledTime + 0.12f;
                Recalculate();
            }
        }

        private void OnGUI()
        {
            if (_window != null)
            {
                _window.Draw();
            }
        }

        private void LoadPreferences()
        {
            CopilotSettings s = CopilotSettings.Instance;
            _config.TargetTwr = s.GetDouble(PrefTargetTwr, 1.50);
            _config.SafetyMarginPercent = s.GetDouble(PrefSafetyMargin, 5.0);
            _selectedAltitudePreset = (int)s.GetDouble(PrefAltPreset, 0.0);
            if (_selectedAltitudePreset < 0 || _selectedAltitudePreset > 3) _selectedAltitudePreset = 0;
        }

        private void HookEditorEvents()
        {
            GameEvents.onEditorShipModified.Add(OnShipModified);
            GameEvents.onEditorRestart.Add(OnEditorReset);
            GameEvents.onEditorStarted.Add(OnEditorReset);
            GameEvents.onEditorLoad.Add(OnEditorLoad);
            GameEvents.onEditorPartEvent.Add(OnEditorPartEvent);
            GameEvents.StageManager.OnGUIStageSequenceModified.Add(OnStageChanged);
            GameEvents.StageManager.OnGUIStageAdded.Add(OnStageChangedInt);
            GameEvents.StageManager.OnGUIStageRemoved.Add(OnStageChangedInt);
        }

        private void UnhookEditorEvents()
        {
            GameEvents.onEditorShipModified.Remove(OnShipModified);
            GameEvents.onEditorRestart.Remove(OnEditorReset);
            GameEvents.onEditorStarted.Remove(OnEditorReset);
            GameEvents.onEditorLoad.Remove(OnEditorLoad);
            GameEvents.onEditorPartEvent.Remove(OnEditorPartEvent);
            GameEvents.StageManager.OnGUIStageSequenceModified.Remove(OnStageChanged);
            GameEvents.StageManager.OnGUIStageAdded.Remove(OnStageChangedInt);
            GameEvents.StageManager.OnGUIStageRemoved.Remove(OnStageChangedInt);
        }

        private void OnShipModified(ShipConstruct ship) { MarkDirty(); }
        private void OnEditorReset() { MarkDirty(); }
        private void OnEditorLoad(ShipConstruct ship, KSP.UI.Screens.CraftBrowserDialog.LoadType loadType) { MarkDirty(); }
        private void OnEditorPartEvent(ConstructionEventType evt, Part part) { MarkDirty(); }
        private void OnStageChanged() { MarkDirty(); }
        private void OnStageChangedInt(int stage) { MarkDirty(); }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void SelectBodyByName(string bodyName, bool save)
        {
            if (FlightGlobals.Bodies != null && FlightGlobals.Bodies.Count > 0)
            {
                CelestialBody found = null;
                for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
                {
                    if (string.Equals(FlightGlobals.Bodies[i].bodyName, bodyName, StringComparison.OrdinalIgnoreCase))
                    {
                        found = FlightGlobals.Bodies[i];
                        break;
                    }
                }

                _selectedBody = found ?? FlightGlobals.GetHomeBody() ?? FlightGlobals.Bodies[0];
            }

            if (save && _selectedBody != null)
            {
                CopilotSettings.Instance.SetString(PrefBody, _selectedBody.bodyName, saveImmediately: true);
            }

            MarkDirty();
        }

        private void CycleBody(int delta)
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;

            int currentIdx = 0;
            if (_selectedBody != null)
            {
                int idx = FlightGlobals.Bodies.IndexOf(_selectedBody);
                if (idx >= 0) currentIdx = idx;
            }

            int nextIdx = (currentIdx + delta + FlightGlobals.Bodies.Count) % FlightGlobals.Bodies.Count;
            _selectedBody = FlightGlobals.Bodies[nextIdx];
            CopilotSettings.Instance.SetString(PrefBody, _selectedBody.bodyName, saveImmediately: true);
            MarkDirty();
        }

        private void SelectAltitudePreset(int preset)
        {
            _selectedAltitudePreset = Mathf.Clamp(preset, 0, 3);
            CopilotSettings.Instance.SetDouble(PrefAltPreset, _selectedAltitudePreset, saveImmediately: true);
            MarkDirty();
        }

        private void SetTargetTwr(double target)
        {
            _config.TargetTwr = target;
            CopilotSettings.Instance.SetDouble(PrefTargetTwr, target, saveImmediately: true);
            MarkDirty();
        }

        private void SetSafetyMargin(double marginPercent)
        {
            _config.SafetyMarginPercent = marginPercent;
            CopilotSettings.Instance.SetDouble(PrefSafetyMargin, marginPercent, saveImmediately: true);
            MarkDirty();
        }

        private void SetVehicleMode(VehicleMode mode)
        {
            _config.Mode = mode;
            MarkDirty();
        }

        private void Recalculate()
        {
            ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
            if (ship == null || ship.Parts == null || ship.Parts.Count == 0)
            {
                _engineHandles.Clear();
                _latestReport = TwrAnalyzer.Analyze(0.0, PhysicsConstants.StandardGravity, null, null, _config);
                SyncWindowState(0.0, 0.0);
                return;
            }

            CelestialBody body = _selectedBody ?? FlightGlobals.GetHomeBody();
            double altitudeMeters = ResolveAltitudeMeters(body, _selectedAltitudePreset);
            double pressureAtm = 0.0;
            double tempK = 287.0;
            double density = 0.0;
            double gravityMs2 = PhysicsConstants.StandardGravity;

            if (body != null)
            {
                double surfaceG = body.GeeASL * PhysicsConstants.StandardGravity;
                gravityMs2 = TwrAnalyzer.ComputeGravityAtAltitude(surfaceG, body.Radius, altitudeMeters);

                if (body.atmosphere && altitudeMeters < body.atmosphereDepth)
                {
                    double pressureKpa = body.GetPressure(altitudeMeters);
                    pressureAtm = PhysicsConstants.KpaToAtmospheres(pressureKpa);
                    tempK = body.GetTemperature(altitudeMeters);
                    density = body.GetDensity(pressureKpa, tempK);
                }
            }

            EngineProviderRegistry.CollectAll(ship.Parts, _engineHandles);

            _engineSpecs.Clear();
            _engineStages.Clear();
            int launchStageCandidate = -1;
            for (int i = 0; i < _engineHandles.Count; i++)
            {
                IEngineHandle handle = _engineHandles[i];
                EngineSpec spec = handle.ToSpec(i, pressureAtm, tempK, density);
                _engineSpecs.Add(spec);
                if (spec.IsEnabled && spec.StageIndex >= 0)
                {
                    _engineStages.Add(spec.StageIndex);
                    if (spec.StageIndex > launchStageCandidate)
                    {
                        launchStageCandidate = spec.StageIndex;
                    }
                }
            }

            double totalMassTon = VabStageMassEstimator.EstimateStageMasses(ship, _stageMasses, _engineStages);
            double launchLiquidPropTon = VabStageMassEstimator.EstimateLaunchStageLiquidPropellantMass(ship, launchStageCandidate);
            _config.AltitudeMeters = altitudeMeters;
            _latestReport = TwrAnalyzer.Analyze(totalMassTon, gravityMs2, _engineSpecs, _stageMasses, _config, launchLiquidPropTon);
            _lastThrustPercentChecksum = ComputeCurrentLimiterChecksum();

            SyncWindowState(altitudeMeters, pressureAtm);
        }

        private void SyncWindowState(double altitudeMeters, double pressureAtm)
        {
            _cachedStatusBadge = (_latestReport == null || _latestReport.Status == TwrStatus.NoEngines)
                ? "Sem motores"
                : string.Format("TWR {0:F2} ({1})", _latestReport.CurrentTwr, _latestReport.Headline);

            if (_window == null) return;
            _window.SetState(_latestReport, _selectedBody, _selectedAltitudePreset, altitudeMeters, pressureAtm, _config);
        }

        private void ApplySuggestedThrustLimiter()
        {
            if (_latestReport == null || _latestReport.Suggestion == null || !_latestReport.Suggestion.HasSuggestion)
            {
                return;
            }

            int launchStage = _latestReport.LaunchStageIndex;
            LimiterSuggestion sug = _latestReport.Suggestion;
            int updatedCount = 0;

            for (int i = 0; i < _engineHandles.Count; i++)
            {
                IEngineHandle handle = _engineHandles[i];
                if (!handle.IsEnabled || handle.StageIndex != launchStage) continue;

                float targetPct = handle.IsThrottleLocked ? sug.SuggestedSrbPercent : sug.SuggestedLiquidPercent;
                handle.SetThrustPercentage(targetPct, propagateToSymmetry: true);
                updatedCount++;
            }

            if (updatedCount > 0 && EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
            {
                GameEvents.onEditorShipModified.Fire(EditorLogic.fetch.ship);
            }

            if (_window != null)
            {
                _window.SetFeedback(string.Format("Aplicado em {0} motor(es) do estagio S{1}.", updatedCount, launchStage));
                _feedbackClearTime = Time.unscaledTime + 4f;
            }

            Recalculate();
        }

        private float ComputeCurrentLimiterChecksum()
        {
            float sum = 0f;
            for (int i = 0; i < _engineHandles.Count; i++)
            {
                IEngineHandle h = _engineHandles[i];
                if (!h.IsEnabled) continue;
                sum += h.CurrentThrustPercentage * (i + 1);
            }
            return sum;
        }

        private static double ResolveAltitudeMeters(CelestialBody body, int preset)
        {
            if (body == null || !body.atmosphere) return 0.0;

            switch (preset)
            {
                case 0: return 0.0;
                case 1: return System.Math.Min(10000.0, body.atmosphereDepth * 0.25);
                case 2: return System.Math.Min(25000.0, body.atmosphereDepth * 0.55);
                default: return body.atmosphereDepth + 1000.0; // Vacuo
            }
        }
    }
}
