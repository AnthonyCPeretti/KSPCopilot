using System;
using System.Collections.Generic;
using KSPCopilot.Core;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.Settings;
using KSPCopilot.Core.Visuals;
using KSPCopilot.Math.Aerodynamics;
using UnityEngine;

namespace KSPCopilot.AeroXRay
{
    /// <summary>
    /// Pre-inspecao aerodinamica estatica no VAB/SPH: detecta nos frontais abertos,
    /// estima Top 3 viloes de arrasto via DragCubes, avalia estabilidade (aletas vs CoM)
    /// e oferece Highlight 3D das Top 3 pecas.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public sealed class VabAeroInspectorAddon : MonoBehaviour, ICopilotModule, IEditorTabModule
    {
        private const string ModuleId = "vab_aero_xray";
        private const string PrefVisible = "vab_aero_visible";
        private const int DragFaceYp = 2; // Face +Y (topo/frente na direcao axial no VAB)

        private readonly List<VabAeroPartInfo> _partInfos = new List<VabAeroPartInfo>(128);
        private readonly Dictionary<int, Part> _partsByKey = new Dictionary<int, Part>(128);
        private readonly List<Part> _rankedHighlightParts = new List<Part>(3);

        private VabAeroWindow _window;
        private VabAeroInspectionReport _report;
        private string _cachedStatusBadge = "Sem peças";
        private bool _highlightEnabled;
        private bool _dirty = true;
        private float _nextAllowedInspectTime;

        public string Id { get { return ModuleId; } }
        public string DisplayName
        {
            get { return EditorDriver.editorFacility == EditorFacility.SPH ? "Raio-X Aero (SPH)" : "Raio-X Aero (VAB)"; }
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

        // IEditorTabModule implementation
        public string TabLabel { get { return "Aero"; } }
        public int TabOrder { get { return 1; } }

        public void DrawTabContents()
        {
            if (_window != null) _window.DrawEmbeddedContents();
        }

        public void OnSelectedBodyChanged(CelestialBody body)
        {
            // No-op for this module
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
            _window = new VabAeroWindow(ToggleHighlight)
            {
                IsVisible = false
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
            bool shouldRun = CopilotEditorContext.IsEditorPanelOpen || _highlightEnabled;
            if (_dirty && shouldRun && Time.unscaledTime >= _nextAllowedInspectTime)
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

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void ToggleHighlight()
        {
            _highlightEnabled = !_highlightEnabled;
            if (_window != null) _window.HighlightEnabled = _highlightEnabled;
            ApplyHighlightIfNeeded();
        }

        private void RunInspection()
        {
            ShipConstruct ship = EditorLogic.fetch != null ? EditorLogic.fetch.ship : null;
            _partInfos.Clear();
            _partsByKey.Clear();

            if (ship == null || ship.Parts == null || ship.Parts.Count == 0)
            {
                _report = VabAeroInspector.Inspect(_partInfos);
                UpdateCachedBadge();
                if (_window != null) _window.SetReport(_report);
                PartHighlightService.ClearAll();
                return;
            }

            bool isSph = EditorDriver.editorFacility == EditorFacility.SPH;
            Vector3 forwardAxis = isSph ? Vector3.forward : Vector3.up;

            // Calcula Centro de Massa 3D ponderado por massa umida (ignorando LaunchClamps)
            double totalMass = 0.0;
            Vector3d weightedPos = Vector3d.zero;
            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part p = ship.Parts[i];
                if (p == null || IsLaunchClamp(p)) continue;

                double m = p.mass + p.GetResourceMass();
                if (m <= 0.0) continue;
                totalMass += m;
                Vector3 pos = p.transform.position;
                weightedPos += new Vector3d(pos.x, pos.y, pos.z) * m;
            }
            Vector3 comPos = totalMass > 0.0
                ? new Vector3((float)(weightedPos.x / totalMass), (float)(weightedPos.y / totalMass), (float)(weightedPos.z / totalMass))
                : Vector3.zero;

            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part p = ship.Parts[i];
                if (p == null || IsLaunchClamp(p)) continue;

                int key = p.GetInstanceID();
                _partsByKey[key] = p;

                bool hasOpenTop;
                int openNodeSize;
                CheckOpenTopStackNode(p, forwardAxis, out hasOpenTop, out openNodeSize);

                double frontalScore = EstimateFrontalDragScore(p, forwardAxis);

                bool isFin;
                bool isCtrl;
                bool pitchOn;
                bool yawOn;
                bool rollOn;
                double finLift;
                CheckAeroFin(p, out isFin, out isCtrl, out pitchOn, out yawOn, out rollOn, out finLift);

                var info = new VabAeroPartInfo
                {
                    PartKey = key,
                    PartTitle = p.partInfo != null ? p.partInfo.title : p.name,
                    IsShielded = p.ShieldedFromAirstream,
                    HasOpenTopStackNode = hasOpenTop,
                    OpenTopNodeSize = openNodeSize,
                    FrontalAreaDragScore = frontalScore,
                    IsAeroFinOrControlSurface = isFin,
                    IsControlSurface = isCtrl,
                    PitchEnabled = pitchOn,
                    YawEnabled = yawOn,
                    RollEnabled = rollOn,
                    VerticalOffsetFromComMeters = Vector3.Dot(p.transform.position - comPos, forwardAxis),
                    FinLiftRating = finLift
                };

                _partInfos.Add(info);
            }

            _report = VabAeroInspector.Inspect(_partInfos, isSph);
            UpdateCachedBadge();
            if (_window != null)
            {
                _window.SetReport(_report);
                _window.HighlightEnabled = _highlightEnabled;
            }

            CopilotEditorContext.RequestLayoutRefresh();
            ApplyHighlightIfNeeded();
        }

        private void UpdateCachedBadge()
        {
            if (_report == null)
            {
                _cachedStatusBadge = "Sem peças";
            }
            else if (_report.OpenTopNodeCount > 0)
            {
                _cachedStatusBadge = string.Format("{0} nó(s) aberto(s)", _report.OpenTopNodeCount);
            }
            else
            {
                _cachedStatusBadge = _report.StabilityStatus == AeroStabilityStatus.Good
                    ? "Estabilidade OK"
                    : _report.StabilityHeadline;
            }
        }

        private void ApplyHighlightIfNeeded()
        {
            if (!_highlightEnabled || _report == null || _report.TopDragCandidates.Count == 0)
            {
                PartHighlightService.ClearAll();
                return;
            }

            _rankedHighlightParts.Clear();
            for (int i = 0; i < _report.TopDragCandidates.Count && i < 3; i++)
            {
                Part p;
                if (_partsByKey.TryGetValue(_report.TopDragCandidates[i].PartKey, out p) && p != null)
                {
                    _rankedHighlightParts.Add(p);
                }
            }

            PartHighlightService.HighlightRankedParts(_rankedHighlightParts);
        }

        private static void CheckOpenTopStackNode(Part part, Vector3 forwardAxis, out bool hasOpenTop, out int nodeSize)
        {
            hasOpenTop = false;
            nodeSize = 0;

            if (part.attachNodes == null) return;

            // Coifa procedural com carenagem montada fecha aerodinamicamente o topo
            ModuleProceduralFairing fairing = part.FindModuleImplementing<ModuleProceduralFairing>();
            if (fairing != null && fairing.Panels != null && fairing.Panels.Count > 0)
            {
                return;
            }

            bool isServiceOrCargoBay =
                part.FindModuleImplementing<ModuleServiceModule>() != null ||
                part.FindModuleImplementing<ModuleCargoBay>() != null;

            for (int i = 0; i < part.attachNodes.Count; i++)
            {
                AttachNode node = part.attachNodes[i];
                if (node == null || node.nodeType != AttachNode.NodeType.Stack) continue;
                if (node.attachedPart != null) continue;

                // Ignora nos internos de interstage / payload / baia de servico (ex.: AE-FF3 e SM-25)
                if (IsInternalAttachNode(node.id, isServiceOrCargoBay))
                {
                    continue;
                }

                // Direcao mundial do no projetada no eixo frontal (VAB: +Y, SPH: +Z)
                Vector3 worldDir = part.transform.TransformDirection(node.orientation);
                if (Vector3.Dot(worldDir, forwardAxis) > 0.65f)
                {
                    hasOpenTop = true;
                    if (node.size > nodeSize) nodeSize = node.size;
                }
            }
        }

        private static bool IsInternalAttachNode(string nodeId, bool isServiceOrCargoBay)
        {
            if (string.IsNullOrEmpty(nodeId)) return false;

            if (nodeId.IndexOf("interstage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nodeId.IndexOf("core_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nodeId.IndexOf("inner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nodeId.IndexOf("payload", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (isServiceOrCargoBay && !string.Equals(nodeId, "top", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        private static bool IsFrontFaceOccludedByStack(Part part, Vector3 forwardAxis)
        {
            if (part.attachNodes == null) return false;

            for (int i = 0; i < part.attachNodes.Count; i++)
            {
                AttachNode node = part.attachNodes[i];
                if (node == null || node.nodeType != AttachNode.NodeType.Stack || node.attachedPart == null) continue;

                // Check if the stack node faces forward (dot > 0.65)
                Vector3 worldDir = part.transform.TransformDirection(node.orientation);
                if (Vector3.Dot(worldDir, forwardAxis) <= 0.65f) continue;

                // Check the attached part for a matching node pointing back
                Part attached = node.attachedPart;
                if (attached.attachNodes == null) continue;

                bool foundMatch = false;
                for (int j = 0; j < attached.attachNodes.Count; j++)
                {
                    AttachNode other = attached.attachNodes[j];
                    if (other == null || other.nodeType != AttachNode.NodeType.Stack) continue;
                    if (other.attachedPart != part) continue;

                    // Found matching node pointing back to this part
                    foundMatch = true;
                    // If the attached part's node size is >= this part's node size, front face is covered
                    if (other.size >= node.size)
                    {
                        return true;
                    }
                    break;
                }

                // If no matching node found but part is attached, assume covered
                if (!foundMatch && attached != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static double EstimateFrontalDragScore(Part part, Vector3 forwardAxis)
        {
            // Check if front face is occluded by a stack part
            if (IsFrontFaceOccludedByStack(part, forwardAxis))
            {
                return 0.0;
            }

            if (part.DragCubes == null) return 0.0;

            // Determina qual face do DragCube (0=XP, 1=XN, 2=YP, 3=YN, 4=ZP, 5=ZN) encara o fluxo frontal
            Vector3 localFwd = part.transform.InverseTransformDirection(forwardAxis);
            int faceIdx = DragFaceYp;
            float ax = Mathf.Abs(localFwd.x);
            float ay = Mathf.Abs(localFwd.y);
            float az = Mathf.Abs(localFwd.z);

            if (ax >= ay && ax >= az)
            {
                faceIdx = localFwd.x >= 0f ? 0 : 1;
            }
            else if (ay >= ax && ay >= az)
            {
                faceIdx = localFwd.y >= 0f ? 2 : 3;
            }
            else
            {
                faceIdx = localFwd.z >= 0f ? 4 : 5;
            }

            double area = 0.0;
            double cd = 0.0;
            float[] areas = part.DragCubes.WeightedArea;
            float[] drags = part.DragCubes.WeightedDrag;
            if (areas != null && drags != null && areas.Length >= 6 && drags.Length >= 6)
            {
                area = areas[faceIdx];
                cd = drags[faceIdx];
            }

            // Fallback no Editor quando WeightedArea ainda nao foi calculado (ex.: nave recem-carregada no SPH)
            if ((area <= 0.0 || cd <= 0.0) && part.DragCubes.Cubes != null && part.DragCubes.Cubes.Count > 0)
            {
                double weightSum = 0.0;
                double wArea = 0.0;
                double wCd = 0.0;
                for (int i = 0; i < part.DragCubes.Cubes.Count; i++)
                {
                    DragCube c = part.DragCubes.Cubes[i];
                    if (c == null || c.Area == null || c.Drag == null || c.Area.Length < 6 || c.Drag.Length < 6) continue;
                    double w = c.Weight > 0f ? c.Weight : 0.0;
                    if (w > 0.0)
                    {
                        wArea += c.Area[faceIdx] * w;
                        wCd += c.Drag[faceIdx] * w;
                        weightSum += w;
                    }
                }

                if (weightSum > 0.0)
                {
                    area = wArea / weightSum;
                    cd = wCd / weightSum;
                }
                else
                {
                    DragCube first = part.DragCubes.Cubes[0];
                    if (first != null && first.Area != null && first.Drag != null && first.Area.Length >= 6 && first.Drag.Length >= 6)
                    {
                        area = first.Area[faceIdx];
                        cd = first.Drag[faceIdx];
                    }
                }
            }

            if (area <= 0.0 || cd <= 0.0) return 0.0;

            return area * cd;
        }

        private static void CheckAeroFin(
            Part part,
            out bool isFin,
            out bool isControlSurface,
            out bool pitchEnabled,
            out bool yawEnabled,
            out bool rollEnabled,
            out double liftRating)
        {
            isFin = false;
            isControlSurface = false;
            pitchEnabled = false;
            yawEnabled = false;
            rollEnabled = false;
            liftRating = 0.0;
            if (part.Modules == null) return;

            bool isAeroCategory = part.partInfo != null && part.partInfo.category == PartCategories.Aero;

            for (int i = 0; i < part.Modules.Count; i++)
            {
                // Superficies de controle (aletas moveis / lemes / ailerons / canards)
                ModuleControlSurface ctrl = part.Modules[i] as ModuleControlSurface;
                if (ctrl != null && ctrl.deflectionLiftCoeff > 0.05f)
                {
                    isFin = true;
                    isControlSurface = true;
                    if (!ctrl.ignorePitch) pitchEnabled = true;
                    if (!ctrl.ignoreYaw) yawEnabled = true;
                    if (!ctrl.ignoreRoll) rollEnabled = true;
                    liftRating += ctrl.deflectionLiftCoeff;
                    continue;
                }

                // Aletas/asas fixas: ignora body-lift de capsulas (mk1-3pod), escudos termicos e fuselagens Mk2/Mk3
                ModuleLiftingSurface mls = part.Modules[i] as ModuleLiftingSurface;
                if (mls != null && isAeroCategory && mls.useInternalDragModel && mls.deflectionLiftCoeff > 0.05f)
                {
                    isFin = true;
                    liftRating += mls.deflectionLiftCoeff;
                }
            }
        }

        private static bool IsLaunchClamp(Part part)
        {
            if (part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                if (part.Modules[i] is LaunchClamp) return true;
            }
            return false;
        }
    }
}

