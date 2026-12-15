using System;
using System.Collections.Generic;
using KSPCopilot.Math;
using KSPCopilot.Math.LandingGear;
using ModuleWheels;
using UnityEngine;

namespace KSPCopilot.GearCheck
{
    internal static class GearPartScanner
    {
        internal struct WheelControlCache
        {
            public ModuleWheelSteering Steering;
            public ModuleWheelBrakes Brakes;
        }

        private static readonly HashSet<int> WheelPartKeysBuffer = new HashSet<int>();
        private static readonly HashSet<int> TouchedBuffer = new HashSet<int>();

        public static GearInspectionInput ScanShip(
            ShipConstruct ship,
            bool isSph,
            double gravityMs2,
            Dictionary<int, Part> partsByKey,
            List<WheelControlCache> controlCache = null)
        {
            partsByKey.Clear();
            if (controlCache != null) controlCache.Clear();
            if (ship == null || ship.Parts == null || ship.Parts.Count == 0)
            {
                return new GearInspectionInput(isSph, 0.0, gravityMs2);
            }

            Vector3 forwardAxis = isSph ? Vector3.forward : Vector3.up;

            // 1) CoM umido 3D, massa total e comprimento longitudinal (ignorando LaunchClamps)
            double totalMass = 0.0;
            Vector3d weightedPos = Vector3d.zero;
            float minAxis = float.MaxValue;
            float maxAxis = float.MinValue;

            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part p = ship.Parts[i];
                if (p == null || IsLaunchClamp(p)) continue;

                Vector3 pos = p.transform.position;
                float proj = Vector3.Dot(pos, forwardAxis);
                if (proj < minAxis) minAxis = proj;
                if (proj > maxAxis) maxAxis = proj;

                double m = p.mass + p.GetResourceMass();
                if (m <= 0.0) continue;
                totalMass += m;
                weightedPos += new Vector3d(pos.x, pos.y, pos.z) * m;
            }

            Vector3 comPos = totalMass > 0.0
                ? new Vector3((float)(weightedPos.x / totalMass), (float)(weightedPos.y / totalMass), (float)(weightedPos.z / totalMass))
                : Vector3.zero;
            double vesselLength = maxAxis > minAxis ? System.Math.Max(2.0, maxAxis - minAxis) : 10.0;

            // 2) Coleta rodas e pernas de pouso (ModuleWheelBase)
            var units = new List<GearUnitSpec>(16);
            WheelPartKeysBuffer.Clear();
            HashSet<int> wheelPartKeys = WheelPartKeysBuffer;
            double mainZSum = 0.0;
            int mainZCount = 0;
            double minWheelZ = double.MaxValue;
            double minWheelY = double.MaxValue;

