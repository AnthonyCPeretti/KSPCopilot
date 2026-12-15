using System.Collections.Generic;
using KSP.UI.Screens;
using KSPCopilot.Core.Modules;
using KSPCopilot.Core.UI;
using UnityEngine;

namespace KSPCopilot.Core
{
    /// <summary>
    /// Gerencia o botao unificado "Copilot" na ApplicationLauncher e o mini-hub dos modulos instalados.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public sealed class CopilotCoreBootstrap : MonoBehaviour
    {
        public const string ModVersion = "0.2.0";

        public static bool IsHubVisible { get; private set; }

        private ApplicationLauncherButton _toolbarButton;
        private CopilotHubWindow _hubWindow;
        private bool _toolbarEventsHooked;

        private void Awake()
        {
            DontDestroyOnLoad(this);
            _hubWindow = new CopilotHubWindow();

            GameEvents.onGUIApplicationLauncherReady.Add(OnAppLauncherReady);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(OnAppLauncherDestroyed);
            GameEvents.onGameSceneLoadRequested.Add(OnSceneChange);
            GameEvents.onLevelWasLoaded.Add(HandleLevelWasLoaded);
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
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
            }

            IsHubVisible = false;
            RemoveToolbarButton();
            if (_hubWindow != null) _hubWindow.Cleanup();
        }

        private void OnGUI()
        {
            if (!HighLogic.LoadedSceneIsEditor && !HighLogic.LoadedSceneIsFlight)
            {
                return;
            }

            if (_hubWindow != null)
            {
                _hubWindow.Draw();
            }
        }

        private void OnSceneChange(GameScenes scene)
        {
            CopilotWindowBase.IsSceneTransitioning = true;
            IsHubVisible = false;

            if (_hubWindow != null)
            {
                _hubWindow.IsVisible = false;
                _hubWindow.Cleanup();
            }

            if (_toolbarButton != null)
            {
                _toolbarButton.SetFalse(false);
            }
        }

        private void HandleLevelWasLoaded(GameScenes scene)
        {
            CopilotWindowBase.IsSceneTransitioning = (scene == GameScenes.LOADING || scene == GameScenes.LOADINGBUFFER);
            CopilotWindowBase.IsHudHidden = false;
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
            if (_hubWindow != null) _hubWindow.IsVisible = true;
        }

        private void OnToolbarToggleOff()
        {
            IsHubVisible = false;
            if (_hubWindow != null)
            {
                _hubWindow.IsVisible = false;
                _hubWindow.Cleanup();
            }
        }

        private sealed class CopilotHubWindow : CopilotWindowBase
        {
            private int _lastShownCount = -1;
            private static readonly GUILayoutOption[] OptBtn48x28 = { GUILayout.Width(48f), GUILayout.Height(28f) };

            public CopilotHubWindow()
                : base("copilot_hub", "KSP Copilot  v" + ModVersion, 260f, 80f, 270f, 90f)
            {
            }

            protected override bool UseAnchoredPosition => true;

            protected override Vector2 GetAnchoredPosition(float width, float height)
            {
                if (HighLogic.LoadedSceneIsEditor)
                    return new Vector2(Screen.width - width - 12f, Screen.height - height - 48f);
                else
                    return new Vector2(Screen.width - width - 48f, 44f);
            }

            protected override void DrawContents()
            {
                CopilotScene activeScene = HighLogic.LoadedSceneIsEditor
                    ? CopilotScene.Editor
                    : (HighLogic.LoadedSceneIsFlight ? CopilotScene.Flight : CopilotScene.None);

                IReadOnlyList<ICopilotModule> modules = CopilotRegistry.Modules;
                int shown = 0;

                for (int i = 0; i < modules.Count; i++)
                {
                    ICopilotModule mod = modules[i];
                    if ((mod.SupportedScenes & activeScene) == 0) continue;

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
                    GUILayout.Label("Nenhum modulo ativo para esta cena.", CopilotTheme.MutedLabelStyle);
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
