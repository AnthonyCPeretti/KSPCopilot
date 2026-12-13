using System.Collections.Generic;
using KSPCopilot.Math.Propulsion;

namespace KSPCopilot.Core.Propulsion
{
    /// <summary>
    /// Referencia viva para um motor no editor/voo, permitindo leitura de telemetria e aplicacao segura de Thrust Limiter.
    /// </summary>
    public interface IEngineHandle
    {
        int StageIndex { get; }
        bool IsThrottleLocked { get; }
        bool IsEnabled { get; }
        float CurrentThrustPercentage { get; }
        EngineSpec ToSpec(int engineKey, double atmPressureAtm, double atmTempK, double atmDensity);
        void SetThrustPercentage(float percent, bool propagateToSymmetry);
    }

    /// <summary>
    /// Ponto de extensao para suportar motores Stock (MVP) e futuros adaptadores (ex.: KSPI-E via reflection).
    /// </summary>
    public interface IEngineProvider
    {
        string ProviderId { get; }
        void CollectEngines(IList<Part> parts, List<IEngineHandle> output);
    }

    public static class EngineProviderRegistry
    {
        private static readonly List<IEngineProvider> Providers = new List<IEngineProvider>(4)
        {
            new StockEngineProvider()
        };

        public static void Register(IEngineProvider provider)
        {
            if (provider == null) return;
            for (int i = 0; i < Providers.Count; i++)
            {
                if (Providers[i].ProviderId == provider.ProviderId)
                {
                    Providers[i] = provider;
                    return;
                }
            }
            Providers.Add(provider);
        }

        public static void CollectAll(IList<Part> parts, List<IEngineHandle> output)
        {
            output.Clear();
            if (parts == null || parts.Count == 0) return;

            for (int i = 0; i < Providers.Count; i++)
            {
                Providers[i].CollectEngines(parts, output);
            }
        }
    }
}
