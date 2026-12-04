using System;
using HarmonyLib;
using Overload;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;

/// <summary>
/// Converts the 2D homing weapon warning cues into 3D ones coming from the actual projectile angle
/// </summary>
namespace GameMod
{
    public static class MPDirectionalWarning
    {
        public static bool mms_directional_warnings { get; set; } = true;
        public static string GetMMSDirectionalWarnings()
        {
            return MenuManager.GetToggleSetting(Convert.ToInt32(mms_directional_warnings));
        }

        public static Transform homingPos;

        // calculates direction and plays cues in 3D if it's enabled in the menu setting, otherwise use the 2D cue call
        public static void PlayCueWarning(SFXCue sfx_type, float vol_mod = 1f, float pitch_mod = 0f, float delay = 0f, bool reverb = false)
        {
            if (MPDirectionalWarning.mms_directional_warnings)
            {
                Vector3 homingDir = Vector3.MoveTowards(GameManager.m_player_ship.c_transform_position, homingPos.localPosition, 0.7f);
                SFXCueManager.PlayCuePos(sfx_type, homingDir, vol_mod, pitch_mod, false, delay, 1f);
            }
            else
            {
                SFXCueManager.PlayCue2D(sfx_type, vol_mod, pitch_mod, delay, reverb);
            }
        }

        // stores the Transform of the creeper in MPDirectionalWarning for use during 3D cue playback
        internal static IEnumerable<CodeInstruction> TranspileStoreCreeperTransform(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                yield return code;

                if (code.opcode == OpCodes.Stsfld && code.operand == AccessTools.Field(typeof(Projectile), "PlayerLockOnMinDistanceSq"))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Projectile), "c_transform"));
                    yield return new CodeInstruction(OpCodes.Stsfld, AccessTools.Field(typeof(MPDirectionalWarning), "homingPos"));
                }
            }
        }
    }
}