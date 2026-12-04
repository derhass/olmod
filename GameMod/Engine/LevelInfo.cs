using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(LevelInfo), "CheckReloadStory")]
    class MPCustomLevelInfoCheck
    {
        private static bool Prefix(LevelInfo __instance, ref string ___m_loaded_language)
        {
            return MPCustomModeFile.BeforeCheckReloadStory(__instance, ref ___m_loaded_language);
        }
    }

    // also scan multi_mode for desc / music tags
    [HarmonyPatch(typeof(LevelInfo), "ReadChallengeModeText")]
    class MPCustomLevelInfoRead
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPCustomModeFile.TranspileReadChallengeModeText(codes);
        }
    }

    [HarmonyPatch(typeof(LevelInfo), "GetAddOnLevelIdStringHash")]
    class MPDownloadLevelZipHash
    {
        private static bool Prefix(LevelInfo __instance, ref string ___m_cachedIdStringHash, ref string __result)
        {
            return MPDownloadLevel.ReadZipHash(__instance, ref ___m_cachedIdStringHash, ref __result);
        }
    }
}
