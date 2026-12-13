using System.Collections.Generic;

namespace KSPCopilot.VabTrafficLight
{
    /// <summary>
    /// Estima a massa total da nave e a massa restante em cada estagio superior no Editor
    /// percorrendo a arvore de pecas e identificando desacopladores (ModuleDecouple / ModuleAnchoredDecoupler).
    /// </summary>
    internal static class VabStageMassEstimator
    {
        public static double EstimateStageMasses(
            ShipConstruct ship,
            Dictionary<int, double> stageMassByIndex,
            HashSet<int> engineStages)
        {
            stageMassByIndex.Clear();
            if (ship == null || ship.Parts == null || ship.Parts.Count == 0)
            {
                return 0.0;
            }

            // Mapa: part -> maior estagio em que ela e descartada (-1 se nunca e descartada)
            var decoupledStageByPart = new Dictionary<Part, int>(ship.Parts.Count);
            Part root = ship.Parts[0];
            if (root != null)
            {
                WalkPartTree(root, -1, decoupledStageByPart);
            }

            double totalMass = 0.0;
            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part part = ship.Parts[i];
                if (part == null) continue;

                double wetMass = part.mass + part.GetResourceMass();
                if (wetMass < 0.0) wetMass = 0.0;
                totalMass += wetMass;

                int decoupledAt;
                if (!decoupledStageByPart.TryGetValue(part, out decoupledAt))
                {
                    decoupledAt = -1;
                }

                // Se a peca ainda nao foi descartada quando o estagio S aciona (decoupledAt < S), soma na massa de S
                foreach (int stage in engineStages)
                {
                    if (decoupledAt < stage)
                    {
                        double prev;
                        stageMassByIndex.TryGetValue(stage, out prev);
                        stageMassByIndex[stage] = prev + wetMass;
                    }
                }
            }

            return totalMass;
        }

        private static void WalkPartTree(Part part, int inheritedDecoupleStage, Dictionary<Part, int> result)
        {
            if (part == null || result.ContainsKey(part)) return;

            int selfDecoupleStage = inheritedDecoupleStage;
            int decouplerStage = GetActiveDecouplerStage(part);

            // Um desacoplador (ex.: radial ou stack) solta sua subarvore no seu inverseStage.
            // Se o proprio desacoplador e radial, ele normalmente fica preso ao pai ou cai junto; para estimativa conservadora,
            // os filhos abaixo dele sao descartados em decouplerStage.
            int childDecoupleStage = inheritedDecoupleStage;
            if (decouplerStage >= 0 && decouplerStage > childDecoupleStage)
            {
                childDecoupleStage = decouplerStage;
            }

            result[part] = selfDecoupleStage;

            if (part.children == null) return;
            for (int i = 0; i < part.children.Count; i++)
            {
                WalkPartTree(part.children[i], childDecoupleStage, result);
            }
        }

        private static int GetActiveDecouplerStage(Part part)
        {
            if (part.Modules == null) return -1;

            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule pm = part.Modules[i];
                ModuleDecouple dec = pm as ModuleDecouple;
                if (dec != null && dec.isEnabled && dec.stagingEnabled)
                {
                    return part.inverseStage;
                }

                ModuleAnchoredDecoupler rad = pm as ModuleAnchoredDecoupler;
                if (rad != null && rad.isEnabled && rad.stagingEnabled)
                {
                    return part.inverseStage;
                }
            }

            return -1;
        }
    }
}

