using System;
using System.Collections.Generic;
using KSPCopilot.Core.Settings;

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
    /// Extensao para modulos do VAB/SPH que renderizam como abas dentro da janela unificada do Editor.
    /// </summary>
    public interface IEditorTabModule : ICopilotModule
    {
        string TabLabel { get; }
        int TabOrder { get; }
        void DrawTabContents();
        void OnSelectedBodyChanged(CelestialBody body);
        void OnTabActivated();
        void OnEditorWindowClosed();
    }

    /// <summary>
    /// Contexto compartilhado no Editor (corpo celeste unico, estado aberto/ativo da janela unificada).
    /// </summary>
    public static class CopilotEditorContext
    {
        private const string PrefEditorBody = "editor_selected_body";

        private static CelestialBody _selectedBody;
        private static bool _bodyInitialized;

        public static bool IsEditorPanelOpen { get; internal set; }
        public static string ActiveTabId { get; internal set; }

        public static event Action<CelestialBody> SelectedBodyChanged;
        public static event Action EditorLayoutInvalidated;

        public static CelestialBody SelectedBody
        {
            get
            {
                EnsureBodyInitialized();
                return _selectedBody;
            }
        }

        public static void EnsureBodyInitialized()
        {
            if (_bodyInitialized && _selectedBody != null) return;
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;

            string savedName = CopilotSettings.Instance.GetString(PrefEditorBody, "Kerbin");
            _selectedBody = ResolveBody(savedName);
            _bodyInitialized = true;
        }

        public static void SelectBodyByName(string bodyName, bool save = true)
        {
            CelestialBody next = ResolveBody(bodyName);
            if (next == null) return;

            bool changed = _selectedBody != next || !_bodyInitialized;
            _selectedBody = next;
            _bodyInitialized = true;

            if (save)
            {
                CopilotSettings.Instance.SetString(PrefEditorBody, next.bodyName, saveImmediately: true);
            }

            if (changed)
            {
                NotifyBodyChanged(next);
            }
        }

        public static void CycleBody(int delta)
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;

            EnsureBodyInitialized();
            int currentIdx = 0;
            if (_selectedBody != null)
            {
                int idx = FlightGlobals.Bodies.IndexOf(_selectedBody);
                if (idx >= 0) currentIdx = idx;
            }

            int nextIdx = (currentIdx + delta + FlightGlobals.Bodies.Count) % FlightGlobals.Bodies.Count;
            SelectBodyByName(FlightGlobals.Bodies[nextIdx].bodyName, save: true);
        }

        public static void RequestLayoutRefresh()
        {
            Action handler = EditorLayoutInvalidated;
            if (handler != null) handler();
        }

        private static void NotifyBodyChanged(CelestialBody body)
        {
            Action<CelestialBody> handler = SelectedBodyChanged;
            if (handler != null) handler(body);

            IReadOnlyList<ICopilotModule> modules = CopilotRegistry.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                IEditorTabModule tab = modules[i] as IEditorTabModule;
                if (tab != null) tab.OnSelectedBodyChanged(body);
            }

            RequestLayoutRefresh();
        }

        private static CelestialBody ResolveBody(string name)
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return null;
            if (string.IsNullOrEmpty(name)) name = "Kerbin";

            for (int i = 0; i < FlightGlobals.Bodies.Count; i++)
            {
                if (string.Equals(FlightGlobals.Bodies[i].bodyName, name, StringComparison.OrdinalIgnoreCase))
                {
                    return FlightGlobals.Bodies[i];
                }
            }

            return FlightGlobals.GetHomeBody() ?? FlightGlobals.Bodies[0];
        }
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

