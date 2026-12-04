using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Automap), "Update")]
    class MPAutomap_Automap_Update
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPAutomap.TranspileUpdate(codes);
        }
    }
}
