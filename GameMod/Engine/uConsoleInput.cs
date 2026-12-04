using HarmonyLib;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(uConsoleInput), "ProcessActivationInput")]
    class ConsoleEnablePatch
    {
        private static bool Prefix()
        {
            return ConsoleActivation.ProcessActivationInput();
        }

        private static void Postfix()
        {
            ConsoleActivation.RemoveToggleKeystroke();
        }
    }
}
