using System.Collections.Generic;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(UserLevelLoader), "Awake")]
    class LevelError_UserLevelLoader_Awake
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return LevelError.TranspileUserLevelLoaderAwake(codes);
        }
    }
}
