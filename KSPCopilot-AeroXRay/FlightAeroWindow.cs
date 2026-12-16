using System;
using UnityEngine;
using KSPCopilot.Core.Flight;
using KSPCopilot.Core.UI;
using KSPCopilot.Math.Aerodynamics;

namespace KSPCopilot.AeroXRay
{
    internal sealed class FlightAeroWindow : CopilotWindowBase
    {
        private static readonly string[] RankTags = { "#1", "#2", "#3" };
        private static readonly string[] EmptyRankLabels = { "#1 — (sem dados)", "#2 — (sem dados)", "#3 — (sem dados)" };

        private readonly Action _onToggleHighlight;
        private readonly Action _onResetAscent;
        private readonly Action _onClose;

        // Strings cacheadas atualizadas a 5 Hz (0.20s) em vez de 120-240x/s no OnGUI
        private float _nextTextRefreshTime;
        private bool _hadReportCard;
        private AscentReportCard _cachedCardRef;

        private string _totalDragText = "0.00 kN";
        private string _dynPressText = "0.00 kPa";
        private string _aoaText = "0.0°";

        private readonly bool[] _topHasData = new bool[3];
        private readonly string[] _topTitles = { string.Empty, string.Empty, string.Empty };
        private readonly string[] _topDragTexts = { string.Empty, string.Empty, string.Empty };
        private readonly string[] _topShareTexts = { string.Empty, string.Empty, string.Empty };

        private string _gravLossText = "0.0";
        private string _dragLossText = "0.0";
        private string _steerLossText = "0.0";
        private string _totalLossText = "0.0";
        private string _peakQText = "0.0 kPa";

        private string _cardImpulsePeakText = string.Empty;
        private string _cardGravText = string.Empty;
        private string _cardDragText = string.Empty;
        private string _cardSteerText = string.Empty;
        private string _cardTotalText = string.Empty;

        // Insignificant drag / clean aero UX
        private bool _isDragInsignificant;
        private bool _isAeroClean;

        public FlightTelemetryService Telemetry { get; set; }
        public bool HighlightEnabled { get; set; }

        // Cached GUILayoutOption arrays to avoid per-frame allocations
        private static readonly GUILayoutOption[] OptW30 = { GUILayout.Width(30f) };
        private static readonly GUILayoutOption[] OptW45 = { GUILayout.Width(45f) };
        private static readonly GUILayoutOption[] OptW50 = { GUILayout.Width(50f) };
        private static readonly GUILayoutOption[] OptW55 = { GUILayout.Width(55f) };
        private static readonly GUILayoutOption[] OptW60 = { GUILayout.Width(60f) };
        private static readonly GUILayoutOption[] OptW70 = { GUILayout.Width(70f) };
        private static readonly GUILayoutOption[] OptW75 = { GUILayout.Width(75f) };
        private static readonly GUILayoutOption[] OptW76 = { GUILayout.Width(76f) };
        private static readonly GUILayoutOption[] OptW80 = { GUILayout.Width(80f) };
        private static readonly GUILayoutOption[] OptW90 = { GUILayout.Width(90f) };
        private static readonly GUILayoutOption[] OptW100 = { GUILayout.Width(100f) };
        private static readonly GUILayoutOption[] OptW150 = { GUILayout.Width(150f) };

        public FlightAeroWindow(Action onToggleHighlight, Action onResetAscent, Action onClose = null)
            : base("flight_aero_xray", "Raio-X Aerodinâmico", 40f, 120f, 326f, 100f)
        {
            _onToggleHighlight = onToggleHighlight;
            _onResetAscent = onResetAscent;
            _onClose = onClose;
        }

        protected override void OnCloseRequested()
        {
            if (_onClose != null) _onClose();
            else base.OnCloseRequested();
        }

        protected override void DrawContents()
        {
            if (Telemetry == null)
            {
                GUILayout.Label("Telemetria indisponível", CopilotTheme.MutedLabelStyle);
                return;
            }

            if (Event.current.type == EventType.Layout)
            {
                RefreshCachedStringsIfNeeded();
            }

            DrawLiveDragSummary();
            GUILayout.Space(6);
            DrawTopDragVillains();
            GUILayout.Space(6);
            DrawDvLossCard();
            GUILayout.Space(6);

            if (Telemetry.ReportCard != null)
            {
                DrawReportCard();
            }
        }

