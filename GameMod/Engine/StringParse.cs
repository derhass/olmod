using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(StringParse), "IsNiceWord")]
    class ReallyIsNiceWord
    {
        static bool Prefix(string s, ref bool __result)
        {
            return Core.NiceWords.AcceptExtraWords(s, ref __result);
        }
    }

    [HarmonyPatch(typeof(StringParse), "ProfanityFilter")]
    class DisableProfanityFilter_StringParse_ProfanityFilter
    {
        static bool Prefix(string s, ref string __result)
        {
            return DisableProfanityFilter.SkipProfanityFilter(s, ref __result);
        }
    }
}
