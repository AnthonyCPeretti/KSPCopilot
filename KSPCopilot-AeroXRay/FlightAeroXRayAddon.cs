using System.Collections.Generic;
using KSPCopilot.Core.Flight;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.Settings;
using KSPCopilot.Core.Visuals;
using KSPCopilot.Math.Aerodynamics;
using UnityEngine;

namespace KSPCopilot.AeroXRay
{
    /// <summary>
    /// Pilar 2 em Voo: Raio-X de Aerodinamica (Top 3 arrasto real + Highlight 3D toggle Alt+P +
    /// perdas de dV Gravidade/Arrasto/Steering + Boletim final pos-ascensao).
    /// Consome o snapshot compartilhado do FlightTelemetryService sem varredura duplicada.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public sealed class FlightAeroXRayAddon : MonoBehaviour, ICopilotModule
    {
        private const string ModuleId = "flight_aero_xray";
        private const string PrefVisible = "flight_aero_visible";

        private readonly List<Part> _highlightBuffer = new List<Part>(3);

        private FlightAeroWindow _window;
        private bool _highlightEnabled;
        private bool _consumerRegistered;
        private float _nextHighlightRefreshTime;
        private float _nextBadgeRefreshTime;
        private string _cachedStatusBadge = "Aguardando voo";

        public string Id { get { return ModuleId; } }
        public string DisplayName { get { return "Raio-X Aero (Voo)"; } }
        public CopilotScene SupportedScenes { get { return CopilotScene.Flight; } }

        public bool IsVisible
        {
            get { return _window != null && _window.IsVisible; }
            set
            {
                if (_window == null) return;
                _window.IsVisible = value;
                CopilotSettings.Instance.SetBool(PrefVisible, value, saveImmediately: true);
                SyncConsumerState();
                if (!value && _highlightEnabled)
                {
                    _highlightEnabled = false;
                    _window.HighlightEnabled = false;
                    PartHighlightService.ClearAll();
                }
            }
        }

        public string StatusBadge
        {
            get
            {
                if (Time.unscaledTime >= _nextBadgeRefreshTime)
                {
                    _nextBadgeRefreshTime = Time.unscaledTime + 0.4f;
                    FlightTelemetryService tel = FlightTelemetryService.Instance;
                    if (tel == null)
                    {
                        _cachedStatusBadge = "Aguardando voo";
                    }
                    else if (tel.HasAscentFinished && tel.ReportCard != null)
                    {
                        _cachedStatusBadge = string.Format("Boletim: {0:F0} m/s", tel.ReportCard.TotalLossMs);
                    }
                    else
                    {
                        _cachedStatusBadge = string.Format("Arrasto {0:F1} kN", tel.TotalDragKN);
                    }
                }
                return _cachedStatusBadge;
            }
        }

        private void Start()
        {
            _window = new FlightAeroWindow(ToggleHighlight, ResetAscent, () => { IsVisible = false; })
            {
                IsVisible = false
            };

            CopilotRegistry.Register(this);
            SyncConsumerState();
        }

        private void OnDestroy()
        {
            if (_consumerRegistered && FlightTelemetryService.Instance != null)
            {
                FlightTelemetryService.Instance.UnregisterConsumer();
                _consumerRegistered = false;
            }

            PartHighlightService.ClearAll();
            CopilotRegistry.Unregister(this);
            if (_window != null) _window.Cleanup();
        }

        private void Update()
        {
            SyncConsumerState();

            // Hotkey Alt+P alterna o Highlight 3D das Top 3 pecas vilas (estilo F12 limpo)
            if ((Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) && Input.GetKeyDown(KeyCode.P))
            {
                ToggleHighlight();
            }

            FlightTelemetryService tel = FlightTelemetryService.Instance;
            if (_window != null)
            {
                _window.Telemetry = tel;
                _window.HighlightEnabled = _highlightEnabled;
            }

            if (_highlightEnabled && tel != null && Time.unscaledTime >= _nextHighlightRefreshTime)
            {
                _nextHighlightRefreshTime = Time.unscaledTime + 0.25f;
                RefreshFlightHighlights(tel);
            }
        }

        private void OnGUI()
        {
            if (_window != null)
            {
                _window.Draw();
            }
        }

        private void ToggleHighlight()
        {
            _highlightEnabled = !_highlightEnabled;
            if (_window != null) _window.HighlightEnabled = _highlightEnabled;

            if (!_highlightEnabled)
            {
                PartHighlightService.ClearAll();
            }
            else if (FlightTelemetryService.Instance != null)
            {
                RefreshFlightHighlights(FlightTelemetryService.Instance);
            }
        }

        private void ResetAscent()
        {
            if (FlightTelemetryService.Instance != null)
            {
                FlightTelemetryService.Instance.ResetAscent();
            }
            if (_highlightEnabled)
            {
                PartHighlightService.ClearAll();
            }
        }

        private void SyncConsumerState()
        {
            FlightTelemetryService tel = FlightTelemetryService.Instance;
            if (tel == null) return;

            bool shouldConsume = IsVisible || _highlightEnabled;
            if (shouldConsume && !_consumerRegistered)
            {
                tel.RegisterConsumer();
                _consumerRegistered = true;
            }
            else if (!shouldConsume && _consumerRegistered)
            {
                tel.UnregisterConsumer();
                _consumerRegistered = false;
            }
        }

        private void RefreshFlightHighlights(FlightTelemetryService tel)
        {
            // If drag is insignificant, clear highlights and return
            if (tel.TotalDragKN < 0.5 || tel.DynamicPressureKpa < 0.1)
            {
                PartHighlightService.ClearAll();
                return;
            }

            _highlightBuffer.Clear();
            int count = tel.TopDragCount;
            for (int i = 0; i < count && i < 3; i++)
            {
                TopDragEntry entry = tel.GetTopDrag(i);
                // Only highlight parts with drag >= 0.1 kN
                if (entry.DragKN < 0.1) continue;

                Part p = tel.TryGetPartByKey(entry.PartKey);
                if (p != null)
                {
                    _highlightBuffer.Add(p);
                }
            }

            PartHighlightService.HighlightRankedParts(_highlightBuffer);
        }
    }
}