        private void RefreshCachedStringsIfNeeded()
        {
            bool hasCard = Telemetry.ReportCard != null;
            if (hasCard != _hadReportCard)
            {
                _hadReportCard = hasCard;
                InvalidateLayout();
            }

            if (hasCard && !ReferenceEquals(_cachedCardRef, Telemetry.ReportCard))
            {
                _cachedCardRef = Telemetry.ReportCard;
                _cardImpulsePeakText = string.Format("{0:F1} kN·s  |  Q máx: {1:F1} kPa", _cachedCardRef.TopCumulativeImpulseKNs, _cachedCardRef.PeakDynamicPressureKpa);
                _cardGravText = string.Format("Grav: {0:F1}", _cachedCardRef.GravityLossMs);
                _cardDragText = string.Format("Arr: {0:F1}", _cachedCardRef.DragLossMs);
                _cardSteerText = string.Format("Dir: {0:F1} m/s", _cachedCardRef.SteeringLossMs);
                _cardTotalText = string.Format("{0:F1} m/s", _cachedCardRef.TotalLossMs);
                InvalidateLayout();
            }
            else if (!hasCard)
            {
                _cachedCardRef = null;
            }

            if (Time.unscaledTime < _nextTextRefreshTime) return;
            _nextTextRefreshTime = Time.unscaledTime + 0.20f;

            _totalDragText = string.Format("{0:F2} kN", Telemetry.TotalDragKN);
            _dynPressText = string.Format("{0:F2} kPa", Telemetry.DynamicPressureKpa);
            _aoaText = string.Format("{0:F1}°", Telemetry.AoaDeg);

            // Insignificant drag filter & clean aerodynamics classification
            bool insignificant = Telemetry.TotalDragKN < 0.5 || Telemetry.DynamicPressureKpa < 0.1;
            bool wasInsignificant = _isDragInsignificant;
            bool wasClean = _isAeroClean;
            bool topPresenceChanged = false;

            if (insignificant)
            {
                _isDragInsignificant = true;
                _isAeroClean = false;
                for (int i = 0; i < 3; i++)
                {
                    if (_topHasData[i])
                    {
                        _topHasData[i] = false;
                        topPresenceChanged = true;
                    }
                }
            }
            else
            {
                _isDragInsignificant = false;
                for (int i = 0; i < 3; i++)
                {
                    TopDragEntry entry = Telemetry.GetTopDrag(i);
                    bool hasData = entry != null && entry.DragKN >= 0.1;
                    if (hasData != _topHasData[i])
                    {
                        _topHasData[i] = hasData;
                        topPresenceChanged = true;
                    }

                    if (hasData)
                    {
                        _topTitles[i] = entry.PartTitle;
                        _topDragTexts[i] = string.Format("{0:F2} kN", entry.DragKN);
                        _topShareTexts[i] = string.Format("({0:F1}%)", entry.SharePercent);
                    }
                }

                TopDragEntry topEntry = Telemetry.GetTopDrag(0);
                _isAeroClean = _topHasData[0] && topEntry != null && topEntry.SharePercent < 12.0 && topEntry.DragKN < 2.0;
            }

            if (topPresenceChanged || _isDragInsignificant != wasInsignificant || _isAeroClean != wasClean)
            {
                InvalidateLayout();
            }

            DvLossState state = Telemetry.LossState;
            _gravLossText = state.GravityLossMs.ToString("F1");
            _dragLossText = state.DragLossMs.ToString("F1");
            _steerLossText = state.SteeringLossMs.ToString("F1");
            _totalLossText = state.TotalLossMs.ToString("F1");
            _peakQText = string.Format("{0:F1} kPa", state.PeakDynamicPressureKpa);
        }

