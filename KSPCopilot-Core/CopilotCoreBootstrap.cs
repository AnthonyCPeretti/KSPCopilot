using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.Settings;
using KSPCopilot.Core.UI;
using KSPCopilot.Core.Visuals;
using UnityEngine;

namespace KSPCopilot.Core
{
    /// <summary>
    /// Gerencia o botao unificado "Copilot" na ApplicationLauncher:
    /// - No VAB/SPH abre uma janela unica arrastavel com abas ([TWR] [Aero] [Trem]), seletor unico de corpo celeste, minimizar (-) e fechar (x).
    /// - Em Voo abre o hub arrastavel (com minimizar e fechar) para os modulos de voo.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class CopilotCoreBootstrap : MonoBehaviour
    {
        public const string ModVersion = "0.2.0";

        public static bool IsHubVisible { get; private set; }

        private ApplicationLauncherButton _toolbarButton;
        private CopilotUnifiedEditorWindow _editorWindow;
        private CopilotFlightHubWindow _flightHubWindow;
        private bool _toolbarEventsHooked;

        private void Awake()
        {
            DontDestroyOnLoad(this);
            _editorWindow = new CopilotUnifiedEditorWindow(CloseFromWindowButton);
            _flightHubWindow = new CopilotFlightHubWindow(CloseFromWindowButton);

            GameEvents.onGUIApplicationLauncherReady.Add(OnAppLauncherReady);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(OnAppLauncherDestroyed);
            GameEvents.onGameSceneLoadRequested.Add(OnSceneChange);
            GameEvents.onLevelWasLoaded.Add(HandleLevelWasLoaded);
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
            CopilotEditorContext.EditorLayoutInvalidated += OnEditorLayoutInvalidated;
            _toolbarEventsHooked = true;

            Debug.Log("[KSPCopilot.Core] Inicializado v" + ModVersion);
        }

        private void OnDestroy()
        {
            if (_toolbarEventsHooked)
            {
                GameEvents.onGUIApplicationLauncherReady.Remove(OnAppLauncherReady);
                GameEvents.onGUIApplicationLauncherDestroyed.Remove(OnAppLauncherDestroyed);
                GameEvents.onGameSceneLoadRequested.Remove(OnSceneChange);
                GameEvents.onLevelWasLoaded.Remove(HandleLevelWasLoaded);
                GameEvents.onHideUI.Remove(OnHideUI);
                GameEvents.onShowUI.Remove(OnShowUI);
                CopilotEditorContext.EditorLayoutInvalidated -= OnEditorLayoutInvalidated;
            }

            IsHubVisible = false;
            CopilotEditorContext.IsEditorPanelOpen = false;
            RemoveToolbarButton();
            if (_editorWindow != null) _editorWindow.Cleanup();
            if (_flightHubWindow != null) _flightHubWindow.Cleanup();
        }

        private void Update()
        {
            if (HighLogic.LoadedSceneIsEditor)
            {
                PartHighlightService.UpdateEditorHover();
            }
        }

        private void OnGUI()
        {
            if (HighLogic.LoadedSceneIsEditor)
            {
                if (_editorWindow != null) _editorWindow.Draw();
            }
            else if (HighLogic.LoadedSceneIsFlight)
            {
                if (_flightHubWindow != null) _flightHubWindow.Draw();
            }
        }

        private void OnEditorLayoutInvalidated()
        {
            if (_editorWindow != null)
            {
                _editorWindow.NotifyContentChanged();
            }
        }

        private void OnSceneChange(GameScenes scene)
        {
            CopilotWindowBase.IsSceneTransitioning = true;
            IsHubVisible = false;
            CopilotEditorContext.IsEditorPanelOpen = false;

            if (_editorWindow != null)
            {
                _editorWindow.IsVisible = false;
                _editorWindow.Cleanup();
            }

            if (_flightHubWindow != null)
            {
                _flightHubWindow.IsVisible = false;
                _flightHubWindow.Cleanup();
            }

            NotifyEditorTabsClosed();

            if (_toolbarButton != null)
            {
                _toolbarButton.SetFalse(false);
            }
        }

        private void HandleLevelWasLoaded(GameScenes scene)
        {
            CopilotWindowBase.IsSceneTransitioning = (scene == GameScenes.LOADING || scene == GameScenes.LOADINGBUFFER);
            CopilotWindowBase.IsHudHidden = false;
            if (HighLogic.LoadedSceneIsEditor)
            {
                CopilotEditorContext.EnsureBodyInitialized();
            }
        }

        private void OnHideUI()
        {
            CopilotWindowBase.IsHudHidden = true;
        }

        private void OnShowUI()
        {
            CopilotWindowBase.IsHudHidden = false;
        }

        private void OnAppLauncherReady()
        {
            if (_toolbarButton != null || ApplicationLauncher.Instance == null) return;

            const ApplicationLauncher.AppScenes scenes =
                ApplicationLauncher.AppScenes.VAB |
                ApplicationLauncher.AppScenes.SPH |
                ApplicationLauncher.AppScenes.FLIGHT;

            _toolbarButton = ApplicationLauncher.Instance.AddModApplication(
                OnToolbarToggleOn,
                OnToolbarToggleOff,
                null,
                null,
                null,
                null,
                scenes,
                CopilotTheme.GetToolbarIcon());
        }

        private void OnAppLauncherDestroyed()
        {
            RemoveToolbarButton();
        }

        private void RemoveToolbarButton()
        {
            if (_toolbarButton != null && ApplicationLauncher.Instance != null)
            {
                ApplicationLauncher.Instance.RemoveModApplication(_toolbarButton);
                _toolbarButton = null;
            }
        }

        private void OnToolbarToggleOn()
        {
            IsHubVisible = true;
            if (HighLogic.LoadedSceneIsEditor)
            {
                CopilotEditorContext.EnsureBodyInitialized();
                CopilotEditorContext.IsEditorPanelOpen = true;
                if (_editorWindow != null)
                {
                    _editorWindow.IsVisible = true;
                    _editorWindow.IsMinimized = false;
                    _editorWindow.NotifyContentChanged();
                }
            }
            else if (HighLogic.LoadedSceneIsFlight)
            {
                if (_flightHubWindow != null)
                {
                    _flightHubWindow.IsVisible = true;
                    _flightHubWindow.IsMinimized = false;
                }
            }
        }

        private void OnToolbarToggleOff()
        {
            IsHubVisible = false;
            CopilotEditorContext.IsEditorPanelOpen = false;

            if (_editorWindow != null)
            {
                _editorWindow.IsVisible = false;
                _editorWindow.Cleanup();
            }

            if (_flightHubWindow != null)
            {
                _flightHubWindow.IsVisible = false;
                _flightHubWindow.Cleanup();
            }

            if (HighLogic.LoadedSceneIsEditor)
            {
                NotifyEditorTabsClosed();
            }
        }

        private void CloseFromWindowButton()
        {
            OnToolbarToggleOff();
            if (_toolbarButton != null)
            {
                _toolbarButton.SetFalse(false);
            }
        }

        private static void NotifyEditorTabsClosed()
        {
            IReadOnlyList<ICopilotModule> modules = CopilotRegistry.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                IEditorTabModule tab = modules[i] as IEditorTabModule;
                if (tab != null) tab.OnEditorWindowClosed();
            }
        }

