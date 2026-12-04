using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod
{
    class MPPickupCheck
    {
        public static bool PickupCheck = true;

        internal static bool ForceItemReachable(ref bool __result)
        {
            //Debug.Log("ItemIsReachable " + (Overload.NetworkManager.IsServer() ? "server" : "conn " + NetworkMatch.m_my_lobby_id) + " PickupCheck=" + MPPickupCheck.PickupCheck);
            if (GameplayManager.IsMultiplayerActive && !MPPickupCheck.PickupCheck)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}
