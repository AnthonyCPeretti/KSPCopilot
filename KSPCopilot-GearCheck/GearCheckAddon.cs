using System;
using System.Collections.Generic;
using KSPCopilot.Core;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.Settings;
using KSPCopilot.Core.Visuals;
using KSPCopilot.Math.LandingGear;
using UnityEngine;

namespace KSPCopilot.GearCheck
{
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public sealed class GearCheckAddon : MonoBehaviour, IEditorTabModule
    {
        private const string ModuleId = "gear_check";
        private const string PrefVisible = "gear_check_visible";

        private readonly Dictionary<int, Part> _partsByKey = new Dictionary<int, Part>(64);
        private readonly List<GearPartScanner.WheelControlCache> _wheelControlCache = new List<GearPartScanner.WheelControlCache>(16);
        private readonly List<Part> _rankedHighlightParts = new List<Part>(3);

        private GearCheckWindow _window;
        private GearInspectionReport _report;
        private string _cachedStatusBadge = "Sem trem de pouso";
        private CelestialBody _selectedBody;
        private bool _highlightEnabled;
        private bool _dirty = true;
        private float _nextAllowedInspectTime;
        private float _nextChecksumTime;
        private float _lastFeedbackTime;
        private string _lastFeedback;
        private float _lastChecksum;

        public string Id { get { return ModuleId; } }
        public string DisplayName
        {
            get { return EditorDriver.editorFacility == EditorFacility.SPH ? "Trem & Pista (SPH)" : "Pouso & Estabilidade (VAB)"; }
        }
        public CopilotScene SupportedScenes { get { return CopilotScene.Editor; } }

        public string TabLabel
        {
            get { return EditorDriver.editorFacility == EditorFacility.SPH ? "Trem & Pista" : "Pouso"; }
        }

        public int TabOrder { get { return 2; } }

        public bool IsVisible
        {
            get { return _window != null && _window.IsVisible; }
            set
            {
                if (_window == null) return;
                _window.IsVisible = value;
                CopilotSettings.Instance.SetBool(PrefVisible, value, saveImmediately: true);
                if (!value && _highlightEnabled)
                {
                    _highlightEnabled = false;
                    _window.HighlightEnabled = false;
                    PartHighlightService.ClearAll();
                }
                else if (value)
                {
                    MarkDirty();
                }
            }
        }

        public string StatusBadge
        {
            get { return _cachedStatusBadge; }
        }

        public void DrawTabContents()
        {
            if (_window != null) _window.DrawEmbeddedContents();
        }

        public void OnSelectedBodyChanged(CelestialBody body)
        {
            _selectedBody = body;
            MarkDirty();
        }

        public void OnTabActivated()
        {
            MarkDirty();
        }

        public void OnEditorWindowClosed()
        {
            if (_highlightEnabled)
            {
                _highlightEnabled = false;
                if (_window != null) _window.HighlightEnabled = false;
                PartHighlightService.ClearAll();
            }
        }

        private void Start()
        {
            _selectedBody = CopilotEditorContext.SelectedBody;
            _window = new GearCheckWindow(
                ApplySuggestedFixes,
                ToggleHighlight)
            {
                IsVisible = false,
                HighlightEnabled = false
            };

            CopilotRegistry.Register(this);
            HookEvents();
            MarkDirty();
        }

        private void OnDestroy()
        {
            UnhookEvents();
            PartHighlightService.ClearAll();
            CopilotRegistry.Unregister(this);
            if (_window != null) _window.Cleanup();
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(_lastFeedback) && Time.unscaledTime - _lastFeedbackTime > 4f)
            {
                _lastFeedback = null;
                if (_window != null) _window.SetFeedback(null);
            }

            bool panelOpen = CopilotEditorContext.IsEditorPanelOpen;
            if (panelOpen && Time.unscaledTime >= _nextChecksumTime)
            {
                _nextChecksumTime = Time.unscaledTime + 0.4f;
                float checksum = GearPartScanner.ComputeControlsChecksum(_wheelControlCache);
                if (Mathf.Abs(checksum - _lastChecksum) > 0.001f)
                {
                    _lastChecksum = checksum;
                    MarkDirty();
                }
            }

            if (_dirty && (panelOpen || _highlightEnabled) && Time.unscaledTime >= _nextAllowedInspectTime)
            {
                _dirty = false;
                _nextAllowedInspectTime = Time.unscaledTime + 0.15f;
                RunInspection();
            }
        }

