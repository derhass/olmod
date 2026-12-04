using System.Collections.Generic;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(TriggerWarper), "TeleportObject")]
    class TriggerWarper_RotationFix
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
        {
            return WarperOrientation.TranspileTeleportObject(code);
        }
    }
}
