using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch]
    class MPInternetAllowSimpleHostname {
        public static MethodBase TargetMethod()
        {
            return MPInternet.FindInternetMatchPasswordAddress();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPInternet.TranspileFindPasswordAddress(codes);
        }
    }
}
