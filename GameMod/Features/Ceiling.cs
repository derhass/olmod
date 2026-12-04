using HarmonyLib;
using UnityEngine;

// by terminal
namespace GameMod
{
    internal static class MPCeiling
    {
        // Prevent items from escaping through invisible ceilings on non-monsterball maps.
        internal static void OnStartPlaying()
        {
            var isMonsterball = NetworkMatch.GetMode() == MatchMode.MONSTERBALL;
            Physics.IgnoreLayerCollision(31, (int)Overload.UnityObjectLayers.ITEMS, isMonsterball); 
            Physics.IgnoreLayerCollision(31, (int)Overload.UnityObjectLayers.ITEM_LEVEL, isMonsterball);
        }
    }
}
