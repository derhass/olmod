using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    // CTF flag objects somehow end up in SP save games,
    // explicitly skip them when saving a game.
    [HarmonyPatch]
    class CTFPreventFlagObjectsInSave
    {
        static MethodInfo TargetMethod()
        {
            return CTF.FindSerializeObjectsItemFilter();
        }

        static IEnumerable<CodeInstruction> Transpiler(ILGenerator ilGen, IEnumerable<CodeInstruction> codes)
        {
            return CTF.TranspileSerializeObjectsItemFilter(ilGen, codes);
        }
    }
}
