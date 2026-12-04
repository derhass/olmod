using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(PlayerSnapshotToClientMessage), "Deserialize")]
    class MPMaxPlayerSnapshotMsg
    {
        static void Prefix(PlayerSnapshotToClientMessage __instance)
        {
            MPMaxPlayer.BeforeDeserialize(__instance);
        }
    }
}
