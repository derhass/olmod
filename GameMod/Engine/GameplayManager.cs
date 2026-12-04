using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System;
using GameMod.Bots;
using GameMod.Replay;
using GameMod.VersionHandling;
using HarmonyLib;
using GameMod.Perf;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class MPAutomap_GameplayManager_StartLevel
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPAutomap.TranspileStartLevel(codes);
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "CreateNewGame")]
    class MPObserverReset
    {
        static void Prefix()
        {
            MPObserver.OnCreateNewGame();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class MatchModeRace_GameplayManager_StartLevel
    {
        static void Prefix()
        {
            Race.BeforeGameplayManagerStartLevel();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "Update")]
    class MatchModeRace_GameplayManager_Update
    {
        static void Postfix()
        {
            Race.AfterGameplayManagerUpdate();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "DoneLevel")]
    internal class DisableTimeCheat_GameplayManager_DoneLevel
    {
        private static void Postfix()
        {
            TimeCheatDetector.SaveChallengeScore();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "OnSceneLoaded")]
    class LevelError_GameplayManager_OnSceneLoaded
    {
        static bool Prefix()
        {
            return LevelError.KillMatchOnLoadError();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class GfxQuality_StartLevel
    {
        static void Postfix() { GfxQualitySettings.ApplyQualitySettings(); }
    }

    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class GpuPerf_GameplayManager_StartLevel
    {
        static void Postfix()
        {
            DeferredReflections.Apply();
        }
    }

    // resets the projectile list between rounds
    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class MPTeams_GameplayManager_StartLevel
    {
        static void Postfix()
        {
            MPTeams.AfterGameplayManagerStartLevel();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class MPTweaksStartLevel
    {
        private static void Postfix()
        {
            MPTweaks.AfterStartLevel();
        }
    }

    // Start every level without the previous level's impact marks
    [HarmonyPatch(typeof(GameplayManager), "StartLevel")]
    class GameplayManager_StartLevel
    {
        static void Postfix()
        {
            ImpactMarks.Clear();
            LevelCapture.OnLevelStart();
            ParticleLifetime.Forget();
            RemoteThunderboltLight.Forget();
            System.GC.Collect();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "OnSceneLoaded")]
    class PresetData_GameplayManager_OnSceneLoaded
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return PresetData.TranspileOnSceneLoaded(codes);
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "DoneLevel")]
    internal class MPSoundOcclusion_GameplayManager_DoneLevel
    {
        static void Postfix()
        {
            MPSoundOcclusion.ResetFilters();
        }
    }

    // Drop impact marks when a level ends, so none wait in the queue for the next one
    [HarmonyPatch(typeof(GameplayManager), "DoneLevel")]
    class GameplayManager_DoneLevel
    {
        static void Postfix()
        {
            ImpactMarks.Clear();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "LoadLevel")]
    class MPPlayerDistinction_GameplayManager_LoadLevel
    {
        public static void Postfix()
        {
            MPColoredPlayerNames.ResetColorLookup();
        }
    }

    [HarmonyPatch(typeof(Overload.GameplayManager), "ChangeGameplayState")]
    class RearViewGPStatePatch
    {
        static void Prefix(GameplayState new_state)
        {
            RearView.RearViewGPStatePatchPrefix(new_state);
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "Initialize")]
    class SelfUpdate_GameplayManager_Initialize
    {
        static void Postfix()
        {
            SelfUpdate.GameplayManagerInitializePostfix();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "DoneLevel")]
    class Playback_DoneLevel
    {
        static void Prefix()
        {
            Playback.DoneLevelPrefix();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "CreateRestartGame")]
    class Playback_CreateRestartGame
    {
        static bool Prefix()
        {
            return Playback.CreateRestartGamePrefix();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "OpenAutomap")]
    class Playback_OpenAutomap
    {
        static bool Prefix()
        {
            return Playback.OpenAutomapPrefix();
        }
    }

    [HarmonyPatch(typeof(GameplayManager), "DoneLevel")]
    class Recorder_GameplayManager_DoneLevel
    {
        static void Prefix()
        {
            Recorder.GameplayManagerDoneLevelPrefix();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(GameplayManager), "CreateNewGame")]
    class Session_CreateNewGame
    {
        static void Prefix()
        {
            Session.CreateNewGamePrefix();
        }
    }
}