            for (int i = 0; i < ship.Parts.Count; i++)
            {
                Part p = ship.Parts[i];
                if (p == null || IsLaunchClamp(p)) continue;

                ModuleWheelBase wb = null;
                ModuleWheelSuspension susp = null;
                ModuleWheelDamage dmg = null;
                ModuleWheelSteering steer = null;
                ModuleWheelBrakes brakes = null;

                if (p.Modules != null)
                {
                    for (int m = 0; m < p.Modules.Count; m++)
                    {
                        PartModule pm = p.Modules[m];
                        if (pm == null) continue;

                        if (wb == null && pm is ModuleWheelBase)
                            wb = (ModuleWheelBase)pm;
                        else if (susp == null && pm is ModuleWheelSuspension)
                            susp = (ModuleWheelSuspension)pm;
                        else if (dmg == null && pm is ModuleWheelDamage)
                            dmg = (ModuleWheelDamage)pm;
                        else if (steer == null && pm is ModuleWheelSteering)
                            steer = (ModuleWheelSteering)pm;
                        else if (brakes == null && pm is ModuleWheelBrakes)
                            brakes = (ModuleWheelBrakes)pm;
                    }
                }

                if (wb == null) continue;

                int key = p.GetInstanceID();
                partsByKey[key] = p;
                wheelPartKeys.Add(key);

                GearUnitKind kind = wb.wheelType == WheelType.LEG
                    ? GearUnitKind.LandingLeg
                    : (wb.wheelType == WheelType.MOTORIZED ? GearUnitKind.RoverWheel : GearUnitKind.RetractableOrFixedWheel);

                if (controlCache != null && (steer != null || brakes != null))
                {
                    controlCache.Add(new WheelControlCache { Steering = steer, Brakes = brakes });
                }

                Transform wt = wb.wheelColliderHost;
                if (wt == null && !string.IsNullOrEmpty(wb.wheelColliderTransformName))
                {
                    wt = p.FindModelTransform(wb.wheelColliderTransformName);
                }
                if (wt == null) wt = p.transform;

                // No Editor do KSP, groundHeightOffset e o valor oficial da Squad da origem da peca ate o contato real do pneu/pe na pista.
                Vector3 contactPos;
                if (wb.groundHeightOffset > 0.01f)
                {
                    Vector3 downAxis = wt.up.sqrMagnitude > 0.0001f ? -wt.up.normalized : Vector3.down;
                    if (Vector3.Dot(downAxis, Vector3.down) < 0.25f) downAxis = Vector3.down;
                    contactPos = p.transform.position + downAxis * wb.groundHeightOffset;
                }
                else
                {
                    float bottomY = GetPartBottomY(p);
                    contactPos = new Vector3(p.transform.position.x, bottomY, p.transform.position.z);
                }

                double fwdOffset;
                double latOffset;
                double contactY = contactPos.y - comPos.y;
                double camberDeg = 0.0;
                double toeDeg = 0.0;

                if (isSph)
                {
                    fwdOffset = contactPos.z - comPos.z;
                    latOffset = contactPos.x - comPos.x;

                    if (kind != GearUnitKind.LandingLeg)
                    {
                        Vector3 upN = wt.up.sqrMagnitude > 0.0001f ? wt.up.normalized : Vector3.up;
                        camberDeg = Mathf.Asin(Mathf.Clamp(Mathf.Abs(Vector3.Dot(upN, Vector3.right)), 0f, 1f)) * Mathf.Rad2Deg;

                        Vector3 fwdHoriz = new Vector3(wt.forward.x, 0f, wt.forward.z);
                        if (fwdHoriz.sqrMagnitude > 0.001f)
                        {
                            float absDot = Mathf.Abs(Vector3.Dot(fwdHoriz.normalized, Vector3.forward));
                            toeDeg = Mathf.Acos(Mathf.Clamp(absDot, 0f, 1f)) * Mathf.Rad2Deg;
                        }
                    }

                    if (fwdOffset <= 0.15)
                    {
                        mainZSum += contactPos.z;
                        mainZCount++;
                    }
                    if (contactPos.z < minWheelZ) minWheelZ = contactPos.z;
                    if (contactY < minWheelY) minWheelY = contactY;
                }
                else
                {
                    fwdOffset = contactPos.x - comPos.x;
                    latOffset = contactPos.z - comPos.z;
                }

                double maxLoad = (susp != null && susp.maximumLoad > 0f) ? susp.maximumLoad : 10.0;
                double stressTol = dmg != null ? dmg.stressTolerance : 2000.0;
                double impactTol = dmg != null ? dmg.impactTolerance : 1000.0;
                string title = p.partInfo != null ? p.partInfo.title : p.name;

                units.Add(new GearUnitSpec(
                    key,
                    title,
                    kind,
                    maxLoad,
                    stressTol,
                    impactTol,
                    fwdOffset,
                    latOffset,
                    contactY,
                    camberDeg,
                    toeDeg,
                    steer != null,
                    steer != null && steer.steeringEnabled,
                    brakes != null,
                    brakes != null ? brakes.brakeTweakable : 0.0));
            }

            // 3) Tailstrike (SPH) e Clearance do Motor (VAB)
            double lowestAftY = double.NaN;
            double lowestAftFwd = double.NaN;
            double lowestEngineY = double.NaN;

