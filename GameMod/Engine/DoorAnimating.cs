using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(DoorAnimating), "Start")]
    class CustomDoorAutomap
    {
        private static void Postfix(DoorAnimating __instance, bool ___m_security_door)
        {
            CustomDoors.CustomDoorAutomapPostfix(__instance, ___m_security_door);
        }
    }

    [HarmonyPatch(typeof(DoorAnimating), "Start")]
    internal class MPTouchDoors
    {
        private static void Postfix(GameObject __instance, GameObject ___m_player_trigger)
        {
            MPDoors.OnDoorStart(__instance, ___m_player_trigger);
        }
    }
}
