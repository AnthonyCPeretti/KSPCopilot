using System;
using System.Collections.Generic;
using KSPCopilot.Math;
using KSPCopilot.Math.Propulsion;
using UnityEngine;

namespace KSPCopilot.Core.Propulsion
{
    /// <summary>
    /// Implementacao padrao para ModuleEngines / ModuleEnginesFX.
    /// Le diretamente das instancias vivas das pecas (compativel com TweakScale, B9PartSwitch e MultiModeEngine).
    /// </summary>
    public sealed class StockEngineProvider : IEngineProvider
    {
        public string ProviderId
        {
            get { return "stock_engines"; }
        }

        public void CollectEngines(IList<Part> parts, List<IEngineHandle> output)
        {
            for (int p = 0; p < parts.Count; p++)
            {
                Part part = parts[p];
                if (part == null || part.Modules == null) continue;

                MultiModeEngine multiMode = part.FindModuleImplementing<MultiModeEngine>();
                string activeModeId = null;
                if (multiMode != null)
                {
                    activeModeId = multiMode.runningPrimary ? multiMode.primaryEngineID : multiMode.secondaryEngineID;
                }

                for (int m = 0; m < part.Modules.Count; m++)
                {
                    ModuleEngines engine = part.Modules[m] as ModuleEngines;
                    if (engine == null) continue;

                    if (activeModeId != null && !string.Equals(engine.engineID, activeModeId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    output.Add(new StockEngineHandle(part, engine));
                }
            }
        }

        private sealed class StockEngineHandle : IEngineHandle
        {
            private readonly Part _part;
            private readonly ModuleEngines _engine;

            public StockEngineHandle(Part part, ModuleEngines engine)
            {
                _part = part;
                _engine = engine;
            }

            public int StageIndex
            {
                get { return _part != null ? _part.inverseStage : -1; }
            }

            public bool IsThrottleLocked
            {
                get { return _engine != null && _engine.throttleLocked; }
            }

            public bool IsEnabled
            {
                get
                {
                    if (_part == null || _engine == null) return false;
                    return _engine.isEnabled && !_engine.engineShutdown && !_engine.nonThrustMotor;
                }
            }

            public float CurrentThrustPercentage
            {
                get { return _engine != null ? _engine.thrustPercentage : 100f; }
            }

            public EngineSpec ToSpec(int engineKey, double atmPressureAtm, double atmTempK, double atmDensity)
            {
                string title = (_part != null && _part.partInfo != null) ? _part.partInfo.title : "Engine";
                double vacThrust = ComputeVacuumMaxThrust();
                double atmThrust = ComputeAtmMaxThrust(atmPressureAtm, atmTempK, atmDensity, vacThrust);
                double maxMassFlow = ComputeMaxMassFlowTonPerSec(vacThrust);
                double ownPropellantTon = IsThrottleLocked ? ComputeOwnPropellantMassTon() : 0.0;
                bool hasGimbal = HasActiveGimbal();

                return new EngineSpec(
                    engineKey,
                    title,
                    StageIndex,
                    IsThrottleLocked,
                    IsEnabled,
                    atmThrust,
                    vacThrust,
                    _engine != null ? _engine.thrustPercentage : 100.0,
                    maxMassFlow,
                    ownPropellantTon,
                    hasGimbal);
            }

            public void SetThrustPercentage(float percent, bool propagateToSymmetry)
            {
                if (_engine == null) return;

                float clamped = Mathf.Clamp(percent, 0f, 100f);
                _engine.thrustPercentage = clamped;

                if (!propagateToSymmetry || _part == null || _part.symmetryCounterparts == null)
                {
                    return;
                }

                string targetEngineId = _engine.engineID;
                for (int i = 0; i < _part.symmetryCounterparts.Count; i++)
                {
                    Part symPart = _part.symmetryCounterparts[i];
                    if (symPart == null || symPart.Modules == null) continue;

                    for (int m = 0; m < symPart.Modules.Count; m++)
                    {
                        ModuleEngines symEngine = symPart.Modules[m] as ModuleEngines;
                        if (symEngine == null) continue;

                        if (string.IsNullOrEmpty(targetEngineId) ||
                            string.Equals(symEngine.engineID, targetEngineId, StringComparison.Ordinal))
                        {
                            symEngine.thrustPercentage = clamped;
                            break;
                        }
                    }
                }
            }

            private double ComputeMaxMassFlowTonPerSec(double vacThrust)
            {
                if (_engine == null) return 0.0;

                if (_engine.maxFuelFlow > 0.00001f && !float.IsNaN(_engine.maxFuelFlow) && !float.IsInfinity(_engine.maxFuelFlow))
                {
                    return _engine.maxFuelFlow;
                }

                if (_engine.atmosphereCurve != null && vacThrust > 0.0)
                {
                    float ispVac = _engine.atmosphereCurve.Evaluate(0f);
                    if (ispVac > 1f)
                    {
                        return vacThrust / (ispVac * PhysicsConstants.StandardGravity);
                    }
                }

                return 0.0;
            }

            private double ComputeOwnPropellantMassTon()
            {
                if (_part == null || _part.Resources == null) return 0.0;

                double massTon = 0.0;
                for (int i = 0; i < _part.Resources.Count; i++)
                {
                    PartResource res = _part.Resources[i];
                    if (res == null || res.info == null || res.amount <= 0.0) continue;
                    if (res.info.density <= 0f) continue;

                    if (IsConsumedByEngine(res.info.id))
                    {
                        massTon += res.amount * res.info.density;
                    }
                }

                return massTon;
            }

            private bool IsConsumedByEngine(int resourceId)
            {
                if (_engine == null || _engine.propellants == null || _engine.propellants.Count == 0)
                {
                    return true;
                }

                for (int i = 0; i < _engine.propellants.Count; i++)
                {
                    Propellant p = _engine.propellants[i];
                    if (p != null && p.id == resourceId)
                    {
                        return true;
                    }
                }

                return false;
            }

            private bool HasActiveGimbal()
            {
                if (_part == null) return false;
                ModuleGimbal gimbal = _part.FindModuleImplementing<ModuleGimbal>();
                if (gimbal == null) return false;
                return gimbal.isEnabled && !gimbal.gimbalLock && gimbal.gimbalRange > 0.1f && gimbal.gimbalLimiter > 0.1f;
            }

            private double ComputeVacuumMaxThrust()
            {
                if (_engine == null) return 0.0;

                float vac = _engine.MaxThrustOutputVac(false);
                if (vac > 0.0001f && !float.IsNaN(vac) && !float.IsInfinity(vac))
                {
                    return vac;
                }

                return _engine.maxThrust > 0f ? _engine.maxThrust : 0.0;
            }

            private double ComputeAtmMaxThrust(double atmPressureAtm, double atmTempK, double atmDensity, double vacThrust)
            {
                if (_engine == null) return 0.0;

                if (atmPressureAtm <= 0.00001)
                {
                    return _engine.atmChangeFlow ? 0.0 : vacThrust;
                }

                float atmThrust = _engine.MaxThrustOutputAtm(false, false, (float)atmPressureAtm, atmTempK, atmDensity);
                if (atmThrust > 0.0001f && !float.IsNaN(atmThrust) && !float.IsInfinity(atmThrust))
                {
                    return atmThrust;
                }

                if (!_engine.atmChangeFlow && _engine.atmosphereCurve != null && vacThrust > 0.0)
                {
                    float ispVac = _engine.atmosphereCurve.Evaluate(0f);
                    float ispAtm = _engine.atmosphereCurve.Evaluate((float)atmPressureAtm);
                    if (ispVac > 0.01f && ispAtm > 0f)
                    {
                        return vacThrust * (ispAtm / ispVac);
                    }
                }

                return 0.0;
            }
        }
    }
}
