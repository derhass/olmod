using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection;
using System;
using GameMod.ModsHandler;
using GameMod.Overrides;
using GameMod.Replay;
using GameMod.VersionHandling;
using HarmonyLib;
using Overload;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(MenuManager), "BuildPrivateMatchData")]
    class MPClassic_MenuManager_BuildPrivateMatchData
    {
        static void Postfix(PrivateMatchDataMessage __result)
        {
            MPClassic.OnBuildPrivateMatchData(__result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GetMpTeamName")]
    static class MPTeamsNameMenu
    {
        static bool Prefix(MpTeam team, ref string __result)
        {
            return MPTeams.BeforeGetMpTeamName(team, ref __result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpPreMatchMenuUpdate")]
    class MPTeamsSwitch
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPTeams.TranspileMpPreMatchMenuUpdate(instructions);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GetMMSGameMode")]
    class CTFGetMMSGameMode
    {
        private static bool Prefix(ref string __result)
        {
            return CTF.BeforeGetMMSGameMode(ref __result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GetMMSGameMode")]
    class MPModPrivateData_MenuManager_GetMMSGameMode
    {
        static bool Prefix(ref string __result)
        {
            return MPModPrivateData.BeforeGetMMSGameMode(ref __result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GraphicsOptionsUpdate")]
    class FrameLimiter_GraphicsOptionsUpdate
    {
        public static void Postfix()
        {
            FramerateLimiter.UpdateSelectedFrameLimiterSlider();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GetVSyncSetting")]
    class VSync_MenuManager_GetVSyncSetting
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return VSync.TranspileGetVSyncSetting(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GraphicsOptionsUpdate")]
    class VSync_MenuManager_GraphicsOptionsUpdate
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return VSync.TranspileGraphicsOptionsUpdate(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ApplyAllGraphicsSettings")]
    class GfxQuality_ApplyAllGraphicsSettings
    {
        static void Postfix() { GfxQualitySettings.ApplyQualitySettings(); }
    }

    [HarmonyPatch(typeof(MenuManager), "SetTextureLevel")]
    class RememberTextureLimit
    {
        static void Postfix()
        {
            FastStartup.SaveTextureLimit();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ApplyPreferences")]
    class CustomColorPatch
    {
        private static void Postfix()
        {
            Console.ApplyCustomUIColor();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "BuildPrivateMatchData")]
    class MPSetupBuildPMD
    {
        static void Postfix(PrivateMatchDataMessage __result)
        {
            MPSetup.BuildMatchOLModData(__result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "InitMpPrivateMatch")]
    class MPSetupMenuInit
    {
        public static void Postfix()
        {
            MPSetup.ResetMenuSettings();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "SetPreferencesDefaults")]
    class MPSetupMenuDefault
    {
        static void Postfix()
        {
            MPSetup.SetMenuDefaults();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "SavePreferences")]
    class MPSetupSave
    {
        private static void Prefix(string filename)
        {
            MPSetup.SavePrefs(filename);
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSetup.TranspileSavePreferences(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MainMenuUpdate")]
    class MenuMusic_MenuManager_MainMenuUpdate
    {
        static void Postfix()
        {
            MenuMusic.SkipOnSelect();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ControlsOptionsUpdate")]
    class MenuManager_ControlsOptionsUpdate_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix()
        {
            MenuManagerOverride.ControlsOptionsUpdate();
            return false;
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ControlsOptionsUpdate")]
    class JoystickCurveEditor_MenuManager_ControlsOptionsUpdate
    {
        static void Postfix()
        {
            JoystickCurveEditor.OpenEditorOnSelect();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class JoystickCurveEditor_MenuManager_Update
    {
        private static void Postfix(ref float ___m_menu_state_timer)
        {
            JoystickCurveEditor.UpdateEditorMenu(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpOptionsUpdate")]
    class Menus_MenuManager_MpOptionsUpdate
    {
        static bool Prefix(ref float ___m_menu_state_timer)
        {
            return global::GameMod.Menus_MenuManager_MpOptionsUpdate.MpOptionsUpdate(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "SoundOptionsUpdate")]
    class Menus_MenuManager_SoundOptionsUpdate
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.Menus_MenuManager_SoundOptionsUpdate.TranspileSoundOptionsUpdate(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "SelectNextResolution")]
    class FixSelectNextResolution {
        static bool Prefix() {
            return Menus.SelectNextResolution();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "PausedUpdate")]
    class Menus_MenuManager_PausedUpdate
    {
        static void Prefix()
        {
            global::GameMod.Menus_MenuManager_PausedUpdate.HandleChangeTeamOption();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.Menus_MenuManager_PausedUpdate.TranspilePausedUpdate(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ResumeFromPauseMenu")]
    class Menus_MenuManager_ResumeFromPauseMenu
    {
        static void Postfix()
        {
            MPTeams.SendTeamChangeOnResume();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "HUDOptionsUpdate")]
    class Menus_MenuManager_HUDOptionsUpdate
    {
        static bool Prefix()
        {
            return global::GameMod.Menus_MenuManager_HUDOptionsUpdate.HUDOptionsUpdate();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpCustomizeUpdate")]
    internal class Menus_MenuManager_MpCustomizeUpdate
    {
        static bool Prefix()
        {
            return global::GameMod.Menus_MenuManager_HUDOptionsUpdate.Menus_MenuManager_MpCustomizeUpdate.MpCustomizeUpdate();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GraphicsAdvancedUpdate")]
    class Menus_MenuManager_GraphicsAdvancedUpdate
    {
        static bool Prefix()
        {
            return global::GameMod.Menus_MenuManager_GraphicsAdvancedUpdate.GraphicsAdvancedUpdate();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "PlayGameUpdate")]
    class ServerCleanup_MenuManager_PlayGameUpdate {
        static bool Prefix(bool returning_from_secret) {
            return ServerCleanup.SkipLoadingScreen(returning_from_secret);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpMatchOverScoreboardUpdate")]
    class MPContinueUpdatePostMatch
    {
        static void Postfix()
        {
            MPContinue.HandleContinueSelection();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ProcessInputField")]
    class MPLongPwdProcessInputField
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPLongPwd.TranspileProcessInputField(codes);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "GetMMSTimeLimit")]
    class MPMatchTimeLimits_MenuManager_GetMMSTimeLimit
    {
        static bool Prefix(ref string __result)
        {
            return MPMatchTimeLimits.FormatTimeLimit(ref __result);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpMatchSetup")]
    class MenuManager_MpMatchSetup
    {
        static bool Prefix(bool online, ref float ___m_menu_state_timer)
        {
            MatchSetupMenu.Update(online, ref ___m_menu_state_timer);
            return false;
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpMenuUpdate")]
    class MPServerBrowser_MenuManager_MpMenuUpdate
    {
        private static void Postfix()
        {
            MPServerBrowser.HandleBrowserSelection();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ApplySpeakerMode")]
    class MPAudioTaunts_MenuManager_ApplySpeakerMode
    {
        static void Prefix()
        {
            MPAudioTaunts.AClient.MenuManagerApplySpeakerModePrefix();
        }

        static void Postfix()
        {
            MPAudioTaunts.AClient.MenuManagerApplySpeakerModePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpPreMatchMenuUpdate")]
    class MPAudioTaunts_MenuManager_MpPreMatchMenuUpdate
    {
        static void Postfix()
        {
            MPAudioTaunts.AClient.MenuManagerMpPreMatchMenuUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "LoadPreferences")]
    class MPAutoSelection_MenuManager_LoadPreferences
    {
        public static void Postfix()
        {
            MPAutoSelection.MenuManagerLoadPreferencesPostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "LoadPreferences")]
    class MPSetupLoad
    {
        static void Postfix(string filename)
        {
            MPSetup.LoadPrefs(filename);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ControlsOptionsUpdate")]
    class MPAutoSelectionUI_MenuManager_ControlsOptionsUpdate
    {
        static void Postfix()
        {
            MPAutoSelectionUI.MenuManagerControlsOptionsUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class MPAutoSelectionUI_MenuManager_Update
    {
        private static void Postfix(ref float ___m_menu_state_timer)
        {
            MPAutoSelectionUI.MenuManagerUpdatePostfix(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class MPServerBrowser_MenuManager_Update
    {
        private static void Postfix(ref float ___m_menu_state_timer)
        {
            GameMod.MPServerBrowser_MenuManager_Update.UpdateIfBrowserOpen(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "ApplySpeakerMode")]
    class MPInstareap_MenuManager_ApplySpeakerMode
    {
        static void Prefix()
        {
            MPInstareap.MenuManagerApplySpeakerModePrefix();
        }

        static void Postfix()
        {
            MPInstareap.MenuManagerApplySpeakerModePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MainMenuUpdate")]
    class Menu_MenuManager_MainMenuUpdate
    {
        static void Postfix()
        {
            Menu.MenuManagerMainMenuUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class Menu_MenuManager_Update
    {
        static void Postfix(ref float ___m_menu_state_timer)
        {
            Menu.MenuManagerUpdatePostfix(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MainMenuUpdate")]
    class DemosMenu_MainMenuUpdate
    {
        static void Postfix()
        {
            DemosMenu.MainMenuUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MainMenuUpdate")]
    class UpdateMenu_MenuManager_MainMenuUpdate
    {
        static bool Prefix()
        {
            return UpdateMenu.MenuManagerMainMenuUpdatePrefix();
        }

        static void Postfix()
        {
            UpdateMenu.MenuManagerMainMenuUpdatePostfix();
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class LatencyTest_MenuManager_Update
    {
        static void Postfix(ref float ___m_menu_state_timer)
        {
            if (MenuManager.m_menu_state == LatencyTest.msLatencyTest)
                LatencyTest.MenuUpdate(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "Update")]
    class DemosMenu_MenuManager_Update
    {
        static void Postfix(ref float ___m_menu_state_timer)
        {
            DemosMenu.MenuManagerUpdatePostfix(ref ___m_menu_state_timer);
        }
    }

    [HarmonyPatch(typeof(MenuManager), "MpPreMatchMenuUpdate")]
    class LobbyBotsPage_MenuManager_MpPreMatchMenuUpdate
    {
        static bool Prefix()
        {
            return Bots.LobbyBotsPage.BeforeLobbyUpdate();
        }

        static void Postfix()
        {
            Bots.LobbyBotsPage.AfterLobbyUpdate();
        }
    }
}
