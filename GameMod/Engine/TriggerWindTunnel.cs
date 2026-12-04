using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    //boost ball while it's in wind tunnel
    [HarmonyPatch(typeof(TriggerWindTunnel), "OnTriggerStay")]
    internal class MonsterballWind
    {
        private static void Prefix(Collider other, TriggerWindTunnel __instance)
        {
            MonsterballAddon.BeforeTriggerWindTunnelOnTriggerStay(other, __instance);
        }
    }

    [HarmonyPatch(typeof(TriggerWindTunnel), "Start")]
    class MatchModeRace_TriggerWindTunnel_Start
    {
        static void Postfix(TriggerWindTunnel __instance)
        {
            Race.AfterTriggerWindTunnelStart(__instance);
        }
    }

    [HarmonyPatch(typeof(TriggerWindTunnel), "OnTriggerStay")]
    class MatchModeRace_TriggerWindTunnel_OnTriggerStay
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return Race.TranspileTriggerWindTunnelOnTriggerStay(codes);
        }
    }
}