        /// <summary>
        /// Janela unica arrastavel do Editor (VAB/SPH) com seletor de corpo celeste compartilhado e abas dos modulos.
        /// </summary>
        private sealed class CopilotUnifiedEditorWindow : CopilotWindowBase
        {
            private const string PrefActiveTab = "editor_active_tab";
            private static readonly string[] QuickBodyNames = { "Kerbin", "Mun", "Minmus", "Duna", "Eve" };
            private static readonly GUILayoutOption[] OptW28 = { GUILayout.Width(28f) };

            private readonly Action _onClose;
            private readonly List<IEditorTabModule> _sortedTabs = new List<IEditorTabModule>(8);

            private string _activeTabId;
            private string _cachedBodyName = string.Empty;
            private string _cachedBodyInfo = "Kerbin (1.00g)";
            private int _lastTabCount = -1;

            public CopilotUnifiedEditorWindow(Action onClose)
                : base("copilot_editor_unified", "KSP Copilot  v" + ModVersion, 320f, 80f, 356f, 120f)
            {
                _onClose = onClose;
                _activeTabId = CopilotSettings.Instance.GetString(PrefActiveTab, "vab_traffic_light");
            }

            public void NotifyContentChanged()
            {
                InvalidateLayout();
            }

            protected override void OnCloseRequested()
            {
                if (_onClose != null) _onClose();
                else base.OnCloseRequested();
            }

            protected override void DrawContents()
            {
                CollectSortedTabs();

                DrawSharedBodyBar();
                DrawTabBar();

                IEditorTabModule active = ResolveActiveTab();
                if (active != null)
                {
                    CopilotEditorContext.ActiveTabId = active.Id;
                    active.DrawTabContents();
                }
                else
                {
                    GUILayout.Label("Nenhum modulo de Editor carregado.", CopilotTheme.MutedLabelStyle);
                }

                if (_sortedTabs.Count != _lastTabCount)
                {
                    _lastTabCount = _sortedTabs.Count;
                    InvalidateLayout();
                }
            }

