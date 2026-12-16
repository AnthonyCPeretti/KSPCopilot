using KSPCopilot.Core.Settings;
using UnityEngine;

namespace KSPCopilot.Core.UI
{
    /// <summary>
    /// Base para janelas flutuantes IMGUI com clamping, persistencia em PluginData e protecao nativa contra click-through.
    /// </summary>
    public abstract class CopilotWindowBase
    {
        private readonly string _settingsKey;
        private readonly string _inputLockId;
        private readonly int _windowId;
        private bool _hasLock;
        private bool _isDragging;
        private bool _isVisible;
        private bool _isMinimized;
        private bool _layoutDirty = true;
        private float _lastKnownHeight;
        private Vector2 _lastSavedPos;

        protected Rect WindowRect;

        public bool IsVisible
        {
            get { return _isVisible; }
            set
            {
                if (_isVisible != value)
                {
                    _isVisible = value;
                    if (value) _layoutDirty = true;
                }
            }
        }

        public bool IsMinimized
        {
            get { return _isMinimized; }
            set
            {
                if (_isMinimized != value)
                {
                    _isMinimized = value;
                    _layoutDirty = true;
                }
            }
        }

        public string Title { get; protected set; }
        protected virtual bool UseAnchoredPosition { get { return false; } }
        protected virtual bool ShowMinimizeButton { get { return true; } }
        protected virtual bool ShowCloseButton { get { return true; } }

        protected virtual void OnCloseRequested()
        {
            IsVisible = false;
            Cleanup();
        }

        protected void InvalidateLayout()
        {
            _layoutDirty = true;
        }

        public static bool IsSceneTransitioning { get; set; }
        public static bool IsHudHidden { get; set; }

        private readonly GUILayoutOption[] _windowWidthOpt;
        private readonly GUILayoutOption[] _minimizedWidthOpt;

        protected CopilotWindowBase(string settingsKey, string title, float defaultX, float defaultY, float width, float height)
        {
            _settingsKey = settingsKey;
            _inputLockId = "KSPCopilot_Lock_" + settingsKey;
            _windowId = ComputeStableWindowId("KSPCopilot_" + settingsKey);
            Title = title;
            _lastKnownHeight = height > 40f ? height : 100f;
            _windowWidthOpt = new[] { GUILayout.Width(width) };
            _minimizedWidthOpt = new[] { GUILayout.Width(width), GUILayout.Height(26f) };

            Vector2 pos = CopilotSettings.Instance.GetWindowPosition(settingsKey, new Vector2(defaultX, defaultY));
            WindowRect = new Rect(pos.x, pos.y, width, height);
            _lastSavedPos = pos;
        }

        protected virtual Vector2 GetAnchoredPosition(float width, float height)
        {
            return new Vector2(WindowRect.x, WindowRect.y);
        }

        public void Draw()
        {
            if (!IsVisible ||
                IsSceneTransitioning ||
                IsHudHidden ||
                HighLogic.LoadedScene == GameScenes.LOADING ||
                HighLogic.LoadedScene == GameScenes.LOADINGBUFFER)
            {
                _isDragging = false;
                ReleaseInputLock();
                return;
            }

            CopilotTheme.EnsureInitialized();

            Event evt = Event.current;
            if (!UseAnchoredPosition)
            {
                if (evt.type == EventType.MouseDown && WindowRect.Contains(evt.mousePosition))
                {
                    _isDragging = true;
                }
                else if (evt.type == EventType.MouseUp)
                {
                    _isDragging = false;
                }
            }

            if (UseAnchoredPosition)
            {
                Vector2 anchor = GetAnchoredPosition(WindowRect.width, _lastKnownHeight);
                WindowRect.x = anchor.x;
                WindowRect.y = anchor.y;
            }

            // Recalcula altura apenas quando o conteudo muda (evita relayout IMGUI em todos os frames)
            if (evt.type == EventType.Layout && !_isDragging && _layoutDirty)
            {
                WindowRect.height = _isMinimized ? 26f : 0f;
                _layoutDirty = false;
            }

            WindowRect = GUILayout.Window(
                _windowId,
                WindowRect,
                DrawInternal,
                Title,
                CopilotTheme.WindowStyle,
                _isMinimized ? _minimizedWidthOpt : _windowWidthOpt);

            if (WindowRect.height > 20f)
            {
                _lastKnownHeight = WindowRect.height;
            }

            if (UseAnchoredPosition)
            {
                Vector2 anchor = GetAnchoredPosition(WindowRect.width, _lastKnownHeight);
                WindowRect.x = anchor.x;
                WindowRect.y = anchor.y;
            }

            ClampToScreen();
            UpdateInputLock();

            // Consome eventos de mouse/scroll sobre a janela para nao vazar ao Editor/Gizmo atras
            if ((evt.type == EventType.MouseDown || evt.type == EventType.ScrollWheel) && GetLockRect().Contains(evt.mousePosition))
            {
                evt.Use();
            }

            // Persiste a posicao somente para janelas arrastaveis quando solta o mouse apos arrastar
            if (!UseAnchoredPosition &&
                evt.type == EventType.MouseUp &&
                (Mathf.Abs(WindowRect.x - _lastSavedPos.x) > 1f || Mathf.Abs(WindowRect.y - _lastSavedPos.y) > 1f))
            {
                _lastSavedPos = new Vector2(WindowRect.x, WindowRect.y);
                CopilotSettings.Instance.SetWindowPosition(_settingsKey, _lastSavedPos, saveImmediately: true);
            }
        }

