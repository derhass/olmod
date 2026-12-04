using HarmonyLib;
using Overload;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

// contributed by terminal
namespace GameMod
{
    internal static class MPUnlockAll
    {
        // Tricks the modifiers menu into checking if user's XP is greater than 0
        internal static void OnGetModifierMinXP(ref int __result)
        {
            __result = 0;
        }
    }
}
