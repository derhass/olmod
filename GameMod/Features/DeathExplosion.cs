using HarmonyLib;
using Overload;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;

namespace GameMod
{
    internal static class MPDeathExplosion
    {
        public static bool mms_reduced_ship_explosions = true;

        internal static void CreateExitMovingExplosion(Vector3 vector)
        {
            if (!GameplayManager.IsMultiplayer || !MPDeathExplosion.mms_reduced_ship_explosions)
            {
                ExplosionManager.CreateExitMovingExplosion(vector);
            }
        }

        internal static void StartAndEmitParticleInstant(ParticleSubManager psm, int pp_idx, Vector3 pos, Quaternion rot, int emit_count)
        {
            if (!GameplayManager.IsMultiplayer || !MPDeathExplosion.mms_reduced_ship_explosions)
            {
                psm.StartAndEmitParticleInstant(pp_idx, pos, rot, emit_count);
            }
        }

        internal static void CreateExpElementFromResourcesAndEmit(FXExpElement exp_element, Transform transform, int emit_count, bool all = false)
        {
            if (!GameplayManager.IsMultiplayer || !MPDeathExplosion.mms_reduced_ship_explosions)
            {
                ExplosionManager.CreateExpElementFromResourcesAndEmit(exp_element, transform, emit_count, all);
            }
        }

        internal static void CreateMinorExplosion(Vector3 vector)
        {
            if (!GameplayManager.IsMultiplayer || !MPDeathExplosion.mms_reduced_ship_explosions)
            {
                ExplosionManager.CreateMinorExplosion(vector);
            }
        }

        static ParticleElement CreateRandomExplosionSimple(Transform transform, float scale = 1f, float sim_speed = 1f)
        {
            if (!GameplayManager.IsMultiplayer || !MPDeathExplosion.mms_reduced_ship_explosions)
            {
                return ExplosionManager.CreateRandomExplosionSimple(transform, scale, sim_speed);
            }

            return null;
        }

        internal static IEnumerable<CodeInstruction> TranspileStartDying(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Callvirt && code.operand == AccessTools.Method(typeof(ParticleSubManager), "StartAndEmitParticleInstant"))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(MPDeathExplosion), "StartAndEmitParticleInstant");
                }

                if (code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(ExplosionManager), "CreateRandomExplosionSimple"))
                    code.operand = AccessTools.Method(typeof(MPDeathExplosion), "CreateRandomExplosionSimple");

                yield return code;
            }
        }
    }
}
