using HarmonyLib;
using Overload;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;

namespace GameMod
{
    static class MPDamageEffects
    {
        public static int mms_damageeffect_alpha_mult = 30;
        public static int mms_damageeffect_drunk_blur_mult = 10;

        // Original orange color overlay deemed too intense in most MP situations, allow for reducing the alpha
        internal static void AdjustAlpha(ref float a)
        {
            PlayerShip player_ship = GameManager.m_player_ship;

            // Original alpha
            a = UIManager.menu_flash_fade * Mathf.Min(0.1f, player_ship.m_damage_flash_slow * 0.1f) + Mathf.Min(0.2f, player_ship.m_damage_flash_fast * 0.2f) * (GameplayManager.IsMultiplayerActive ? ((float)MPDamageEffects.mms_damageeffect_alpha_mult) / 100f : 1f);
        }

        // Change damage color
        internal static IEnumerable<CodeInstruction> TranspileDamageAlpha(IEnumerable<CodeInstruction> codes)
        {
            int state = 0;
            foreach (var code in codes)
            {
                if (state == 0 && code.opcode == OpCodes.Stloc_2)
                {
                    yield return code;
                    yield return new CodeInstruction(OpCodes.Ldloca, 2);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MPDamageEffects), "AdjustAlpha"));
                    state = 1;
                    continue;
                }

                yield return code;
            }
        }

        // Original drunk blur effect on damage deemed too intense in many MP situations, allow adjustment
        internal static void ScaleDrunkBlur(DrunkBlur ___m_drunk_blur)
        {
            if (___m_drunk_blur != null)
            {
                ___m_drunk_blur.strength *= GameplayManager.IsMultiplayerActive ? ((float)MPDamageEffects.mms_damageeffect_drunk_blur_mult) / 100f : 1f;
            }
        }
    }
}
