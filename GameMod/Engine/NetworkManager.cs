using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Overload.NetworkManager), "RemovePlayer")]
    class MPObserverNetworkManagerRemovePlayer
    {
        static void Prefix(Player player)
        {
            MPObserver.OnRemovePlayer(player);
        }
    }

    [HarmonyPatch(typeof(Overload.NetworkManager), "LoadScene")]
    class MPTweaksLoadScene
    {
        private static void Postfix()
        {
            MPTweaks.AfterLoadScene();
        }
    }

    //disable various monsterball-layer collisions we enabled at the start of the match
    [HarmonyPatch(typeof(Overload.NetworkManager), "OnSceneUnloaded")]
    class MonsterballDisableWeaponCollision
    {
        private static void Postfix()
        {
            MonsterballAddon.AfterNetworkManagerOnSceneUnloaded();
        }
    }

    [HarmonyPatch(typeof(Overload.NetworkManager), "AddPlayer")]
    class NetworkManager_AddPlayer
    {
        static void Postfix(Player player)
        {
            Race.AfterNetworkManagerAddPlayer(player);
        }
    }

    [HarmonyPatch(typeof(Overload.NetworkManager), "RemovePlayer")]
    class NetworkManager_RemovePlayer
    {
        static void Postfix(Player player)
        {
            Race.AfterNetworkManagerRemovePlayer(player);
        }
    }

    [HarmonyPatch(typeof(Overload.NetworkManager), "LoadScene")]
    class MPDownloadLoadScene
    {
        static bool Prefix(string name)
        {
            return MPDownloadLevel.DelaySceneLoad(name);
        }
    }
}
