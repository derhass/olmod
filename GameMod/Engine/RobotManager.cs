using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(RobotManager), "DoorInRelevantSegment")]
    internal class MPDoorVisible
    {
        private static void Postfix(DoorBase door, ref bool __result)
        {
            MPDoors.OnDoorInRelevantSegment(door, ref __result);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ActivateRobot")]
    class RobotActivatePatch
    {
        static void Prefix(ref bool force_active)
        {
            MPObserver.OnActivateRobot(ref force_active);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "Update")]
    class MPObserverChunks
    {
        static bool Prefix()
        {
            return MPObserver.OnRobotManagerUpdate();
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ReadMultiplayerModeFile")]
    public class MPPrimaries_RobotManager_ReadMultiplayerModeFile
    {
        public static void Prefix()
        {
            MPPrimaries.OnReadMultiplayerModeFile();
        }
    }

    [HarmonyPatch(typeof(RobotManager), "TriggerInRelevantSegment")]
    internal class MPTriggerVisible
    {
        private static void Postfix(ref bool __result)
        {
            MPTriggers.OnTriggerInRelevantSegment(ref __result);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "DoReadMultiplayerModeFile")]
    class MPCustomModeFileRead
    {
        private static void Prefix()
        {
            MPCustomModeFile.BeforeDoReadMultiplayerModeFile();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPCustomModeFile.TranspileDoReadMultiplayerModeFile(codes);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ParseTagMultiplayer")]
    class MPCustomLevelInfoSkipInfoTags
    {
        private static bool Prefix(string[] words)
        {
            return MPCustomModeFile.BeforeParseTagMultiplayer(words);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ParseTagMultiplayer")]
    public class MPPrimaries_RobotManager_ParseTagMultiplayer
    {
        public static void Prefix(string[] words)
        {
            MPPrimaries.OnParseTagMultiplayer(words);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ClearMultiplayerModeLists")]
    class MPTags_RobotManager_ClearMultiplayerModeLists
    {
        static void Postfix()
        {
            MPTags.AfterClearMultiplayerModeLists();
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ParseTagMultiplayer")]
    class MPTags_RobotManager_ParseTagMultiplayer
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPTags.TranspileParseTagMultiplayer(instructions);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "Initialize")]
    class FastLoadNoRobot
    {
        private static bool Prepare()
        {
            return FastLoad.IsNoRobotEnabled();
        }

        private static bool Prefix(ref IEnumerable<float> __result, ref GameObject[] ___m_enemy_prefab)
        {
            return FastLoad.StubRobots(ref __result, ref ___m_enemy_prefab);
        }
    }

    [HarmonyPatch(typeof(RobotManager), "ReadPresetData")]
    class ReadRobotPresetDataPatch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PresetData.TranspileReadRobotPresetData(instructions);
        }
    }
}
