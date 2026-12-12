using System.Collections.Generic;
using System.Collections;
using System.Linq;
using GameMod.Bots;
using GameMod.Logging;
using GameMod.ModsHandler;
using GameMod.Replay;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;
using GameMod.Perf;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(GameManager), "ScanForLevels")]
    class GameManager_ScanForLevels
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return LevelScanLog.ReplaceLogging(instructions);
        }

        static void Prefix()
        {
            LevelScanLog.BeginFolder();
        }

        static void Postfix(string folder_path)
        {
            LevelScanLog.ReportFolder(folder_path);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class GameManager_Update
    {
        static void Prefix()
        {
            FrameIntervals.MarkUpdate();
        }

        static void Postfix()
        {
            RenderExperiments.Tick();
            FramePacer.StartOnce();
        }
    }

    [HarmonyPatch(typeof(GameManager), "UpdateTargetFramerate")]
    class GameManager_UpdateTargetFramerate
    {
        static bool Prefix()
        {
            FramePacer.ApplyTargetFramerate();
            return false;
        }
    }

    [HarmonyPatch(typeof(GameManager), "LateUpdate")]
    class GameManager_LateUpdate
    {
        static void Postfix()
        {
            RearView.FlushImageLayer();
            ImpactMarks.Draw();
            MapBake.Tick();
            Hosting.Tick();
            MapView.Draw();
            ShipParticleCull.Tick();
            MenuDriver.Tick();
        }
    }

    [HarmonyPatch(typeof(GameManager), "FixedUpdate")]
    class MPErrorSmoothingFix_UpdateCycle
    {
        static void Prefix()
        {
            MPErrorSmoothingFix.BeforeFixedUpdate();
        }

        static void Postfix()
        {
            MPErrorSmoothingFix.AfterFixedUpdate();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPErrorSmoothingFix_FixedUpdateCycle
    {
        static void Prefix()
        {
            MPErrorSmoothingFix.BeforeUpdate();
        }
    }

    [HarmonyPatch(typeof(GameManager), "FixCurrentDateFormat")]
    class DisableTimeCheat
    {
        static void Prefix()
        {
            TimeCheatDetector.DisableDetector();
        }
    }

    [HarmonyPatch(typeof(GameManager), "SetupDedicatedServer")]
    class FastLoadTexResLow
    {
        private static bool Prepare()
        {
            return FastLoad.IsTexResLowEnabled();
        }

        private static void Prefix()
        {
            FastLoad.LowerTextureLimit();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class GpuPerf_GameManager_Update
    {
        static void Postfix()
        {
            GpuPerf.OnGameManagerUpdate();
        }
    }

    [HarmonyPatch(typeof(GameManager), "MaybeEnableDeveloperMode")]
    class BatchInitSteps
    {
        static void Prefix(IEnumerator<float> ___m_initialization_enumerator, ref float ___m_initialization_progress)
        {
            FastStartup.RunInitStepsBatched(___m_initialization_enumerator, ref ___m_initialization_progress);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Start")]
    class ConsolePatch
    {
        static void Postfix(GameManager __instance)
        {
            Console.CreateConsole(__instance);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Start")]
    public static class FrameQueueControl_GameManager_Start
    {
        public static void Postfix()
        {
            FrameQueueControl.RegisterCommand();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPRemove10FPSFloor
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return Core.MPGameTimeFloor.TranspileGameManagerUpdate(instructions);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class Hotkeys_GameManager_Update
    {
        static void Postfix()
        {
            Hotkeys.DispatchPressedHotkeys();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Start")]
    class Hotkeys_GameManager_Start
    {
        static void Postfix()
        {
            Hotkeys.RegisterCommands();
        }
    }

    [HarmonyPatch(typeof(GameManager), "AnalyticsCustomEvent")]
    class LogAnalytics
    {
        private static void Prefix(string customEventName, IDictionary<string, object> eventData)
        {
            MatchmakerLog.LogAnalyticsEvent(customEventName, eventData);
        }
    }

    [HarmonyPatch(typeof(GameManager), "SetupDedicatedServer")]
    class ServerCleanup_GameManager_SetupDedicatedServer {
        static void Postfix() {
            ServerCleanup.PauseAudioListener();
        }
    }

    [HarmonyPatch(typeof(GameManager), "InitializeMissionList")]
    class AddOnLevelSort
    {
        static void Postfix(GameManager __instance)
        {
            GameMod.AddOnLevelSort.ScanAndSortLevels(__instance);
        }
    }

    [HarmonyPatch(typeof(GameManager), "FixedUpdate")]
    class TelemetryMod_GameManager_FixedUpdate
    {
        private static void Postfix()
        {
            TelemetryMod.GameManagerFixedUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Awake")]
    class AudioBuffer_GameManager_Awake
    {
        static void Prefix()
        {
            AudioBuffer.ApplyStoredSize();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Awake")]
    class MPAudioTaunts_GameManager_Awake
    {
        static void Postfix()
        {
            MPAudioTaunts.AClient.GameManagerAwakePostfix();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPAudioTaunts.AClient.GameManagerAwakeTranspiler(codes);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Awake")]
    class MPDestructibleMissiles_GameManager_Awake
    {
        static void Postfix()
        {
            MPDestructibleMissiles.ApplyServerOverrides();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPAudioTaunts_AsyncImport_GameManager_Update
    {
        static void Postfix()
        {
            MPAudioTaunts.AClient.AsyncImportGameManagerUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPAudioTaunts_GameManager_Update
    {
        public static void Postfix()
        {
            MPAudioTaunts.AClient.GameManagerUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Start")]
    class CommandsAndInitialisationPatch
    {
        private static void Postfix(GameManager __instance)
        {
            MPAutoSelection.CommandsAndInitialisationPatchPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class ProcessDelayedSwap
    {
        public static void Postfix()
        {
            MPAutoSelection.ProcessDelayedSwapPostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPDestructibleMissiles_GameManager_Update
    {
        static void Postfix()
        {
            MPDestructibleMissiles.ProcessPending();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class MPInstareap_GameManager_Update
    {
        static void Prefix()
        {
            MPInstareap.GameManagerUpdatePrefix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Start")]
    class Catalog_GameManager_Start
    {
        private static void Postfix()
        {
            Catalog.GameManagerStartPostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class Benchmark_GameManager_Update
    {
        static void Postfix()
        {
            Benchmark.GameManagerUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "OpenPauseMenu")]
    class Benchmark_OpenPauseMenu
    {
        static bool Prefix()
        {
            return Benchmark.OpenPauseMenuPrefix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "Update")]
    class Playback_GameManager_Update
    {
        static void Postfix()
        {
            Playback.GameManagerUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(GameManager), "OpenPauseMenu")]
    class Hud_OpenPauseMenu
    {
        static bool Prefix()
        {
            return Hud.OpenPauseMenuPrefix();
        }
    }
}
