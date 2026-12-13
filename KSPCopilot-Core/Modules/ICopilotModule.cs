using System;
using System.Collections.Generic;

namespace KSPCopilot.Core.Modules
{
    [Flags]
    public enum CopilotScene
    {
        None = 0,
        Editor = 1,
        Flight = 2,
        Both = Editor | Flight
    }

    /// <summary>
    /// Contrato implementado por cada modulo satelite para se integrar ao hub unico do CopilotCore.
    /// </summary>
    public interface ICopilotModule
    {
        string Id { get; }
        string DisplayName { get; }
        CopilotScene SupportedScenes { get; }
        bool IsVisible { get; set; }
        string StatusBadge { get; }
    }

    /// <summary>
    /// Registro leve de modulos ativos na cena atual.
    /// </summary>
    public static class CopilotRegistry
    {
        private static readonly List<ICopilotModule> ModulesInternal = new List<ICopilotModule>(8);

        public static IReadOnlyList<ICopilotModule> Modules
        {
            get { return ModulesInternal; }
        }

        public static void Register(ICopilotModule module)
        {
            if (module == null) return;

            for (int i = 0; i < ModulesInternal.Count; i++)
            {
                if (string.Equals(ModulesInternal[i].Id, module.Id, StringComparison.Ordinal))
                {
                    ModulesInternal[i] = module;
                    return;
                }
            }

            ModulesInternal.Add(module);
        }

        public static void Unregister(ICopilotModule module)
        {
            if (module == null) return;
            ModulesInternal.Remove(module);
        }

        public static void UnregisterById(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = ModulesInternal.Count - 1; i >= 0; i--)
            {
                if (string.Equals(ModulesInternal[i].Id, id, StringComparison.Ordinal))
                {
                    ModulesInternal.RemoveAt(i);
                }
            }
        }
    }
}