            if (isSph && units.Count > 0)
            {
                double refMainZ = mainZCount > 0 ? (mainZSum / mainZCount) : minWheelZ;
                double worstAngle = double.MaxValue;

                for (int i = 0; i < ship.Parts.Count; i++)
                {
                    Part p = ship.Parts[i];
                    if (p == null || IsLaunchClamp(p) || wheelPartKeys.Contains(p.GetInstanceID())) continue;

                    double partZ = p.transform.position.z;
                    double aftDist = refMainZ - partZ;
                    if (aftDist <= 0.35) continue;

                    double bottomYRel = GetPartBottomY(p) - comPos.y;
                    double angle = System.Math.Atan2(bottomYRel - minWheelY, aftDist);
                    if (angle < worstAngle)
                    {
                        worstAngle = angle;
                        lowestAftY = bottomYRel;
                        lowestAftFwd = partZ - comPos.z;
                    }
                }
            }
            else if (!isSph && units.Count > 0)
            {
                double minEng = double.MaxValue;
                for (int i = 0; i < ship.Parts.Count; i++)
                {
                    Part p = ship.Parts[i];
                    if (p == null || IsLaunchClamp(p)) continue;
                    if (p.FindModuleImplementing<ModuleEngines>() == null) continue;

                    double engBottomRel = GetPartBottomY(p) - comPos.y;
                    if (engBottomRel < minEng) minEng = engBottomRel;
                }

                if (minEng < double.MaxValue) lowestEngineY = minEng;
            }

            return new GearInspectionInput(
                isSph,
                totalMass,
                gravityMs2 > 0.0 ? gravityMs2 : PhysicsConstants.StandardGravity,
                lowestAftY,
                lowestAftFwd,
                lowestEngineY,
                vesselLength,
                units);
        }

        public static int ApplyFixes(IList<GearFixAction> fixes, Dictionary<int, Part> partsByKey)
        {
            if (fixes == null || fixes.Count == 0 || partsByKey == null) return 0;

            TouchedBuffer.Clear();
            HashSet<int> touched = TouchedBuffer;
            for (int i = 0; i < fixes.Count; i++)
            {
                GearFixAction fix = fixes[i];
                Part root;
                if (!partsByKey.TryGetValue(fix.PartKey, out root) || root == null) continue;

                ApplyFixToPart(root, fix, touched);
                if (root.symmetryCounterparts != null)
                {
                    for (int s = 0; s < root.symmetryCounterparts.Count; s++)
                    {
                        Part sym = root.symmetryCounterparts[s];
                        if (sym != null) ApplyFixToPart(sym, fix, touched);
                    }
                }
            }

            return touched.Count;
        }

        public static float ComputeControlsChecksum(IList<WheelControlCache> controlCache)
        {
            if (controlCache == null || controlCache.Count == 0) return 0f;

            float sum = 0f;
            for (int i = 0; i < controlCache.Count; i++)
            {
                WheelControlCache entry = controlCache[i];
                int idx = i + 1;
                if (entry.Steering != null && entry.Steering.steeringEnabled) sum += 1000f * idx;
                if (entry.Brakes != null) sum += entry.Brakes.brakeTweakable * idx;
            }

            return sum;
        }

        private static void ApplyFixToPart(Part part, GearFixAction fix, HashSet<int> touched)
        {
            bool changed = false;
            if (fix.ChangeSteering)
            {
                ModuleWheelSteering steer = part.FindModuleImplementing<ModuleWheelSteering>();
                if (steer != null && steer.steeringEnabled != fix.TargetSteeringEnabled)
                {
                    steer.steeringEnabled = fix.TargetSteeringEnabled;
                    changed = true;
                }
            }

            if (fix.ChangeBrakes)
            {
                ModuleWheelBrakes brakes = part.FindModuleImplementing<ModuleWheelBrakes>();
                if (brakes != null && Mathf.Abs(brakes.brakeTweakable - (float)fix.TargetBrakePercent) > 0.5f)
                {
                    brakes.brakeTweakable = (float)fix.TargetBrakePercent;
                    changed = true;
                }
            }

            if (changed) touched.Add(part.GetInstanceID());
        }

        private static float GetPartBottomY(Part part)
        {
            Bounds[] bounds = PartGeometryUtil.GetPartRendererBounds(part);
            if (bounds == null || bounds.Length == 0) return part.transform.position.y;

            float minY = float.MaxValue;
            for (int i = 0; i < bounds.Length; i++)
            {
                if (bounds[i].min.y < minY) minY = bounds[i].min.y;
            }
            return minY < float.MaxValue ? minY : part.transform.position.y;
        }

        private static bool IsLaunchClamp(Part part)
        {
            if (part.Modules == null) return false;
            for (int i = 0; i < part.Modules.Count; i++)
            {
                if (part.Modules[i] is LaunchClamp) return true;
            }
            return false;
        }
    }
}
