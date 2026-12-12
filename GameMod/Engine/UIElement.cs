using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.ModsHandler;
using GameMod.Overrides;
using GameMod.Replay;
using GameMod.VersionHandling;
using HarmonyLib;
using Newtonsoft.Json;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(UIElement), "DrawMpMatchSetup")]
    class UIElement_DrawMpMatchSetup
    {
        static bool Prefix(UIElement __instance)
        {
            MatchSetupMenu.Draw(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMiniScoreboard")]
    class MPAudioTaunts_MPDeathReview_UIElement_DrawMpMiniScoreboard
    {
        static void Postfix(UIElement __instance)
        {
            MPAudioTaunts.AClient.MPDeathReviewUIElementDrawMpMiniScoreboardPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMiniScoreboard")]
    class MPDeathReview_MPDeathReview_UIElement_DrawMpMiniScoreboard
    {
        static void Postfix(UIElement __instance)
        {
            MPDeathReview.OnDrawMpMiniScoreboard(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpPreGameOverlay")]
    internal class MPLoadouts_UIElement_DrawMpPreGameOverlay
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPLoadouts.TranspileDrawMpPreGameOverlay(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpOverlayLoadout")]
    internal class MPLoadouts_UIElement_DrawMpOverlayLoadout
    {
        static bool Prefix(UIElement __instance, Vector2 pos, bool dead, bool show_loadout, bool show_respawn_timer, bool showing_auto_timer)
        {
            return MPLoadouts.OnDrawMpOverlayLoadout(__instance, pos, dead, show_loadout, show_respawn_timer, showing_auto_timer);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDPrimaryWeapon")]
    class MPLoadouts_UIElement_DrawHUDPrimaryWeapon
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix()
        {
            return MPLoadouts.OnDrawHUDPrimaryWeapon();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpModifier")]
    class MPModifiers_UIElement_DrawMpModifier
    {
        static bool Prefix(UIElement __instance, Vector2 pos, int idx, bool mod1, Player player)
        {
            return MPModifiers.OnDrawMpModifier(__instance, pos, idx, mod1, player);
        }
    }

    // Update lobby status display
    [HarmonyPatch(typeof(UIElement), "DrawMpPreMatchMenu")]
    class MPModifiers_MPModifiers_UIElement_DrawMpPreMatchMenu
    {
        static void Prefix()
        {
            MPModifiers.UpdateLobbyStatus();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawDigitsVariable")]
    class DrawDigitsNeg
    {
        private static bool Prefix(UIElement __instance, ref Vector2 pos, ref int value, float scl, ref StringOffset offset, Color c, float a)
        {
            return global::GameMod.MPNegativeKills.OnDrawDigitsVariable(__instance, ref pos, ref value, scl, ref offset, c, a);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPing")]
    class MPPacketStatus_UIElement_DrawPing
    {
        static void Postfix(Vector2 pos, UIElement __instance)
        {
            MPPacketStatus.AfterDrawPing(pos, __instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "MaybeDrawPlayerList")]
    static class MPTeamsDraw
    {
        static bool Prefix(UIElement __instance, Vector2 pos)
        {
            return MPTeams.BeforeMaybeDrawPlayerList(__instance, pos);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpScoreboardRaw")]
    class MPScoreboards_UIElement_DrawMpScoreboardRaw
    {
        static bool Prefix(UIElement __instance, Vector2 pos)
        {
            return global::GameMod.MPScoreboards_UIElement_DrawMpScoreboardRaw.BeforeDrawMpScoreboardRaw(__instance, pos);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpScoreboardRaw")]
    static class MPTeamsScore
    {
        static bool Prefix(UIElement __instance, ref Vector2 pos)
        {
            return MPTeams.BeforeDrawMpScoreboardRaw(__instance, ref pos);
        }
    }

    // shown on death
    [HarmonyPatch(typeof(UIElement), "DrawMpMiniScoreboard")]
    static class MPTeamsMiniScore
    {
        static bool Prefix(UIElement __instance, ref Vector2 pos)
        {
            return MPTeams.BeforeDrawMpMiniScoreboard(__instance, ref pos);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDArmor")]
    class MPTeamsHUDArmor
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPTeams.TranspileDrawHUDArmor(instructions);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawScoresForTeam")]
    class UIElement_DrawScoresForTeam_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance, MpTeam team, Vector2 pos, float col1, float col2, float col3, float col4, float col5, ref int __result)
        {
            __result = UIElementOverride.DrawScoresForTeam(__instance, team, pos, col1, col2, col3, col4, col5);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMPWeaponOutline")]
    class MPTeamsWeaponOutline
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPTeams.TranspileDrawMPWeaponOutline(instructions);
        }
    }

    [HarmonyPatch(typeof(Overload.UIElement), "DrawMpPostgame")]
    class MPTeamsPostgamePatch
    {
        static bool Prefix(UIElement __instance)
        {
            return MPTeams.BeforeDrawMpPostgame(__instance);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileDrawMpPostgame(codes);
        }
    }

    [HarmonyPatch(typeof(Overload.UIElement), "DrawMpPostgameOverlay")]
    class MPTeamsPostgameOverlayPatch
    {
        static bool Prefix(UIElement __instance)
        {
            return MPTeams.BeforeDrawMpPostgameOverlay(__instance);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileDrawMpPostgameOverlay(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawTeamHeader")]
    class MPTeams_UIElement_DrawTeamHeader
    {
        static bool Prefix(UIElement __instance, Vector2 pos, MpTeam team, float w)
        {
            return MPTeams.BeforeDrawTeamHeader(__instance, pos, team, w);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawTeamScore")]
    class MPTeams_UIElement_DrawTeamScore
    {
        static bool Prefix(UIElement __instance, Vector2 pos, MpTeam team, int score, float w, bool my_team)
        {
            return MPTeams.BeforeDrawTeamScore(__instance, pos, team, score, w, my_team);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawTeamScoreSmall")]
    class MPTeams_UIElement_DrawTeamScoreSmall
    {
        static bool Prefix(UIElement __instance, Vector2 pos, MpTeam team, int score, float w, bool my_team)
        {
            return MPTeams.BeforeDrawTeamScoreSmall(__instance, pos, team, score, w, my_team);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawQuickChatMP")]
    class MPTeams_UIElement_DrawQuickChatMP
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTeams.TranspileDrawQuickChatMP(codes);
        }
    }

    // draw flag on hud for carrier
    [HarmonyPatch(typeof(UIElement), "DrawHUDPrimaryWeapon")]
    class CTFDrawHUDPrimaryWeapon
    {
        static void Prefix(Vector2 pos, UIElement __instance)
        {
            CTF.BeforeDrawHUDPrimaryWeapon(pos, __instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpDeathOverlay")]
    class CTFDrawMpDeathOverlay
    {
        private static void Prefix(float ___m_alpha, UIElement __instance)
        {
            CTF.BeforeDrawMpDeathOverlay(___m_alpha, __instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpDeathOverlay")]
    class UIElement_DrawMpDeathOverlay_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawMpDeathOverlay(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawGraphicsMenu")]
    class UIElement_DrawGraphicsMenu_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawGraphicsMenu(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "SelectAndDrawControlOption")]
    internal class ControlsExt_UIElement_SelectAndDrawControlOption
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return ControlsExt.TranspileControlPairingOffset(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class Debugging_UIElement_DrawHUD
    {
        static void Prefix(UIElement __instance)
        {
            Debugging.DrawCurrentSegment(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class MPObserverHUD
    {
        static void Prefix(UIElement __instance)
        {
            MPObserver.OnDrawHUD(__instance);
        }
    }

    // Update lobby status display
    [HarmonyPatch(typeof(UIElement), "DrawMpPreMatchMenu")]
    class PresetData_MPModifiers_UIElement_DrawMpPreMatchMenu
    {
        static void Prefix()
        {
            PresetData.UpdateLobbyStatus();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMainMenu")]
    class UIElement_DrawMainMenu_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawMainMenu(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class HUDVelocity_UIElement_DrawHud
    {
        static void Postfix(UIElement __instance)
        {
            HUDVelocity.Draw(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class MatchModeRace_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            Race.AfterUIElementDrawHUD(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawRecentKillsMP")]
    class UIElement_DrawRecentKillsMP_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance, Vector2 pos)
        {
            UIElementOverride.DrawRecentKillsMP(__instance, pos);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPlayerNameBasic")]
    class MPScoreboards_UIElement_DrawPlayerNameBasic
    {
        static bool Prefix(UIElement __instance, Vector2 pos, string s, Color c, int true_rank, float scl = 0.5f, float alpha_scale = 1f, PlayerPlatform pp = PlayerPlatform.PC, float max_width = -1f)
        {
            return MPScoreboards.DrawPlayerNameWithoutRank(__instance, pos, s, c, true_rank, scl, alpha_scale, pp, max_width);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDScoreInfo")]
    class MPScoreboards_UIElement_DrawHUDScoreInfo
    {
        static bool Prefix(Vector2 pos, UIElement __instance, Vector2 ___temp_pos, float ___m_alpha)
        {
            return MPScoreboards.DrawHUDScoreInfoForMode(pos, __instance, ___temp_pos, ___m_alpha);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDScoreInfo")]
    class UIElement_DrawHUDScoreInfo_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance, Vector2 pos)
        {
            UIElementOverride.DrawHUDScoreInfo(__instance, pos);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMiniScoreboard")]
    class UIElement_DrawMpMiniScoreboard_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance, ref Vector2 pos)
        {
            UIElementOverride.DrawMpMiniScoreboard(__instance, ref pos);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawControlsMenu")]
    class UIElement_DrawControlsMenu_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawControlsMenu(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class JoystickCurveEditor_UIElement_Draw
    {
        static void Postfix(UIElement __instance)
        {
            JoystickCurveEditor.DrawEditor(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDMenu")]
    class Menus_UIElement_DrawHUDMenu
    {
        static bool Prefix(UIElement __instance)
        {
            return Menus.DrawHUDMenu(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpOptions")]
    class Menus_UIElement_DrawMpOptions
    {
        static bool Prefix(UIElement __instance)
        {
            return global::GameMod.Menus_UIElement_DrawMpOptions.DrawMpOptions(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawSoundMenu")]
    class Menus_UIElement_DrawSoundMenu
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.Menus_UIElement_DrawSoundMenu.TranspileSoundMenu(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPauseMenu")]
    class Menus_UIElement_DrawPauseMenu
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.Menus_UIElement_DrawPauseMenu.TranspilePauseMenu(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpCustomize")]
    internal class Menus_UIElement_DrawMpCustomize
    {
        static bool Prefix(UIElement __instance)
        {
            return global::GameMod.Menus_MenuManager_HUDOptionsUpdate.Menus_UIElement_DrawMpCustomize.DrawMpCustomize(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawGraphicsAdvancedMenu")]
    class Menus_UIElement_DrawGraphicsAdvancedMenu
    {
        static bool Prefix(UIElement __instance)
        {
            return global::GameMod.Menus_UIElement_DrawGraphicsAdvancedMenu.DrawGraphicsAdvancedMenu(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMatchEndedScoreboard")]
    class MPContinueDrawPostMatch
    {
        static bool Prefix(UIElement __instance)
        {
            return MPContinue.DrawPostMatchScoreboard(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMenu")]
    class MPServerBrowser_UIElement_DrawMpMenu
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPServerBrowser.TranspileDrawMpMenu(codes);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPlayerName")]
    class MPAudioTaunts_UIElement_DrawPlayerName
    {
        static void Postfix(UIElement __instance, Vector2 pos, PlayerLobbyData pld, bool bg_bar, float highlight_width, float name_offset, float max_width = -1f)
        {
            MPAudioTaunts.AClient.UIElementDrawPlayerNamePostfix(__instance, pos, pld, bg_bar, highlight_width, name_offset, max_width);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class MPAudioTaunts_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            MPAudioTaunts.AClient.UIElementDrawHUDPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class MPSpawnExtension_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            MPSpawnExtension.OnDrawHUD(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class MPSuperAlert_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            MPSuperAlert.OnDrawHUD(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class Preset_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            PresetData.DrawCustomProjdataMessage(__instance);
        }
    }

    [HarmonyPatch(typeof(Overload.UIElement), "DrawHUD")]
    class RearViewHUDPatch
    {
        static void Postfix()
        {
            RearView.RearViewHUDPatchPostfix();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpPreMatchMenu")]
    class MPAudioTaunts_UIElement_DrawMpPreMatchMenu
    {
        static void Postfix(UIElement __instance)
        {
            MPAudioTaunts.AClient.UIElementDrawMpPreMatchMenuPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDArmor")]
    class MaybeDrawHUDElement1
    {
        public static bool Prefix(UIElement __instance)
        {
            return MPAutoSelection.MaybeDrawHUDElement1Prefix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDEnergyAmmo")]
    class MaybeDrawHUDElement2
    {
        public static bool Prefix()
        {
            return MPAutoSelection.MaybeDrawHUDElement2Prefix();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDIndicators")]
    class MaybeDrawHUDElement3
    {
        public static bool Prefix(UIElement __instance)
        {
            return MPAutoSelection.MaybeDrawHUDElement3Prefix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpPreMatchMenu")]
    class ClientInLobby
    {
        public static void Postfix()
        {
            MPAutoSelection.ClientInLobbyPostfix();
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpMenu")]
    class ClientNotInLobby
    {
        public static void Postfix()
        {
            MPAutoSelection.ClientNotInLobbyPostfix();
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class MPAutoSelectUI_UIElement_Draw
    {
        static void Postfix(UIElement __instance)
        {
            MPAutoSelectionUI.MPAutoSelectUIUIElementDrawPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class MPServerBrowser_UIElement_Draw
    {
        private static void Postfix(UIElement __instance)
        {
            GameMod.MPServerBrowser_UIElement_Draw.DrawIfBrowserOpen(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMainMenu")]
    class PVersionDisplay
    {
        static void Postfix(UIElement __instance)
        {
            PatchVersionInfo.PVersionDisplayPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMainMenu")]
    class UpdateMenu_UIElement_DrawMainMenu
    {
        static void Postfix(UIElement __instance)
        {
            UpdateMenu.UIElementDrawMainMenuPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDWeaponReticle")]
    class MPInstareap_UIElement_DrawHUDWeaponReticle
    {
        static void Prefix(ref WeaponType wt)
        {
            MPInstareap.UIElementDrawHUDWeaponReticlePrefix(ref wt);
        }

        static void Postfix(UIElement __instance, Vector2 pos)
        {
            MPInstareap.UIElementDrawHUDWeaponReticlePostfix(__instance, pos);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUDMissileReticle")]
    class MPInstareap_UIElement_DrawHUDMissileReticle
    {
        static bool Prefix()
        {
            return MPInstareap.UIElementDrawHUDMissileReticlePrefix();
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class Menu_UIElement_Draw
    {
        static void Postfix(UIElement __instance)
        {
            Menu.UIElementDrawPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    [HarmonyPriority(Priority.Last)]
    class Benchmark_UIElement_DrawHUD
    {
        static void Postfix(UIElement __instance)
        {
            Benchmark.UIElementDrawHUDPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class LatencyTestScreen_UIElement_Draw
    {
        static void Postfix(UIElement __instance)
        {
            if (__instance.m_type == LatencyTest.uiLatencyTest && !__instance.m_fade_die)
                LatencyTestScreen.Draw(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "Draw")]
    class DemosMenu_UIElement_Draw
    {
        static void Postfix(UIElement __instance)
        {
            DemosMenu.UIElementDrawPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPauseMenu")]
    class Playback_DrawPauseMenu
    {
        static bool Prefix(UIElement __instance)
        {
            return Playback.DrawPauseMenuPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class Hud_UIElement_DrawHUD
    {
        static bool Prefix(UIElement __instance)
        {
            return Hud.UIElementDrawHUDPrefix(__instance);
        }

        static void Postfix(UIElement __instance)
        {
            Hud.UIElementDrawHUDPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawHUD")]
    class UIElement_DrawHUD_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawHUD(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawMpPreMatchMenu")]
    class UIElement_DrawMpPreMatchMenu_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(UIElement __instance)
        {
            UIElementOverride.DrawMpPreMatchMenu(__instance);
            return false;
        }
    }

    [HarmonyPatch]
    class UIElement_SelectAndDraw
    {
        static bool Prepare()
        {
            return MenuDriver.Enabled;
        }

        static IEnumerable<MethodBase> TargetMethods()
        {
            return typeof(UIElement).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(method => method.Name.StartsWith("SelectAndDraw"))
                .Where(method => method.GetParameters().Any(p => p.Name == "s" && p.ParameterType == typeof(string))
                    && method.GetParameters().Any(p => p.Name == "selection" && p.ParameterType == typeof(int)))
                .Cast<MethodBase>();
        }

        static void Prefix(string s, int selection)
        {
            MenuDriver.RecordItem(selection, s);
        }
    }

    [HarmonyPatch(typeof(UIElement), "DrawPlayerName")]
    class LobbyBotsPage_UIElement_DrawPlayerName
    {
        static void Postfix(UIElement __instance, Vector2 pos, PlayerLobbyData pld, float name_offset)
        {
            Bots.LobbyBotsPage.DrawRemoveButton(__instance, pos, pld, name_offset);
        }
    }
}
