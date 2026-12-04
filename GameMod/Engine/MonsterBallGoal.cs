using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(MonsterBallGoal), "OnTriggerEnter")]
    internal class MonsterballAwardGoal
    {
        private static void Prefix(Collider other, MonsterBallGoal __instance)
        {
            MonsterballAddon.BeforeMonsterBallGoalOnTriggerEnter(other, __instance);
        }
    }
}