        public void Cleanup()
        {
            ReleaseInputLock();
        }

        private void DrawInternal(int id)
        {
            float rightX = WindowRect.width - 4f;
            if (ShowCloseButton)
            {
                rightX -= 20f;
                if (GUI.Button(new Rect(rightX, 3f, 20f, 18f), "×", CopilotTheme.ButtonStyle))
                {
                    OnCloseRequested();
                    return;
                }
                rightX -= 3f;
            }

            if (ShowMinimizeButton)
            {
                rightX -= 20f;
                if (GUI.Button(new Rect(rightX, 3f, 20f, 18f), _isMinimized ? "+" : "–", CopilotTheme.ButtonStyle))
                {
                    IsMinimized = !IsMinimized;
                }
                rightX -= 4f;
            }

            if (!_isMinimized)
            {
                DrawContents();
            }

            if (!UseAnchoredPosition)
            {
                float dragW = rightX > 40f ? rightX : WindowRect.width;
                GUI.DragWindow(new Rect(0f, 0f, dragW, 24f));
            }
        }

        protected abstract void DrawContents();

        private void ClampToScreen()
        {
            float effectiveHeight = _isMinimized ? 26f : Mathf.Max(WindowRect.height, _lastKnownHeight);
            float maxX = Mathf.Max(0f, Screen.width - WindowRect.width);
            float maxY = Mathf.Max(0f, Screen.height - effectiveHeight);
            WindowRect.x = Mathf.Clamp(WindowRect.x, 0f, maxX);
            WindowRect.y = Mathf.Clamp(WindowRect.y, 0f, maxY);
        }

        private Rect GetLockRect()
        {
            float effectiveHeight = _isMinimized ? 26f : Mathf.Max(WindowRect.height, _lastKnownHeight);
            return new Rect(WindowRect.x - 4f, WindowRect.y - 4f, WindowRect.width + 8f, effectiveHeight + 8f);
        }

        private void UpdateInputLock()
        {
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool hovered = GetLockRect().Contains(guiMouse);

            if (hovered && !_hasLock)
            {
                // ControlTypes.All bloqueia gizmos de rotacao/movimento, cliques em pecas e camera no Editor sem bloquear IMGUI
                ControlTypes lockMask = HighLogic.LoadedSceneIsEditor
                    ? ControlTypes.All
                    : (ControlTypes.CAMERACONTROLS | ControlTypes.UI | ControlTypes.GUI);

                InputLockManager.SetControlLock(lockMask, _inputLockId);
                _hasLock = true;
            }
            else if (!hovered && _hasLock)
            {
                ReleaseInputLock();
            }
        }

        private void ReleaseInputLock()
        {
            if (!_hasLock) return;
            InputLockManager.RemoveControlLock(_inputLockId);
            _hasLock = false;
        }

        private static int ComputeStableWindowId(string key)
        {
            unchecked
            {
                int hash = 23;
                for (int i = 0; i < key.Length; i++)
                {
                    hash = (hash * 31) + key[i];
                }
                return 0x4B530000 | (hash & 0xFFFF);
            }
        }
    }
}

