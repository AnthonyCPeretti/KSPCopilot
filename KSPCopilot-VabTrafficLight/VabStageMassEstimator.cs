using System.Collections.Generic;

namespace KSPCopilot.VabTrafficLight
{
    /// <summary>
    /// Estima a massa total (ignorando LaunchClamps), massa por estagio superior
    /// e massa de propelente liquido acessivel ao estagio de decolagem.
    /// </summary>
    internal static class VabStageMassEstimator
    {
        private static readonly Dictionary<Part, int> DecoupledStageBuffer = new Dictionary<Part, int>(128);
        private static readonly HashSet<int> PropellantIdsBuffer = new HashSet<int>();
        private static readonly Queue<Part> QueueBuffer = new Queue<Part>(128);
        private static readonly HashSet<Part> VisitedBuffer = new HashSet<Part>();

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

            DecoupledStageBuffer.Clear();
            Part root = ship.Parts[0];
            if (root != null)
            {
                WalkPartTree(root, -1, DecoupledStageBuffer);
            }

            double totalMass = 0.0;
            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part part = ship.Parts[i];
                if (part == null || IsLaunchClamp(part)) continue;

                double wetMass = part.mass + part.GetResourceMass();
                if (wetMass < 0.0) wetMass = 0.0;
                totalMass += wetMass;

                int decoupledAt;
                if (!DecoupledStageBuffer.TryGetValue(part, out decoupledAt))
                {
                    decoupledAt = -1;
                }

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

        /// <summary>
        /// Estima a massa de propelente disponivel para os motores liquidos (nao-SRB) do estagio de decolagem,
        /// percorrendo o grafo de pecas conectadas respeitando bloqueios de crossfeed em desacopladores.
        /// </summary>
        public static double EstimateLaunchStageLiquidPropellantMass(ShipConstruct ship, int launchStage)
        {
            if (ship == null || ship.Parts == null || ship.Parts.Count == 0 || launchStage < 0)
            {
                return 0.0;
            }

            PropellantIdsBuffer.Clear();
            QueueBuffer.Clear();
            VisitedBuffer.Clear();
            HashSet<int> propellantIds = PropellantIdsBuffer;
            Queue<Part> queue = QueueBuffer;
            HashSet<Part> visited = VisitedBuffer;

            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part p = ship.Parts[i];
                if (p == null || p.inverseStage != launchStage || p.Modules == null || IsLaunchClamp(p)) continue;

                bool hasActiveLiquid = false;
                for (int m = 0; m < p.Modules.Count; m++)
                {
                    ModuleEngines eng = p.Modules[m] as ModuleEngines;
                    if (eng == null || !eng.isEnabled || eng.engineShutdown || eng.nonThrustMotor || eng.throttleLocked)
                    {
                        continue;
                    }

                    hasActiveLiquid = true;
                    if (eng.propellants != null)
                    {
                        for (int k = 0; k < eng.propellants.Count; k++)
                        {
                            Propellant prop = eng.propellants[k];
                            if (prop != null && prop.resourceDef != null && prop.resourceDef.density > 0f)
                            {
                                propellantIds.Add(prop.id);
                            }
                        }
                    }
                }

                if (hasActiveLiquid && visited.Add(p))
                {
                    queue.Enqueue(p);
                }
            }

            if (queue.Count == 0 || propellantIds.Count == 0)
            {
                return 0.0;
            }

            double totalPropMassTon = 0.0;

            while (queue.Count > 0)
            {
                Part current = queue.Dequeue();
                if (current == null || IsLaunchClamp(current)) continue;

                if (current.Resources != null)
                {
                    for (int r = 0; r < current.Resources.Count; r++)
                    {
                        PartResource res = current.Resources[r];
                        if (res == null || res.info == null || res.amount <= 0.0 || !res.flowState) continue;
                        if (res.info.density <= 0f) continue;

                        if (propellantIds.Contains(res.info.id))
                        {
                            totalPropMassTon += res.amount * res.info.density;
                        }
                    }
                }

                // Nao atravessa desacopladores sem crossfeed ativo
                if (IsCrossfeedBlocker(current))
                {
                    continue;
                }

                if (current.parent != null && !IsLaunchClamp(current.parent) && visited.Add(current.parent))
                {
                    if (!IsCrossfeedBlocker(current.parent))
                    {
                        queue.Enqueue(current.parent);
                    }
                }

                if (current.children != null)
                {
                    for (int c = 0; c < current.children.Count; c++)
                    {
                        Part child = current.children[c];
                        if (child == null || IsLaunchClamp(child) || IsCrossfeedBlocker(child)) continue;
                        if (visited.Add(child))
                        {
                            queue.Enqueue(child);
                        }
                    }
                }
            }

            return totalPropMassTon;
        }

        private static bool IsLaunchClamp(Part part)
        {
            if (part == null || part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                if (part.Modules[i] is LaunchClamp)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsCrossfeedBlocker(Part part)
        {
            if (part == null || part.fuelCrossFeed) return false;
            return GetActiveDecouplerStage(part) >= 0;
        }

        private static void WalkPartTree(Part part, int inheritedDecoupleStage, Dictionary<Part, int> result)
        {
            if (part == null || result.ContainsKey(part)) return;

            int selfDecoupleStage = inheritedDecoupleStage;
            int decouplerStage = GetActiveDecouplerStage(part);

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
