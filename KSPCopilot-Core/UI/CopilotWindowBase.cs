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
        private float _lastKnownHeight;
        private Vector2 _lastSavedPos;

        protected Rect WindowRect;

        public bool IsVisible { get; set; }
        public string Title { get; protected set; }
        protected virtual bool UseAnchoredPosition { get { return false; } }

        public static bool IsSceneTransitioning { get; set; }
        public static bool IsHudHidden { get; set; }

        protected CopilotWindowBase(string settingsKey, string title, float defaultX, float defaultY, float width, float height)
        {
            _settingsKey = settingsKey;
            _inputLockId = "KSPCopilot_Lock_" + settingsKey;
            _windowId = ComputeStableWindowId("KSPCopilot_" + settingsKey);
            Title = title;
            _lastKnownHeight = height > 40f ? height : 100f;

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

            // Reseta altura apenas na passagem de Layout e fora de arraste para evitar colapsar a janela ao mover
            if (evt.type == EventType.Layout && !_isDragging)
            {
                WindowRect.height = 0f;
            }

            WindowRect = GUILayout.Window(
                _windowId,
                WindowRect,
                DrawInternal,
                Title,
                CopilotTheme.WindowStyle,
                GUILayout.Width(WindowRect.width));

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
            DrawContents();
            if (!UseAnchoredPosition)
            {
                GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
            }
        }

        protected abstract void DrawContents();

        private void ClampToScreen()
        {
            float maxX = Mathf.Max(0f, Screen.width - WindowRect.width);
            float maxY = Mathf.Max(0f, Screen.height - 40f);
            WindowRect.x = Mathf.Clamp(WindowRect.x, 0f, maxX);
            WindowRect.y = Mathf.Clamp(WindowRect.y, 0f, maxY);
        }

        private void UpdateInputLock()
        {
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            bool hovered = WindowRect.Contains(guiMouse);

            if (hovered && !_hasLock)
            {
                ControlTypes lockMask = HighLogic.LoadedSceneIsEditor
                    ? ControlTypes.EDITOR_LOCK
                    : (ControlTypes.CAMERACONTROLS | ControlTypes.UI);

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

