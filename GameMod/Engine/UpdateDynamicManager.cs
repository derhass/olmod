using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(UpdateDynamicManager), "AddItem")]
    public class UpdateDynamicManager_AddItem
    {
        static bool Prefix(Item item)
        {
            return MPItemSpawns.OnAddItem(item);
        }
    }
}
