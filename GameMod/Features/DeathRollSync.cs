using HarmonyLib;
using Overload;

namespace GameMod
{
    static class MPDeathRollSync
    {
        internal static void BeforeFixedUpdatePreDying(PlayerShip __instance)
        {
            if (GameplayManager.IsMultiplayerActive && __instance.c_mesh_collider_trans != null && __instance.c_transform != null)
            {
                __instance.c_mesh_collider_trans.localPosition = __instance.c_transform.localPosition;
                __instance.c_mesh_collider_trans.localRotation = __instance.c_transform.localRotation; // this matters somewhat with mesh colliders
            }       
        }
    }
}
