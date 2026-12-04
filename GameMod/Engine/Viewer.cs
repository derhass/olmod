using System.Collections.Generic;
using GameMod.Logging;
using HarmonyLib;
using Overload;
using GameMod.Logging;
using GameMod.Perf;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Viewer), "AdjustFOV")]
    class Viewer_AdjustFOV
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return EngineLogNoise.ReplaceFovLogging(instructions);
        }
    }

    [HarmonyPatch(typeof(Viewer), "Awake")]
    class IdleFxSkip_Viewer_Awake
    {
        static void Postfix(Viewer __instance)
        {
            IdleFxSkip.RegisterViewerCamera(__instance);
        }
    }

    [HarmonyPatch(typeof(Viewer), "UpdateCameraBlurs")]
    class MPDamageEffects_Viewer_UpdateCameraBlurs
    {
        static void Postfix(DrunkBlur ___m_drunk_blur)
        {
            MPDamageEffects.ScaleDrunkBlur(___m_drunk_blur);
        }
    }

    [HarmonyPatch(typeof(Viewer), "SetCameraGraphicsSettings")]
    class Viewer_SetCameraGraphicsSettings
    {
        static void Postfix(Viewer __instance)
        {
            RenderExperiments.KeepBloomOff(__instance);
        }
    }
}
