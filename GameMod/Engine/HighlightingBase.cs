using HarmonyLib;
using HighlightingSystem;
using UnityEngine.Rendering;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(HighlightingBase), "OnPreRender")]
    class IdleFxSkip_HighlightingBase_OnPreRender
    {
        static bool Prefix(HighlightingBase __instance,
            CommandBuffer ___renderBuffer, RenderTexture ___highlightingBuffer)
        {
            return IdleFxSkip.SkipIdleHighlighting(__instance, ___renderBuffer, ___highlightingBuffer);
        }
    }
}
