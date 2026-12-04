using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(RUtility), "CanObjectOpenDoor")]
    internal class MPShootDoors
    {
        private static void Postfix(GameObject go, ref bool __result)
        {
            MPDoors.OnCanObjectOpenDoor(go, ref __result);
        }
    }
}
