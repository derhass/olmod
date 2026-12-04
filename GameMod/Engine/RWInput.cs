using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(RWInput), "GetName")]
    class Controllers_Overwrite_RWInput_GetName
    {
        private static bool Prefix(RWInput __instance, ref string __result)
        {
            return Controllers.GetNameChecked(__instance, ref __result);
        }
    }
}
