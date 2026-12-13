using KSPCopilot.Core;
using UnityEngine;

namespace KSPCopilot.VabTrafficLight
{
    /// <summary>
    /// Esqueleto da Fase 0 do Pilar 1 (Semáforo de Engenharia no VAB), isolado na cena EditorAny.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EditorAny, false)]
    public class VabTrafficLightAddon : MonoBehaviour
    {
        private void Start()
        {
            Debug.Log("[KSPCopilot.VabTrafficLight] Pronto na cena Editor (Core v" +
                      CopilotCoreBootstrap.ModVersion + ")");
        }
    }
}

