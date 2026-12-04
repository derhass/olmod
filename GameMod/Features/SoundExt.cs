using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Audio;
using System;
using System.Reflection;
using System.IO;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace GameMod
{
    // not ready yet

    /*public enum NewSounds
    {
        // last index in the original table is 486, we start there. Add new clips before num and bump the counts up.
        tbbolt = 486,
        novathrust = 487,
        devthrust = 488,
        NUM = 489
    }*/

    public static class MPSoundExt
    {
        public static bool mms_distinct_kill_sound = false;

        //public static AssetBundle ab;
        public static GameObject[] m_a_object = new GameObject[512];
        public static AudioSource[] m_a_source = new AudioSource[512];
        public static AudioLowPassFilter[] m_a_filter = new AudioLowPassFilter[512];

        // Increases the loop wait time for the energy center sounds. There is a noticeable performance hit when charging.
        internal static IEnumerable<CodeInstruction> TranspileEnergyCueTimer(IEnumerable<CodeInstruction> codes)
        {
            bool state = false;
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldc_R4 && (float)code.operand == 0.1f)
                {
                    if (!state) // first one is the sound cue timer
                    {
                        code.operand = 0.5f;
                        state = true;
                    }
                    else // remaining ones are for boost energy and heat recharge
                    {
                        code.operand = 0.2f;
                    }
                }

                yield return code;
            }
        }

        // Uses an unused bool field "m_one_time" in TriggerEnergy to cause it to only activate every second frame with a double energy payload from stock.
        // Shouldn't strictly be necessary but apparently the energy center causes a lot of activity simultaneously and this *should* cut that
        // in half with no gameplay side-effect. This could have been done faster (but a little less efficiently) with a prefix probably.
        public static IEnumerable<CodeInstruction> TranspileTriggerEnergyHalfRate(ILGenerator ilGen, IEnumerable<CodeInstruction> codes)
        {
            bool state = false;
            Label a = ilGen.DefineLabel();

            foreach (var code in codes)
            {
                if (!state)
                {
                    state = true; // only run once
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(TriggerEnergy), "m_one_time"));
                    yield return new CodeInstruction(OpCodes.Brtrue, a); // if true, run the original actual method
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldc_I4_1);
                    yield return new CodeInstruction(OpCodes.Stfld, AccessTools.Field(typeof(TriggerEnergy), "m_one_time"));
                    yield return new CodeInstruction(OpCodes.Ret); // if false above, this exits the method early after setting m_one_time to true
                    CodeInstruction after = new CodeInstruction(OpCodes.Ldarg_0);
                    after.labels.Add(a);
                    yield return after; // "brtrue" jumps here if m_one_time is true, sets it to false, and continues the method
                    yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                    yield return new CodeInstruction(OpCodes.Stfld, AccessTools.Field(typeof(TriggerEnergy), "m_one_time"));
                }

                if (code.opcode == OpCodes.Ldc_R4 && (float)code.operand == 15f)
                {
                    code.operand = 30f; // double the energy recharge payout since we halved the active recharge frames
                }

                yield return code;
            }
        }

        // makes the kill confirmation sound distinct if you were the one who made the kill
        public static void PlayOwnKillSound(int killer_connection_id) //, int killed_connection_id) <-- for custom suicide sound later maybe?
        {
            if (!MPSoundExt.mms_distinct_kill_sound || !GameplayManager.IsMultiplayerActive) { return; }

            if (killer_connection_id == NetworkMatch.m_my_lobby_id)
            {
                SFXCueManager.PlayRawSoundEffect2D(SoundEffect.cine_sfx_highlight_1); // played in addition to the regular kill sound if it was you who made the kill
            }
        }
    }

    /*
     * *************************************************
     * LOOPED SOUND PERFORMANCE OPTIMIZATIONS BEGIN HERE
     * *************************************************
     */

    /* I think this one is single player only? May re-enable. It was a copy of the one for AddEnergyDefault
    // Increases the loop wait time for the energy center sounds. There is a noticeable performance hit when charging.
    [HarmonyPatch(typeof(Player), "AddWeakEnergy")]
    internal class MPSoundExt_Player_AddWeakEnergy
    */

}