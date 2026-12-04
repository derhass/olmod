using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(TriggerBase), "OnTrigger")]
    public class MatchModeRace_TriggerBase_OnTrigger
    {
        static bool Prefix(TriggerBase __instance, Collider other, ref bool ___m_has_triggered, ref Single ___m_repeat_timer)
        {
            return Race.BeforeTriggerBaseOnTrigger(__instance, other, ref ___m_has_triggered, ref ___m_repeat_timer);
        }
    }
}
