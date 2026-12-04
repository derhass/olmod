using HarmonyLib;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(ProFlareBatch), "CreateMat")]
    class Shaders_CreateMat
    {
        public static bool Prefix(ProFlareBatch __instance)
        {
            return Shaders.CreateFlareMaterial(__instance);
        }
    }

    [HarmonyPatch(typeof(ProFlareBatch), "Reset")]
    class Shaders_Reset
    {
        public static bool Prefix(ProFlareBatch __instance)
        {
            return Shaders.ResetFlareBatch(__instance);
        }
    }

    [HarmonyPatch(typeof(ProFlareBatch), "LateUpdate")]
    class ServerCleanup_ProFlareBatch_LateUpdate
    {
        static bool Prepare()
        {
            return ServerCleanup.SkipVisuals;
        }

        static bool Prefix()
        {
            return ServerCleanup.DrawsVisuals();
        }
    }
}
