using System;
using HarmonyLib;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Debug), "LogError", new Type[] { typeof(object) }

)]
    class RemoveTobiiErrors
    {
        static bool Prefix(object message)
        {
            return Core.TobiiErrors.AllowLogError(message);
        }
    }
}
