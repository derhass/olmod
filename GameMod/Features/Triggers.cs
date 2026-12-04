using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod
{
    internal static class MPTriggers
    {
        //Prevent RobotManager from removing triggers in multiplayer
        internal static void OnTriggerInRelevantSegment(ref bool __result)
        {
            if (GameplayManager.IsMultiplayerActive)
            {
                __result = true;
            }
        }
    }
}
