using UnityEngine;

namespace KSPCopilot.Core.UI
{
    /// <summary>
    /// Estilos IMGUI dedicados e cacheados (zero alocacao por frame em OnGUI).
    /// Visual escuro compacto que coexiste bem com Stock UI e ZTheme.
    /// </summary>
    public static class CopilotTheme
    {
        private static bool _initialized;

        private static Texture2D _windowBgTex;
        private static Texture2D _cardBgTex;
        private static Texture2D _buttonBgTex;
        private static Texture2D _buttonHoverTex;
        private static Texture2D _buttonActiveTex;
        private static Texture2D _accentButtonTex;
        private static Texture2D _accentButtonHoverTex;
        private static Texture2D _greenBadgeTex;
        private static Texture2D _yellowBadgeTex;
        private static Texture2D _redBadgeTex;
        private static Texture2D _grayBadgeTex;
        private static Texture2D _toolbarIconTex;

        public static GUIStyle WindowStyle { get; private set; }
        public static GUIStyle CardStyle { get; private set; }
        public static GUIStyle SectionHeaderStyle { get; private set; }
        public static GUIStyle LabelStyle { get; private set; }
        public static GUIStyle MutedLabelStyle { get; private set; }
        public static GUIStyle ValueLabelStyle { get; private set; }
        public static GUIStyle BigMetricStyle { get; private set; }
        public static GUIStyle ButtonStyle { get; private set; }
        public static GUIStyle SelectedButtonStyle { get; private set; }
        public static GUIStyle AccentButtonStyle { get; private set; }
        public static GUIStyle BadgeGreenStyle { get; private set; }
        public static GUIStyle BadgeYellowStyle { get; private set; }
        public static GUIStyle BadgeRedStyle { get; private set; }
        public static GUIStyle BadgeGrayStyle { get; private set; }
        public static GUIStyle WarningBannerStyle { get; private set; }
        public static GUIStyle DangerBannerStyle { get; private set; }

        public static readonly Color GreenColor = new Color(0.24f, 0.86f, 0.49f, 1f);
        public static readonly Color YellowColor = new Color(0.96f, 0.78f, 0.22f, 1f);
        public static readonly Color RedColor = new Color(0.95f, 0.34f, 0.31f, 1f);
        public static readonly Color MutedColor = new Color(0.68f, 0.73f, 0.80f, 1f);
        public static readonly Color CyanAccent = new Color(0.26f, 0.76f, 0.94f, 1f);

        public static void EnsureInitialized()
        {
            if (_initialized && _windowBgTex != null) return;

            _windowBgTex = MakeSolidTex(new Color(0.09f, 0.11f, 0.14f, 0.94f));
            _cardBgTex = MakeSolidTex(new Color(0.13f, 0.16f, 0.20f, 0.95f));
            _buttonBgTex = MakeSolidTex(new Color(0.19f, 0.23f, 0.29f, 0.96f));
            _buttonHoverTex = MakeSolidTex(new Color(0.25f, 0.31f, 0.39f, 0.98f));
            _buttonActiveTex = MakeSolidTex(new Color(0.18f, 0.45f, 0.62f, 0.98f));
            _accentButtonTex = MakeSolidTex(new Color(0.14f, 0.52f, 0.36f, 0.98f));
            _accentButtonHoverTex = MakeSolidTex(new Color(0.18f, 0.64f, 0.44f, 1.0f));
            _greenBadgeTex = MakeSolidTex(new Color(0.12f, 0.46f, 0.26f, 0.95f));
            _yellowBadgeTex = MakeSolidTex(new Color(0.54f, 0.41f, 0.08f, 0.95f));
            _redBadgeTex = MakeSolidTex(new Color(0.56f, 0.15f, 0.15f, 0.95f));
            _grayBadgeTex = MakeSolidTex(new Color(0.25f, 0.28f, 0.33f, 0.95f));

            WindowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(10, 10, 24, 10)
            };
            WindowStyle.normal.background = _windowBgTex;
            WindowStyle.onNormal.background = _windowBgTex;
            WindowStyle.normal.textColor = new Color(0.92f, 0.95f, 0.98f, 1f);
            WindowStyle.onNormal.textColor = WindowStyle.normal.textColor;

            CardStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(0, 0, 4, 4)
            };
            CardStyle.normal.background = _cardBgTex;

            SectionHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                margin = new RectOffset(0, 0, 4, 2)
            };
            SectionHeaderStyle.normal.textColor = CyanAccent;

            LabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                wordWrap = true
            };
            LabelStyle.normal.textColor = new Color(0.91f, 0.93f, 0.96f, 1f);

            MutedLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                wordWrap = true
            };
            MutedLabelStyle.normal.textColor = MutedColor;

            ValueLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            ValueLabelStyle.normal.textColor = Color.white;

            BigMetricStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            BigMetricStyle.normal.textColor = Color.white;

            ButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(6, 6, 4, 4),
                margin = new RectOffset(2, 2, 2, 2)
            };
            ButtonStyle.normal.background = _buttonBgTex;
            ButtonStyle.hover.background = _buttonHoverTex;
            ButtonStyle.active.background = _buttonActiveTex;
            ButtonStyle.normal.textColor = new Color(0.90f, 0.93f, 0.97f, 1f);
            ButtonStyle.hover.textColor = Color.white;
            ButtonStyle.active.textColor = Color.white;

            SelectedButtonStyle = new GUIStyle(ButtonStyle);
            SelectedButtonStyle.normal.background = _buttonActiveTex;
            SelectedButtonStyle.hover.background = _buttonActiveTex;
            SelectedButtonStyle.normal.textColor = Color.white;

            AccentButtonStyle = new GUIStyle(ButtonStyle)
            {
                fontSize = 12,
                padding = new RectOffset(8, 8, 6, 6)
            };
            AccentButtonStyle.normal.background = _accentButtonTex;
            AccentButtonStyle.hover.background = _accentButtonHoverTex;
            AccentButtonStyle.active.background = _accentButtonHoverTex;
            AccentButtonStyle.normal.textColor = Color.white;

            BadgeGreenStyle = MakeBadgeStyle(_greenBadgeTex, Color.white);
            BadgeYellowStyle = MakeBadgeStyle(_yellowBadgeTex, new Color(1f, 0.96f, 0.80f, 1f));
            BadgeRedStyle = MakeBadgeStyle(_redBadgeTex, Color.white);
            BadgeGrayStyle = MakeBadgeStyle(_grayBadgeTex, new Color(0.85f, 0.88f, 0.92f, 1f));

            WarningBannerStyle = new GUIStyle(CardStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            WarningBannerStyle.normal.background = _yellowBadgeTex;
            WarningBannerStyle.normal.textColor = new Color(1f, 0.96f, 0.82f, 1f);

            DangerBannerStyle = new GUIStyle(CardStyle)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                wordWrap = true
            };
            DangerBannerStyle.normal.background = _redBadgeTex;
            DangerBannerStyle.normal.textColor = Color.white;

            _initialized = true;
        }

        /// <summary>
        /// Gera um icone 38x38 procedural (semaforo de engenharia estilizado) caso nao exista PNG em Icons/.
        /// </summary>
        public static Texture2D GetToolbarIcon()
        {
            if (_toolbarIconTex != null) return _toolbarIconTex;

            Texture2D fromDb = GameDatabase.Instance != null
                ? GameDatabase.Instance.GetTexture("KSPCopilot/000_Core/Icons/copilot_toolbar", false)
                : null;
            if (fromDb != null)
            {
                _toolbarIconTex = fromDb;
                return _toolbarIconTex;
            }

            const int size = 38;
            var tex = new Texture2D(size, size, TextureFormat.ARGB32, false);
            var bg = new Color(0.11f, 0.14f, 0.19f, 0.95f);
            var border = new Color(0.28f, 0.78f, 0.95f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x <= 1 || y <= 1 || x >= size - 2 || y >= size - 2;
                    Color c = isBorder ? border : bg;

                    // Tres luzes do semaforo centralizadas verticalmente
                    if (IsInsideCircle(x, y, 19, 28, 4.2f)) c = RedColor;
                    else if (IsInsideCircle(x, y, 19, 19, 4.2f)) c = YellowColor;
                    else if (IsInsideCircle(x, y, 19, 10, 4.2f)) c = GreenColor;

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            _toolbarIconTex = tex;
            return _toolbarIconTex;
        }

        private static bool IsInsideCircle(int x, int y, float cx, float cy, float r)
        {
            float dx = x - cx;
            float dy = y - cy;
            return (dx * dx + dy * dy) <= (r * r);
        }

        private static GUIStyle MakeBadgeStyle(Texture2D bg, Color textColor)
        {
            var style = new GUIStyle(GUI.skin.box)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(8, 8, 4, 4)
            };
            style.normal.background = bg;
            style.normal.textColor = textColor;
            return style;
        }

        private static Texture2D MakeSolidTex(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
}

