using System;
using System.Collections.Generic;

namespace KSPCopilot.Math.Aerodynamics
{
    /// <summary>
    /// Ranking Top-3 de arrasto sem alocacao de GC no loop quente, com suavizacao EMA
    /// e rastreamento de impulso cumulativo de arrasto (kN·s) por PartKey.
    /// </summary>
    public sealed class AeroDragRanker
    {
        private const double EmaAlpha = 0.25;
        private const int MaxTrackedParts = 256;

        private readonly TopDragEntry[] _topEntries = new TopDragEntry[3]
        {
            new TopDragEntry(0, string.Empty, 0, 0, 0),
            new TopDragEntry(0, string.Empty, 0, 0, 0),
            new TopDragEntry(0, string.Empty, 0, 0, 0)
        };

        private readonly int[] _trackedPartKeys = new int[MaxTrackedParts];
        private readonly Dictionary<int, int> _indexByPartKey = new Dictionary<int, int>(MaxTrackedParts);
        private readonly double[] _cumulativeImpulses = new double[MaxTrackedParts];
        private readonly double[] _emaDragValues = new double[MaxTrackedParts];
        private readonly bool[] _seenThisTick = new bool[MaxTrackedParts];
        private readonly string[] _partTitles = new string[MaxTrackedParts];
        private int _trackedCount;
        private int _topCount;

        public int TopCount { get { return _topCount; } }

        public void Reset()
        {
            _trackedCount = 0;
            _topCount = 0;
            _indexByPartKey.Clear();
            Array.Clear(_trackedPartKeys, 0, MaxTrackedParts);
            Array.Clear(_cumulativeImpulses, 0, MaxTrackedParts);
            Array.Clear(_emaDragValues, 0, MaxTrackedParts);
            Array.Clear(_seenThisTick, 0, MaxTrackedParts);
            Array.Clear(_partTitles, 0, MaxTrackedParts);

            for (int i = 0; i < 3; i++)
            {
                _topEntries[i].Set(0, string.Empty, 0, 0, 0);
            }
        }

        public void Update(IList<PartDragSample> samples, double totalDragKN, double dtSec)
        {
            if (double.IsNaN(dtSec) || double.IsInfinity(dtSec) || dtSec <= 0.0) return;

            for (int i = 0; i < _trackedCount; i++)
            {
                _seenThisTick[i] = false;
            }

            if (samples != null)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    PartDragSample sample = samples[i];
                    if (double.IsNaN(sample.DragKN) || double.IsInfinity(sample.DragKN) || sample.DragKN <= 0.0) continue;

                    int idx = FindOrAddPartKey(sample.PartKey, sample.PartTitle);
                    if (idx < 0) continue;

                    _seenThisTick[idx] = true;
                    _cumulativeImpulses[idx] += sample.DragKN * dtSec;
                    _emaDragValues[idx] = _emaDragValues[idx] <= 0.0
                        ? sample.DragKN
                        : (EmaAlpha * sample.DragKN) + ((1.0 - EmaAlpha) * _emaDragValues[idx]);
                }
            }

            // Decai pecas que nao apareceram neste tick (ex.: descartadas em estagio ou sem arrasto)
            if (double.IsNaN(totalDragKN) || double.IsInfinity(totalDragKN) || totalDragKN < 0.0)
            {
                totalDragKN = 0.0;
            }

            double sumEma = 0.0;
            int top1 = -1, top2 = -1, top3 = -1;
            double max1 = 0.0, max2 = 0.0, max3 = 0.0;

            for (int i = 0; i < _trackedCount; i++)
            {
                if (!_seenThisTick[i])
                {
                    _emaDragValues[i] *= (1.0 - EmaAlpha);
                    if (_emaDragValues[i] < 0.001) _emaDragValues[i] = 0.0;
                }

                double ema = _emaDragValues[i];
                if (ema <= 0.0) continue;

                sumEma += ema;

                if (ema > max1)
                {
                    max3 = max2; top3 = top2;
                    max2 = max1; top2 = top1;
                    max1 = ema; top1 = i;
                }
                else if (ema > max2)
                {
                    max3 = max2; top3 = top2;
                    max2 = ema; top2 = i;
                }
                else if (ema > max3)
                {
                    max3 = ema; top3 = i;
                }
            }

            double shareBase = totalDragKN > sumEma ? totalDragKN : sumEma;
            _topCount = 0;
            UpdateTopEntry(0, top1, max1, shareBase);
            UpdateTopEntry(1, top2, max2, shareBase);
            UpdateTopEntry(2, top3, max3, shareBase);
        }

        private void UpdateTopEntry(int rank, int trackedIdx, double emaDrag, double shareBase)
        {
            if (trackedIdx >= 0 && emaDrag > 0.0)
            {
                double share = shareBase > 0.0 ? (emaDrag / shareBase) * 100.0 : 0.0;
                if (share > 100.0) share = 100.0;
                _topEntries[rank].Set(
                    _trackedPartKeys[trackedIdx],
                    _partTitles[trackedIdx],
                    emaDrag,
                    share,
                    _cumulativeImpulses[trackedIdx]);
                _topCount++;
            }
            else
            {
                _topEntries[rank].Set(0, string.Empty, 0, 0, 0);
            }
        }

        public TopDragEntry GetTop(int rank)
        {
            if (rank < 0 || rank >= 3)
            {
                throw new ArgumentOutOfRangeException("rank", "Rank must be 0, 1, or 2.");
            }
            return _topEntries[rank];
        }

        public void GetWorstCumulativePart(out string title, out double impulseKNs)
        {
            title = string.Empty;
            impulseKNs = 0.0;

            int worstIdx = -1;
            double maxImpulse = 0.0;

            for (int i = 0; i < _trackedCount; i++)
            {
                double impulse = _cumulativeImpulses[i];
                if (impulse > maxImpulse)
                {
                    maxImpulse = impulse;
                    worstIdx = i;
                }
            }

            if (worstIdx >= 0)
            {
                impulseKNs = maxImpulse;
                title = _partTitles[worstIdx];
            }
        }

        private int FindOrAddPartKey(int partKey, string partTitle)
        {
            int existingIdx;
            if (_indexByPartKey.TryGetValue(partKey, out existingIdx))
            {
                return existingIdx;
            }

            if (_trackedCount < MaxTrackedParts)
            {
                int idx = _trackedCount++;
                _trackedPartKeys[idx] = partKey;
                _indexByPartKey[partKey] = idx;
                _partTitles[idx] = partTitle ?? string.Empty;
                _cumulativeImpulses[idx] = 0.0;
                _emaDragValues[idx] = 0.0;
                return idx;
            }

            return -1;
        }
    }
}
