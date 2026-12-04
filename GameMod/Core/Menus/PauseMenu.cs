using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod {
    // Patch in Change Team option in the Pause UI
    class Menus_UIElement_DrawPauseMenu
    {

        // Only called in MP matches
        static void DrawMpTeamSwitch(UIElement uie, ref Vector2 position)
        {
            if (!NetworkMatch.IsTeamMode(MPModPrivateData.MatchMode) || !MPModPrivateData.JIPEnabled)
                return;

            // Specifying colors gets a bit goofy when using relative us/enemy assignments
            string selection;
            if (MPTeams.NetworkMatchTeamCount > 2)
            {
                selection = MPTeams.TeamName(MPTeams.mms_team_selection ?? GameManager.m_local_player.m_mp_team);
            }
            else
            {
                selection = (MPTeams.mms_team_selection ?? GameManager.m_local_player.m_mp_team) == GameManager.m_local_player.m_mp_team ? "CURRENT" : "SWITCH";
            }
            uie.SelectAndDrawStringOptionItem("TEAM", position, 13, selection, "", 1f, false);

            position.y += 62f;
        }

        static void DrawMpSpawnHealth(UIElement uie, ref Vector2 position)
        {
            uie.SelectAndDrawStringOptionItem(Loc.LS("SPAWN HEALTH"), position, 14, MPSpawnHealth.mms_spawn_health + "%", "", 1f, false);

            position.y += 62f;
        }

        internal static IEnumerable<CodeInstruction> TranspilePauseMenu(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Ldstr && (string)code.operand == "QUIT TO MENU")
                {
                    yield return new CodeInstruction(OpCodes.Ldloca_S, 0); // Vector2 position
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_UIElement_DrawPauseMenu), "DrawMpTeamSwitch"));
                    yield return new CodeInstruction(OpCodes.Ldarg_0); // instance for DrawMpSpawnHealth
                    yield return new CodeInstruction(OpCodes.Ldloca_S, 0);
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_UIElement_DrawPauseMenu), "DrawMpSpawnHealth"));
                    yield return new CodeInstruction(OpCodes.Ldarg_0); // replenish the taken instance
                }

                yield return code;
            }
        }
    }

    // Menu handler for Change Team option in pause menu
    class Menus_MenuManager_PausedUpdate
    {
        internal static void HandleChangeTeamOption()
        {
            if (MenuManager.m_menu_sub_state != MenuSubState.ACTIVE || MenuManager.m_menu_micro_state != 0)
                return;
            if (MenuManager.option_dir && UIManager.PushedDir())
                HandleMenuSelection();
        }

        static void HandleMenuSelection()
        {
            MenuManager.MaybeReverseOption();
            if (UIManager.m_menu_selection == 13)
            {
                MPTeams.mms_team_selection = MPTeams.NextTeam(MPTeams.mms_team_selection ?? GameManager.m_local_player.m_mp_team);
                MenuManager.PlaySelectSound(1f);
            }
            else if (UIManager.m_menu_selection == 14)
            {
                MPSpawnHealth.CycleMenuOption();
            }
            MenuManager.UnReverseOption(); // the engine always pairs these around a selection dispatch
        }

        static void InitializeMenu()
        {
            MPTeams.mms_team_selection = null;
        }

        internal static IEnumerable<CodeInstruction> TranspilePausedUpdate(IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Call && code.operand == AccessTools.Method(typeof(PilotManager), "Save"))
                {
                    yield return code;
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_MenuManager_PausedUpdate), "InitializeMenu"));
                    continue;
                }

                if (code.opcode == OpCodes.Ldsfld && code.operand == AccessTools.Field(typeof(UIManager), "m_menu_selection"))
                {
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Menus_MenuManager_PausedUpdate), "HandleMenuSelection")) { labels = code.labels };
                    code.labels = null;
                }

                yield return code;
            }
        }
    }
}
