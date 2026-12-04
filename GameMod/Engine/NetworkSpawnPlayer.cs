using System.Collections.Generic;
using System.IO;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(NetworkSpawnPlayer), "Init")]
    static class MPShips_NetworkSpawnPlayer_Init
    {
        public static void Postfix()
        {
            MPShips.OnNetworkSpawnPlayerInit();
        }
    }

    [HarmonyPatch(typeof(NetworkSpawnPlayer), "SetMultiplayerLoadout")]
    class MatchModeRace_Player_SetMultiplayerLoadout
    {
        static void Prefix()
        {
            Race.BeforeSetMultiplayerLoadout();
        }
    }

    [HarmonyPatch(typeof(NetworkSpawnPlayer), "Respawn")]
    class NetworkSpawnPlayer_Respawn
    {
        static bool Prefix(PlayerShip player_ship)
        {
            return Race.BeforeNetworkSpawnPlayerRespawn(player_ship);
        }
    }

    [HarmonyPatch(typeof(NetworkSpawnPlayer), "StartSpawnInvul")]
    class MPInstareap_NetworkSpawnPlayer_StartSpawnInvul
    {
        static bool Prefix(Player player)
        {
            return MPInstareap.NetworkSpawnPlayerStartSpawnInvulPrefix(player);
        }
    }
}
