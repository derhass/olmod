using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System;
using HarmonyLib;
using Newtonsoft.Json;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(LevelData), "Awake")]
    public static class MPSpawnExtension_LevelData_Awake
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSpawnExtension.TranspileLevelDataAwake(codes);
        }
    }
}
