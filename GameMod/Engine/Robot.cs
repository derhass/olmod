using GameMod.Replay;
using HarmonyLib;
using Overload;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Robot), "ExplodeNow")]
    public class Robot_ExplodeNow_Boss2B
    {
        static void Postfix(Robot __instance)
        {
            Boss2B.TriggerLockdownExit(__instance);
        }
    }

    [HarmonyPatch(typeof(Robot), "StartExploding")]
    class Recorder_Robot_StartExploding
    {
        static void Prefix(Robot __instance)
        {
            Recorder.RobotStartExplodingPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Robot), "ExplodeNow")]
    class Recorder_Robot_ExplodeNow
    {
        static void Prefix(Robot __instance)
        {
            Recorder.RobotExplodeNowPrefix(__instance);
        }
    }
}
