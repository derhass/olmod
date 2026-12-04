using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Text;
using UnityEngine;

namespace GameMod
{
    // If a cloaking device expires during the exit cutscene,
    // cockpit visibility (which is also used to show the ship in cutscenes)
    // reverts to the profile setting even though we want it forced on.
    public static class ExitCutscene
    {
        internal static bool ForceCockpitVisible(ref bool __result)
        {
            if (Overload.GameplayManager.m_gameplay_state == Overload.GameplayState.EXIT)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }
}