        private void HookEvents()
        {
            GameEvents.onEditorShipModified.Add(OnShipModified);
            GameEvents.onEditorRestart.Add(OnEditorReset);
            GameEvents.onEditorStarted.Add(OnEditorReset);
            GameEvents.onEditorLoad.Add(OnEditorLoad);
            GameEvents.onEditorPartEvent.Add(OnEditorPartEvent);
        }

        private void UnhookEvents()
        {
            GameEvents.onEditorShipModified.Remove(OnShipModified);
            GameEvents.onEditorRestart.Remove(OnEditorReset);
            GameEvents.onEditorStarted.Remove(OnEditorReset);
            GameEvents.onEditorLoad.Remove(OnEditorLoad);
            GameEvents.onEditorPartEvent.Remove(OnEditorPartEvent);
        }

        private void OnShipModified(ShipConstruct ship) { MarkDirty(); }
        private void OnEditorReset() { MarkDirty(); }
        private void OnEditorLoad(ShipConstruct ship, KSP.UI.Screens.CraftBrowserDialog.LoadType loadType) { MarkDirty(); }
        private void OnEditorPartEvent(ConstructionEventType evt, Part part) { MarkDirty(); }

        private void MarkDirty() { _dirty = true; }

        private void RunInspection()
        {
            ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
            _partsByKey.Clear();

            bool isSph = EditorDriver.editorFacility == EditorFacility.SPH;
            _selectedBody = CopilotEditorContext.SelectedBody ?? FlightGlobals.GetHomeBody();
            double gravityMs2 = _selectedBody != null ? _selectedBody.GeeASL * 9.80665 : 9.80665;

            GearInspectionInput input = GearPartScanner.ScanShip(ship, isSph, gravityMs2, _partsByKey, _wheelControlCache);
            _report = GearAnalyzer.Analyze(input);
            _lastChecksum = GearPartScanner.ComputeControlsChecksum(_wheelControlCache);
            UpdateCachedBadge();

            if (_window != null)
            {
                _window.SetState(_report, _selectedBody, _highlightEnabled);
            }

            CopilotEditorContext.RequestLayoutRefresh();

            ApplyHighlightIfNeeded();
        }

        private void UpdateCachedBadge()
        {
            if (_report == null || _report.UnitCount == 0)
                _cachedStatusBadge = "Sem trem de pouso";
            else if (_report.DangerCount > 0)
                _cachedStatusBadge = string.Format("{0} erro(s), {1} aviso(s)", _report.DangerCount, _report.WarningCount);
            else if (_report.WarningCount > 0)
                _cachedStatusBadge = string.Format("{0} aviso(s)", _report.WarningCount);
            else
                _cachedStatusBadge = string.Format("OK ({0} un.)", _report.UnitCount);
        }

        private void ApplySuggestedFixes()
        {
            int updated = GearPartScanner.ApplyFixes(_report.SuggestedFixes, _partsByKey);
            if (updated > 0)
            {
                ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
                if (ship != null) GameEvents.onEditorShipModified.Fire(ship);
                SetFeedback(string.Format("Corrigido em {0} roda(s).", updated));
                RunInspection();
            }
        }

        private void ToggleHighlight()
        {
            _highlightEnabled = !_highlightEnabled;
            if (_window != null) _window.HighlightEnabled = _highlightEnabled;
            ApplyHighlightIfNeeded();
        }

        private void ApplyHighlightIfNeeded()
        {
            if (!_highlightEnabled || _report == null || _report.FlaggedPartKeys.Count == 0)
            {
                PartHighlightService.ClearAll();
                return;
            }

            _rankedHighlightParts.Clear();
            for (int i = 0; i < _report.FlaggedPartKeys.Count && i < 3; i++)
            {
                Part p;
                if (_partsByKey.TryGetValue(_report.FlaggedPartKeys[i], out p) && p != null)
                    _rankedHighlightParts.Add(p);
            }

            PartHighlightService.HighlightRankedParts(_rankedHighlightParts);
        }

        private void SetFeedback(string msg)
        {
            _lastFeedback = msg;
            _lastFeedbackTime = Time.unscaledTime;
            if (_window != null) _window.SetFeedback(msg);
            CopilotEditorContext.RequestLayoutRefresh();
        }
    }
}