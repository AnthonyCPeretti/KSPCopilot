using System.Collections.Generic;
using UnityEngine;

namespace KSPCopilot.Core.Visuals
{
    public sealed class PartHighlightService
    {
        // Pre-allocated list to track highlighted parts (capacity 8)
        private static readonly List<Part> _highlightedParts = new List<Part>(8);
        private static Part _lastHoveredPart;

        // Static readonly colors for ranking
        public static readonly Color Rank1Red = new Color(0.95f, 0.22f, 0.20f, 1f);
        public static readonly Color Rank2Orange = new Color(0.98f, 0.56f, 0.16f, 1f);
        public static readonly Color Rank3Yellow = new Color(0.96f, 0.84f, 0.22f, 1f);
        public static readonly Color HoverCyan = new Color(0.15f, 0.96f, 1.0f, 1f);

        /// <summary>
        /// Clears all highlights from tracked parts and clears the tracking list.
        /// </summary>
        public static void ClearAll()
        {
            for (int i = 0; i < _highlightedParts.Count; i++)
            {
                Part part = _highlightedParts[i];
                if (part != null)
                {
                    part.SetHighlightDefault();
                }
            }
            _highlightedParts.Clear();
            _lastHoveredPart = null;
        }

        /// <summary>
        /// No Editor, alterna a cor da peca destacada sob o cursor para ciano brilhante
        /// para o jogador saber visualmente quando o mouse esta sobre ela.
        /// </summary>
        public static void UpdateEditorHover()
        {
            if (_highlightedParts.Count == 0)
            {
                _lastHoveredPart = null;
                return;
            }

            Part hovered = Mouse.HoveredPart;
            if (hovered == _lastHoveredPart)
            {
                return;
            }

            if (_lastHoveredPart != null)
            {
                int prevIdx = _highlightedParts.IndexOf(_lastHoveredPart);
                if (prevIdx >= 0)
                {
                    _lastHoveredPart.SetHighlightColor(GetRankColor(prevIdx));
                    _lastHoveredPart.SetHighlight(true, false);
                }
            }

            _lastHoveredPart = null;
            if (hovered != null)
            {
                int nextIdx = _highlightedParts.IndexOf(hovered);
                if (nextIdx >= 0)
                {
                    hovered.SetHighlightColor(HoverCyan);
                    hovered.SetHighlight(true, false);
                    _lastHoveredPart = hovered;
                }
            }
        }

        private static Color GetRankColor(int rankIndex)
        {
            switch (rankIndex)
            {
                case 0: return Rank1Red;
                case 1: return Rank2Orange;
                case 2: return Rank3Yellow;
                default: return Rank1Red;
            }
        }

        /// <summary>
        /// Highlights up to 3 ranked parts with distinct colors.
        /// </summary>
        /// <param name="rankedParts">List of parts ranked by priority (index 0 = highest rank)</param>
        public static void HighlightRankedParts(IList<Part> rankedParts)
        {
            int targetCount = rankedParts != null ? Mathf.Min(3, rankedParts.Count) : 0;

            // Evita limpar e reaplicar materiais/shaders de highlight quando o Top 3 nao mudou
            if (targetCount == _highlightedParts.Count)
            {
                bool same = true;
                for (int i = 0; i < targetCount; i++)
                {
                    if (_highlightedParts[i] != rankedParts[i])
                    {
                        same = false;
                        break;
                    }
                }
                if (same)
                    return;
            }

            ClearAll();

            if (targetCount == 0)
                return;

            for (int i = 0; i < targetCount; i++)
            {
                Part part = rankedParts[i];
                if (part == null)
                    continue;

                part.SetHighlightType(Part.HighlightType.AlwaysOn);
                part.SetHighlightColor(GetRankColor(i));
                part.SetHighlight(true, false);

                _highlightedParts.Add(part);
            }

            if (HighLogic.LoadedSceneIsEditor)
            {
                UpdateEditorHover();
            }
        }
    }
}