            private void DrawSharedBodyBar()
            {
                CelestialBody body = CopilotEditorContext.SelectedBody;
                string activeBodyName = body != null ? body.bodyName : "Kerbin";
                if (!string.Equals(activeBodyName, _cachedBodyName, StringComparison.Ordinal))
                {
                    _cachedBodyName = activeBodyName;
                    _cachedBodyInfo = body != null
                        ? string.Format("{0}  ({1:F2}g)", body.bodyName, body.GeeASL)
                        : activeBodyName;
                }

                GUILayout.BeginVertical(CopilotTheme.CardStyle);
                GUILayout.BeginHorizontal();
                for (int i = 0; i < QuickBodyNames.Length; i++)
                {
                    string bName = QuickBodyNames[i];
                    bool selected = string.Equals(activeBodyName, bName, StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Button(bName, selected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                    {
                        CopilotEditorContext.SelectBodyByName(bName, save: true);
                    }
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("<", CopilotTheme.ButtonStyle, OptW28))
                {
                    CopilotEditorContext.CycleBody(-1);
                }
                GUILayout.Label(_cachedBodyInfo, CopilotTheme.LabelStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(">", CopilotTheme.ButtonStyle, OptW28))
                {
                    CopilotEditorContext.CycleBody(1);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            private void DrawTabBar()
            {
                if (_sortedTabs.Count == 0) return;

                IEditorTabModule current = ResolveActiveTab();
                GUILayout.BeginHorizontal();
                for (int i = 0; i < _sortedTabs.Count; i++)
                {
                    IEditorTabModule tab = _sortedTabs[i];
                    bool isSelected = current != null && string.Equals(tab.Id, current.Id, StringComparison.Ordinal);
                    if (GUILayout.Button(tab.TabLabel, isSelected ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle))
                    {
                        if (!isSelected)
                        {
                            _activeTabId = tab.Id;
                            CopilotEditorContext.ActiveTabId = _activeTabId;
                            CopilotSettings.Instance.SetString(PrefActiveTab, _activeTabId, saveImmediately: true);
                            tab.OnTabActivated();
                            InvalidateLayout();
                        }
                    }
                }
                GUILayout.EndHorizontal();
            }

            private void CollectSortedTabs()
            {
                _sortedTabs.Clear();
                IReadOnlyList<ICopilotModule> modules = CopilotRegistry.Modules;
                for (int i = 0; i < modules.Count; i++)
                {
                    IEditorTabModule tab = modules[i] as IEditorTabModule;
                    if (tab != null && (tab.SupportedScenes & CopilotScene.Editor) != 0)
                    {
                        _sortedTabs.Add(tab);
                    }
                }

                // Ordenacao simples insertion-sort zero-GC por TabOrder
                for (int i = 1; i < _sortedTabs.Count; i++)
                {
                    IEditorTabModule key = _sortedTabs[i];
                    int j = i - 1;
                    while (j >= 0 && _sortedTabs[j].TabOrder > key.TabOrder)
                    {
                        _sortedTabs[j + 1] = _sortedTabs[j];
                        j--;
                    }
                    _sortedTabs[j + 1] = key;
                }
            }

            private IEditorTabModule ResolveActiveTab()
            {
                if (_sortedTabs.Count == 0) return null;
                for (int i = 0; i < _sortedTabs.Count; i++)
                {
                    if (string.Equals(_sortedTabs[i].Id, _activeTabId, StringComparison.Ordinal))
                    {
                        return _sortedTabs[i];
                    }
                }
                _activeTabId = _sortedTabs[0].Id;
                return _sortedTabs[0];
            }
        }

        /// <summary>
        /// Hub arrastavel de Voo (com minimizar e fechar) para ligar/desligar modulos de voo (AeroXRay, LaunchAssist).
        /// </summary>
        private sealed class CopilotFlightHubWindow : CopilotWindowBase
        {
            private int _lastShownCount = -1;
            private readonly Action _onClose;
            private static readonly GUILayoutOption[] OptBtn48x28 = { GUILayout.Width(48f), GUILayout.Height(28f) };

            public CopilotFlightHubWindow(Action onClose)
                : base("copilot_flight_hub", "KSP Copilot  v" + ModVersion, 1080f, 48f, 270f, 90f)
            {
                _onClose = onClose;
            }

            protected override void OnCloseRequested()
            {
                if (_onClose != null) _onClose();
                else base.OnCloseRequested();
            }

            protected override void DrawContents()
            {
                IReadOnlyList<ICopilotModule> modules = CopilotRegistry.Modules;
                int shown = 0;

                for (int i = 0; i < modules.Count; i++)
                {
                    ICopilotModule mod = modules[i];
                    if ((mod.SupportedScenes & CopilotScene.Flight) == 0) continue;

                    shown++;
                    GUILayout.BeginHorizontal(CopilotTheme.CardStyle);
                    GUILayout.BeginVertical();
                    GUILayout.Label(mod.DisplayName, CopilotTheme.LabelStyle);
                    if (!string.IsNullOrEmpty(mod.StatusBadge))
                    {
                        GUILayout.Label(mod.StatusBadge, CopilotTheme.MutedLabelStyle);
                    }
                    GUILayout.EndVertical();

                    GUIStyle btnStyle = mod.IsVisible ? CopilotTheme.SelectedButtonStyle : CopilotTheme.ButtonStyle;
                    if (GUILayout.Button(mod.IsVisible ? "ON" : "OFF", btnStyle, OptBtn48x28))
                    {
                        mod.IsVisible = !mod.IsVisible;
                    }
                    GUILayout.EndHorizontal();
                }

                if (shown == 0)
                {
                    GUILayout.Label("Nenhum modulo ativo para voo.", CopilotTheme.MutedLabelStyle);
                }

                if (shown != _lastShownCount)
                {
                    _lastShownCount = shown;
                    InvalidateLayout();
                }
            }
        }
    }
}
