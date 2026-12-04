using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(NetworkSpawnItem), "RegisterSpawnHandlers")]
    class CTFRegisterSpawnHandlers
    {
        private static void Postfix()
        {
            CTF.AfterRegisterSpawnHandlers();
        }
    }
}
