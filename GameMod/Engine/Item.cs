using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using GameMod.Overrides;
using GameMod.Replay;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Item), "MaybeDespawnPowerup")]
    public class MPClassic_Item_MaybeDespawnPowerup
    {
        public static bool Prefix(Item __instance, ref float __result)
        {
            return MPClassic.OnMaybeDespawnPowerup(__instance, ref __result);
        }
    }

    // pickup of flag item
    [HarmonyPatch(typeof(Item), "OnTriggerEnter")]
    class CTFOnTriggerEnter
    {
        static bool Prefix(Item __instance, Collider other)
        {
            return CTF.BeforeItemOnTriggerEnter(__instance, other);
        }
    }

    [HarmonyPatch(typeof(Item), "OnTriggerEnter")]
    public class MatchModeRace_Item_OnTriggerEnter
    {
        static bool Prefix(ref Collider other, ref Item __instance, ref bool ___m_fake_picked_up)
        {
            return Race.BeforeItemOnTriggerEnter(ref other, ref __instance, ref ___m_fake_picked_up);
        }
    }

    [HarmonyPatch(typeof(Item), "MaybeDespawnPowerup")]
    class MatchModeRace_Item_MaybeDespawnPowerup
    {
        static void Postfix(ref float __result)
        {
            Race.AfterMaybeDespawnPowerup(ref __result);
        }
    }

    [HarmonyPatch(typeof(Item), "OnTriggerEnter")]
    class MPNoDupes_OnTriggerEnter
    {
        public static bool Prefix(Item __instance)
        {
            return MPNoDupes.IsItemStillAvailable(__instance);
        }
    }

    [HarmonyPatch(typeof(Item), "OnTriggerEnter")]
    class MPSpew_Item_OnTriggerEnter
    {
        static bool Prefix(Item __instance, Collider other)
        {
            return MPSpew.OnItemTriggerEnter(__instance, other);
        }
    }

    [HarmonyPatch(typeof(Item), "OnTriggerEnter")]
    class Item_OnTriggerEnter_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Item __instance, Collider other)
        {
            ItemOverride.OnTriggerEnter(__instance, other);
            return false;
        }
    }

    // Allow picking up items in MP when item is adjacent to an inverted segment. Items also no longer get stuck inside grates. by Terminal
    [HarmonyPatch(typeof(Item), "ItemIsReachable")]
    internal class MPItemInvertedSegment
    {
        private static bool Prefix(ref bool __result)
        {
            return MPPickupCheck.ForceItemReachable(ref __result);
        }
    }

    [HarmonyPatch(typeof(Item), "PlayItemPickupFX")]
    class TelemetryMod_Item_PlayItemPickupFX
    {
        private static void Postfix(Player player)
        {
            TelemetryMod.ItemPlayItemPickupFXPostfix(player);
        }
    }

    [HarmonyPatch(typeof(Item), "Spew")]
    class MPInstareap_Item_Spew
    {
        static bool Prefix()
        {
            return MPInstareap.ItemSpewPrefix();
        }
    }

    [HarmonyPatch(typeof(Item), "Awake")]
    class Recorder_Item_Awake
    {
        static void Postfix(Item __instance)
        {
            Recorder.ItemAwakePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Item), "MaybeMakeSuper")]
    class Recorder_MaybeMakeSuper
    {
        static void Postfix(Item __instance)
        {
            Recorder.MaybeMakeSuperPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Item), "OnDestroy")]
    class Recorder_Item_OnDestroy
    {
        static void Prefix(Item __instance)
        {
            Recorder.ItemOnDestroyPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Item), "PlayItemPickupFX")]
    class Recorder_Item_PlayItemPickupFX
    {
        static void Postfix(Item __instance, Player player)
        {
            Recorder.ItemPlayItemPickupFXPostfix(__instance, player);
        }
    }
}
