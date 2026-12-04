using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(TriggerEnergy), "OnTriggerStay")]
    internal class MPSoundExt_TriggerEnergy_OnTriggerStay
    {
        public static IEnumerable<CodeInstruction> Transpiler(ILGenerator ilGen, IEnumerable<CodeInstruction> codes)
        {
            return MPSoundExt.TranspileTriggerEnergyHalfRate(ilGen, codes);
        }
    }
}
