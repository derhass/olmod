using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(PingsMessage), MethodType.Constructor)]
    class MPMaxPings
    {
        static bool Prefix(PingsMessage __instance)
        {
            return MPMaxPlayer.BeforePingsMessageConstructor(__instance);
        }
    }
}
