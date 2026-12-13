using KSPCopilot.Math;
using UnityEngine;

namespace KSPCopilot.Core
{
    /// <summary>
    /// Bootstrap inicial da Fase 0 para validar carregamento do CopilotCore no KSP_Dev.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class CopilotCoreBootstrap : MonoBehaviour
    {
        public const string ModVersion = "0.1.0";

        private void Awake()
        {
            DontDestroyOnLoad(this);
            Debug.Log("[KSPCopilot.Core] Inicializado v" + ModVersion +
                      " (g0=" + PhysicsConstants.StandardGravity.ToString("F5") + ")");
        }
    }
}

