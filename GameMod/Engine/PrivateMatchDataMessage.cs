using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(PrivateMatchDataMessage), "DeserializePacked")]
    class MPMaxPlayerPMD
    {
        static void Postfix(PrivateMatchDataMessage __result)
        {
            MPMaxPlayer.AfterDeserializePacked(__result);
        }
    }
}
