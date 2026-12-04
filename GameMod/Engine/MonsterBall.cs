using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using GameMod.Replay;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Hooks
{
    //Increases mass/drag on Monsterball, enables collision with wind tunnels and other potentially useful layers
    [HarmonyPatch(typeof(MonsterBall), "Awake")]
    class MonsterballEnableWeaponCollision
    {
        private static void Postfix(MonsterBall __instance)
        {
            MonsterballAddon.AfterMonsterBallAwake(__instance);
        }
    }

    //On collision, play sound and balance weapons
    [HarmonyPatch(typeof(MonsterBall), "OnCollisionEnter")]
    class MonsterballPlayBounceSound
    {
        private static void Prefix(Collision collision, MonsterBall __instance)
        {
            MonsterballAddon.BeforeMonsterBallOnCollisionEnter(collision, __instance);
        }
    }

    [HarmonyPatch(typeof(MonsterBall), "Awake")]
    class Recorder_MonsterBall_Awake
    {
        static void Postfix(MonsterBall __instance)
        {
            Recorder.MonsterBallAwakePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(MonsterBall), "RpcMonsterBallExplodeFX")]
    class Recorder_RpcMonsterBallExplodeFX
    {
        static void Postfix(Vector3 pos, Quaternion rot)
        {
            Recorder.RpcMonsterBallExplodeFXPostfix(pos, rot);
        }
    }
}