        private void DrawLiveDragSummary()
        {
            GUILayout.BeginHorizontal(CopilotTheme.CardStyle);
            {
                GUILayout.BeginVertical();
                {
                    GUILayout.Label("ARRASTO AO VIVO", CopilotTheme.SectionHeaderStyle);

                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Arrast. Total:", CopilotTheme.LabelStyle, OptW90);
                    GUILayout.Label(_totalDragText, CopilotTheme.ValueLabelStyle, OptW80);
                    GUILayout.Label("Press. Din.:", CopilotTheme.LabelStyle, OptW70);
                    GUILayout.Label(_dynPressText, CopilotTheme.ValueLabelStyle, OptW80);
                    GUILayout.Label("AoA:", CopilotTheme.LabelStyle, OptW30);
                    GUILayout.Label(_aoaText, CopilotTheme.ValueLabelStyle, OptW50);
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();

                GUILayout.BeginVertical(OptW100);
                {
                    string highlightLabel = HighlightEnabled ? "Highlight 3D [Alt+P]: ON" : "Highlight 3D [Alt+P]: OFF";
                    GUIStyle highlightStyle = HighlightEnabled ? CopilotTheme.AccentButtonStyle : CopilotTheme.ButtonStyle;
                    if (GUILayout.Button(highlightLabel, highlightStyle))
                    {
                        _onToggleHighlight?.Invoke();
                    }

                    if (GUILayout.Button("Reset Subida", CopilotTheme.ButtonStyle))
                    {
                        _onResetAscent?.Invoke();
                    }
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawTopDragVillains()
        {
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("TOP 3 VILÕES DE ARRASTO", CopilotTheme.SectionHeaderStyle);

                if (_isDragInsignificant)
                {
                    GUILayout.Label("Arrasto insignificante (alta atmosfera / vácuo)", CopilotTheme.MutedLabelStyle);
                }
                else
                {
                    if (_isAeroClean)
                    {
                        GUILayout.Label("Aerodinâmica limpa — arrasto bem distribuído", CopilotTheme.MutedLabelStyle);
                    }

                    for (int i = 0; i < 3; i++)
                    {
                        if (!_topHasData[i])
                        {
                            GUILayout.Label(EmptyRankLabels[i], CopilotTheme.MutedLabelStyle);
                            continue;
                        }

                        GUIStyle badgeStyle = _isAeroClean ? CopilotTheme.BadgeGrayStyle
                            : (i == 0 ? CopilotTheme.BadgeRedStyle
                                : i == 1 ? CopilotTheme.BadgeYellowStyle
                                : CopilotTheme.BadgeGrayStyle);

                        GUILayout.BeginHorizontal();
                        {
                            GUILayout.Label(RankTags[i], badgeStyle, OptW30);
                            GUILayout.Label(_topTitles[i], CopilotTheme.LabelStyle, OptW150);
                            GUILayout.Label(_topDragTexts[i], CopilotTheme.ValueLabelStyle, OptW70);
                            GUILayout.Label(_topShareTexts[i], CopilotTheme.MutedLabelStyle, OptW50);
                        }
                        GUILayout.EndHorizontal();
                    }
                }
            }
            GUILayout.EndVertical();
        }

        private void DrawDvLossCard()
        {
            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("PERDAS DE ΔV (m/s)", CopilotTheme.SectionHeaderStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Gravidade:", CopilotTheme.LabelStyle, OptW75);
                GUILayout.Label(_gravLossText, CopilotTheme.ValueLabelStyle, OptW60);
                GUILayout.Label("Arrasto:", CopilotTheme.LabelStyle, OptW55);
                GUILayout.Label(_dragLossText, CopilotTheme.ValueLabelStyle, OptW60);
                GUILayout.Label("Direção:", CopilotTheme.LabelStyle, OptW50);
                GUILayout.Label(_steerLossText, CopilotTheme.ValueLabelStyle, OptW60);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Total:", CopilotTheme.LabelStyle, OptW45);
                GUILayout.Label(_totalLossText, CopilotTheme.BigMetricStyle, OptW100);
                GUILayout.Label("Q máx:", CopilotTheme.LabelStyle, OptW45);
                GUILayout.Label(_peakQText, CopilotTheme.ValueLabelStyle, OptW90);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private void DrawReportCard()
        {
            AscentReportCard card = Telemetry.ReportCard;

            GUILayout.BeginVertical(CopilotTheme.CardStyle);
            {
                GUILayout.Label("BOLETIM PÓS-ASCENSÃO (CONGELADO)", CopilotTheme.SectionHeaderStyle);

                GUILayout.Label(card.Diagnosis, CopilotTheme.LabelStyle);

                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Maior vilão:", CopilotTheme.MutedLabelStyle, OptW76);
                GUILayout.Label(card.TopCumulativePartTitle, CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Impulso arrasto:", CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(_cardImpulsePeakText, CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label(_cardGravText, CopilotTheme.LabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(_cardDragText, CopilotTheme.LabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(_cardSteerText, CopilotTheme.LabelStyle);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Perda total:", CopilotTheme.MutedLabelStyle);
                GUILayout.FlexibleSpace();
                GUILayout.Label(_cardTotalText, CopilotTheme.ValueLabelStyle);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
    }
}