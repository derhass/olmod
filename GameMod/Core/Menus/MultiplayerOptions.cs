using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod {
    class Menus_UIElement_DrawMpOptions
    {
        private static UIElement mp_general_tab_uie;
        private static Vector2 mp_general_tab_row_position;
        private static readonly List<Action> mp_general_tab_rows = new List<Action> {
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("TEXT CHAT"), mp_general_tab_row_position, 0, MenuManager.GetMPTextChat(), string.Empty, 1.5f, false),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("AUTO-RESPAWN TIMER"), mp_general_tab_row_position, 2, MenuManager.GetToggleSetting(MenuManager.opt_mp_auto_respawn), string.Empty, 1.5f, false),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("SPAWN HEALTH"), mp_general_tab_row_position, 11, MPSpawnHealth.mms_spawn_health + "%", Loc.LS("SELF-HANDICAP: SPAWN WITH REDUCED HEALTH")),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("STICKY DEATH SUMMARY"), mp_general_tab_row_position, 3, MPDeathReview.mms_sticky_death_summary ? "YES" : "NO", "KEEP DEATH SUMMARY ON THE SCREEN AFTER LETTING GO OF THE TOGGLE"),
            () => mp_general_tab_uie.SelectAndDrawSliderItem(Loc.LS("DAMAGE BLUR INTENSITY"), mp_general_tab_row_position, 4, ((float)MPDamageEffects.mms_damageeffect_drunk_blur_mult) / 100f),
            () => mp_general_tab_uie.SelectAndDrawSliderItem(Loc.LS("DAMAGE COLOR INTENSITY"), mp_general_tab_row_position, 5, ((float)MPDamageEffects.mms_damageeffect_alpha_mult) / 100f),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("SHIP EXPLOSION EFFECTS"), mp_general_tab_row_position, 6, MPDeathExplosion.mms_reduced_ship_explosions ? Loc.LS("REDUCED") : Loc.LS("FULL"), Loc.LS("REDUCED VISUAL CLUTTER DURING DEATH ROLL")),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("INDIVIDUAL PLAYER COLORS"), mp_general_tab_row_position, 7, MPColoredPlayerNames.isActive ? "ON" : "OFF", Loc.LS("MAKES NAMES MORE RECOGNIZABLE AND DISTINCT BY MAKING THEM BIGGER AND COLORING THEM BY PLAYER [ANARCHY ONLY]")),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("PROFANITY FILTER"), mp_general_tab_row_position, 8, DisableProfanityFilter.profanity_filter ? "ON" : "OFF", Loc.LS("")),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("LOADOUT SELECTION HOTKEYS"), mp_general_tab_row_position, 9, MPLoadouts.GetMMSLoadoutHotkeys(), Loc.LS("WEAPON SELECTION HOTKEYS WILL QUICK-SWAP BETWEEN LOADOUTS")),
            () => mp_general_tab_uie.SelectAndDrawStringOptionItem(Loc.LS("SUPER SPAWN COUNTDOWN"), mp_general_tab_row_position, 10, MPSuperAlert.mms_super_countdown ? "ON" : "OFF", Loc.LS("FLASH A COUNTDOWN TO THE NEXT SUPER WHEN THE SUPER SIREN SOUNDS")),
            () => mp_general_tab_uie.SelectAndDrawItem(Loc.LS("QUICK CHAT"), mp_general_tab_row_position, 1, false, 1f, 0.75f),
        };
        // selection ids of mp_general_tab_rows, same order -- keep in step
        internal static readonly int[] mp_general_tab_row_ids = { 0, 2, 11, 3, 4, 5, 6, 7, 8, 9, 10, 1 };

        internal static bool DrawMpOptions(UIElement __instance)
        {
            UIManager.X_SCALE = 0.2f;
            UIManager.ui_bg_dark = true;
            __instance.DrawMenuBG();
            UIElement.ToolTipActive = false;
            Vector2 position = __instance.m_position;
            position.y = UIManager.UI_TOP + 60f;
            __instance.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("MULTIPLAYER OPTIONS"), 265f);
            position.y += 20f;
            //__instance.DrawMenuSeparator(position);
            DrawTabs(__instance, position, MenuManager.m_menu_micro_state);
            position.y += 40f;
            __instance.DrawMenuSeparator(position);
            position.y += 40f;

            switch (MenuManager.m_menu_micro_state)
            {
                case 0:
                    mp_general_tab_uie = __instance;
                    int general_tab_max_scroll_offset = Math.Max(0, mp_general_tab_rows.Count - Menus.SCROLL_ELEMENT_PAGE_VISIBLE_ROWS);
                    Menus.mms_mp_general_scroll_offset = Mathf.Clamp(Menus.mms_mp_general_scroll_offset, 0, general_tab_max_scroll_offset);
                    int general_tab_visible_rows = Math.Min(Menus.SCROLL_ELEMENT_PAGE_VISIBLE_ROWS, mp_general_tab_rows.Count);
                    float general_tab_first_row_y = position.y;
                    for (int row_index = Menus.mms_mp_general_scroll_offset; row_index < Menus.mms_mp_general_scroll_offset + general_tab_visible_rows; row_index++)
                    {
                        mp_general_tab_row_position = position;
                        mp_general_tab_rows[row_index]();
                        position.y += 52f;
                    }
                    position.y -= 52f;

                    if (mp_general_tab_rows.Count > Menus.SCROLL_ELEMENT_PAGE_VISIBLE_ROWS)
                        Menus.DrawScrollbar(__instance, ref Menus.mms_mp_general_scroll_offset, ref mp_general_tab_scrollbar_dragging,
                            440f, general_tab_first_row_y, 52f, general_tab_visible_rows, mp_general_tab_rows.Count);
                    break;
                case 1:
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("TEAMMATE NAMES"), position, 0, MenuManager.GetMPTeammateNames(), string.Empty, 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("TEAM COLORS"), position, 1, MPTeams.GetMMSTeamColorDefault(), "DISPLAY TEAM COLORS IN DEFAULT ORANGE/BLUE OR CUSTOM", 1.5f, false);
                    position.y += 64f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("MY TEAM"), position, 2, MPTeams.GetMMSTeamColorSelf(), "", 1.5f, MPTeams.mms_team_color_default);
                    position.y += 64f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("ENEMY TEAM"), position, 3, MPTeams.GetMMSTeamColorEnemy(), "", 1.5f, MPTeams.mms_team_color_default);
                    position.y += 64f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW TEAM HEALTH"), position, 4, MPObserver.mms_team_health ? "ON" : "OFF", "SETS WHETHER THE HEALTH OF TEAMMATES SHOULD GET DISPLAYED", 1.5f, false);
                    position.y += 64;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW DAMAGE NUMBERS"), position, 5, MPObserver.mms_client_damage_numbers ? "ON" : "OFF", "SETS WHETHER DAMAGE NUMBERS ARE SHOWN IN GAMES WITH THEM ENABLED", 1.5f, false);
                    position.y += 64;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("TEAM-COLORED CREEPERS"), position, 6, MPTeams.mms_creeper_colors ? "ON" : "OFF", "APPLIES THE CHOSEN TEAM COLORS TO CREEPER GLOW", 1.5f, false);
                    break;
                case 2:
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("LAG COMPENSATION"), position, 1, MPClientExtrapolation.GetMMSLagCompensation(), "ENABLE LAG COMPENSATION FOR MULTIPLAYER GAMES", 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("USE ADVANCED SETTINGS"), position, 2, MPClientExtrapolation.GetMMSLagCompensationAdvanced(), "SHOW ADVANCED SETTINGS TO FURTHER FINE TUNE YOUR LAG COMPENSATION", 1.5f, false);
                    position.y += 62f;
                    //__instance.DrawTextLineSmall("WARNING: ONCE ON, TURNING OFF ADVANCED SETTINGS", position);
                    //position.y += 28f;
                    //__instance.DrawTextLineSmall("WILL RESET YOUR LAG COMPENSATION SETTINGS TO DEFAULT.", position);
                    //position.y += 62f;
                    if (!MPClientExtrapolation.mms_lag_compensation_advanced)
                    {
                        SelectAndDrawSliderItem(__instance, Loc.LS("MAX PING TO COMPENSATE"), position, 3, MPClientExtrapolation.mms_ship_lag_compensation_max, 250, "LIMIT LAG COMPENSATION IF YOUR PING EXCEEDS THIS AMOUNT. HAS NO EFFECT WHEN YOUR PING IS LOWER THAN THIS AMOUNT", MPClientExtrapolation.mms_lag_compensation == 0);
                        position.y += 62f;
                        __instance.SelectAndDrawStringOptionItem(Loc.LS("LAG COMPENSATION STRENGTH"), position, 4, MPClientExtrapolation.GetMMSLagCompensationStrength(), "SCALES THE STRENGTH OF LAG COMPENSATION RELATIVE TO YOUR PING", fade: MPClientExtrapolation.mms_lag_compensation == 0);
                        position.y += 62f;
                        __instance.SelectAndDrawStringOptionItem(Loc.LS("USE INTERPOLATION"), position, 5, MPClientExtrapolation.GetMMSLagCompensationUseInterpolation(), "HOW STRONGLY TO INTERPOLATE SHIP POSITIONS AT THE COST OF ADDED LAG." + Environment.NewLine + "A STRONGER VALUE WILL BETTER SHOW SHIP POSITIONS WITHOUT GUESSING, BUT REQUIRE YOU TO LEAD SHIPS MORE", fade: MPClientExtrapolation.mms_lag_compensation == 1 || MPClientExtrapolation.mms_lag_compensation == 3);
                    }
                    else
                    {
                        SelectAndDrawSliderItem(__instance, Loc.LS("MAX PING TO COMPENSATE FOR WEAPONS"), position, 6, MPClientExtrapolation.mms_weapon_lag_compensation_max, 250, "LIMIT WEAPON LAG COMPENSATION IF YOUR PING EXCEEDS THIS AMOUNT. HAS NO EFFECT WHEN YOUR PING IS LOWER THAN THIS AMOUNT." + Environment.NewLine + "AT HIGHER PING, A LOWER SETTING LIMITS HOW FAR FROM THE FIRING SHIP WEAPONS WILL BE DRAWN, AT THE COST OF HAVING TO LEAD YOUR DODGES MORE", MPClientExtrapolation.mms_lag_compensation == 0 || MPClientExtrapolation.mms_lag_compensation == 1);
                        position.y += 58f;
                        SelectAndDrawSliderItem(__instance, Loc.LS("MAX PING TO COMPENSATE FOR SHIPS"), position, 7, MPClientExtrapolation.mms_ship_lag_compensation_max, 250, "LIMIT SHIP LAG COMPENSATION IF YOUR PING EXCEEDS THIS AMOUNT. HAS NO EFFECT WHEN YOUR PING IS LOWER THAN THIS AMOUNT." + Environment.NewLine + "AT HIGHER PING, A LOWER SETTING LIMITS HOW FAR INTO THE FUTURE SHIP POSITIONS WILL BE GUESSED, AT THE COST OF HAVING TO LEAD YOUR SHOTS MORE", MPClientExtrapolation.mms_lag_compensation == 0 || MPClientExtrapolation.mms_lag_compensation == 2);
                        position.y += 58f;
                        SelectAndDrawSliderItem(__instance, Loc.LS("WEAPON LAG COMPENSATION SCALE"), position, 8, MPClientExtrapolation.mms_weapon_lag_compensation_scale, 100, "THE SCALE AT WHICH WEAPON LAG IS COMPENSATED MEASURED AS A PERCENTAGE OF THE AMOUNT OF PING YOU ARE COMPENSATING FOR." + Environment.NewLine + "A SCALE OF 100% WILL MAKE YOUR DODGING CLOSELY MATCH THE SERVER WHEN YOUR PING IS LESS THAN YOUR MAX PING TO COMPENSATE FOR WEAPONS", MPClientExtrapolation.mms_lag_compensation == 0 || MPClientExtrapolation.mms_lag_compensation == 1);
                        position.y += 58f;
                        SelectAndDrawSliderItem(__instance, Loc.LS("SHIP LAG COMPENSATION SCALE"), position, 9, MPClientExtrapolation.mms_ship_lag_compensation_scale, 100, "THE SCALE AT WHICH SHIP LAG IS COMPENSATED MEASURED AS A PERCENTAGE OF THE AMOUNT OF PING YOU ARE COMPENSATING FOR." + Environment.NewLine + "A SCALE OF 100% WILL MAKE YOUR SHOTS THAT HIT SHIPS CLOSELY MATCH THE SERVER WHEN YOUR PING IS LESS THAN YOUR MAX PING TO COMPENSATE FOR SHIPS", MPClientExtrapolation.mms_lag_compensation == 0 || MPClientExtrapolation.mms_lag_compensation == 2);
                        position.y += 58f;
                        SelectAndDrawSliderItem(__instance, Loc.LS("SHIP LAG ADDED"), position, 10, MPClientExtrapolation.mms_lag_compensation_ship_added_lag, 50, "ADDS A SET AMOUNT OF LAG TO THE END OF THE SHIP LAG COMPENSATION CALCULATIONS. USEFUL WHEN SHIP LAG COMPENSATION IS TURNED OFF." + Environment.NewLine + "A HIGHER SETTING WILL BETTER SHOW SHIP POSITIONS WITHOUT GUESSING, BUT REQUIRE YOU TO LEAD SHIPS MORE");
                        position.y += 58f;
                        SelectAndDrawSliderItem(__instance, Loc.LS("LIMIT SHIPS DIVING INTO WALLS"), position, 11, MPClientExtrapolation.mms_lag_compensation_collision_limit, 100, "LIMIT HOW FAR SHIPS MIGHT DIVE INTO WALLS (BUT SHIPS MIGHT APPEAR STUCK AT THE WALLS FOR SHORT MOMENTS INSTEAD)." + Environment.NewLine + "0 FOR UNLIMITED (NO CALCULATION OVERHEAD), OTHERWISE PERCENTAGE OF SHIP DIAMETER WHICH MUST REMAIN VISIBLE (100 = NO DIVE-IN AT ALL).");
                        position.y += 58f;
                        position.x = -260f;
                        __instance.SelectAndDrawStringOptionItem(Loc.LS("VECTOR PREDICTION"), position, 12, MPClientExtrapolation.GetMMSLagCompensationPredictionMode(), Loc.LS("\"VELOCITY\" PROJECTS ONLY THE STRAIGHT-LINE VELOCITY - \"VELOCITY + ROTATION\" PROJECTS THE STRAIGHT-LINE VELOCITY AND CONTINUES ROTATION - \"MOTION ARC\" PARTIALLY ROTATES THE PREDICTED VELOCITY VECTOR AS THE SHIP ROTATES - \"ADAPTIVE\" ADAPTS THE PREDICTION TO EACH PLAYER'S MOVEMENT TO REDUCE OVERSHOOT ON DODGING SHIPS AND SMOOTHS CORRECTIONS SO SHIPS DO NOT WARP"), 0.9f);
                        position.x = 260f;
                        __instance.SelectAndDrawStringOptionItem(Loc.LS("ROTATION STRENGTH"), position, 13, MPClientExtrapolation.GetMMSLagCompensationRotationStrength(), Loc.LS("HOW STRONGLY ANGULAR MOMENTUM IS APPLIED TO PREDICTIONS (IF AN APPLICABLE MODE IS SELECTED)"), 0.9f, (MPClientExtrapolation.mms_lag_compensation_prediction_mode == 0 || MPClientExtrapolation.mms_lag_compensation_prediction_mode == 3));
                        position.x = 0f;
                    }
                    break;
                case 3:
                case 4:
                    // Audio Taunt Menu
                    if (MPAudioTaunts.AClient.initialized)
                    {
                        Vector2 position2 = position;
                        position2.x -= 185f;
                        __instance.DrawStringSmall("AUDIO TAUNT SLOTS", position2, 0.65f, StringOffset.CENTER, UIManager.m_col_ui2, 1f, -1f);
                        position2.x += 372f;
                        __instance.DrawStringSmall(" KEYBOARD      JOYSTICK", position2, 0.65f, StringOffset.CENTER, UIManager.m_col_ui2, 1f, -1f);

                        position.x -= 175f;
                        position.y += 50f;
                        const float taunt_row_pitch = 64f;
                        int taunt_visible_rows = Math.Min(MPAudioTaunts.TAUNTS_MAX_VISIBLE, MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT);
                        Menus.mms_taunt_scroll_offset = Mathf.Clamp(Menus.mms_taunt_scroll_offset, 0, MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT - taunt_visible_rows);
                        float taunt_first_row_y = position.y;
                        for (int i = Menus.mms_taunt_scroll_offset; i < Menus.mms_taunt_scroll_offset + taunt_visible_rows; i++)
                        {
                            // Draws the Item slider for selecting an audio taunt
                            __instance.SelectAndDrawStringOptionItem("", position, 16 + i, MPAudioTaunts.AClient.local_taunts[i].name, string.Empty, 0.49f, false);

                            // Draws the buttons that play the selected audio taunt of the respective slot
                            position.x -= 171f;
                            __instance.TestMouseInRect(position, 25f, 25f, 1610 + i, true);
                            bool highlighted = UIManager.m_menu_selection == 1610 + i;
                            if (highlighted)
                                MenuManager.option_dir = false;
                            Color color = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.15f * UIElement.FLICKER) + ((!__instance.m_fade_die) ? 0f : 0.5f));
                            UIManager.DrawQuadBarHorizontal(position, 14f, 24f, 14f, 0.2f * UIManager.m_col_ub0, 12);
                            UIManager.DrawSpriteUI(position, 0.138f, 0.138f, highlighted ? color : UIManager.m_col_ui2, __instance.m_alpha, 2);
                            UIManager.DrawSpriteUI(position, 0.24f, 0.24f, highlighted ? color : UIManager.m_col_ui2, __instance.m_alpha, 80);
                            position.x += 171f;

                            // Draws the keybind buttons
                            position.x += 290f;
                            highlighted = UIManager.m_menu_selection == 1810 + i;
                            if (highlighted)
                                MenuManager.option_dir = false;
                            __instance.TestMouseInRect(position, 80f, 22f, 1810 + i, true);
                            __instance.DrawControlItem(MPAudioTaunts.AClient.keybinds[i] != -1 ? ((KeyCode)MPAudioTaunts.AClient.keybinds[i]).ToString() : "BIND KEY", position, highlighted, 130f, false);

                            // Draws the joystick binding buttons
                            position.x += 165f;
                            if (UIManager.m_menu_selection == 2010 + i)
                                MenuManager.option_dir = false;
                            __instance.TestMouseInRect(position, 80f, 22f, 2010 + i, true);
  
                            string bound_input_name = "";
                            if (Controls.GetNextControllerWithAxes(-1) != -1 && Controls.m_input_joy != null && Controls.m_input_joy.GetLength(0) >= 2 && Controls.m_input_joy.GetLength(1) >= (61 + i))
                                bound_input_name = Controls.m_input_joy[0, 61 + i].GetName();
                            if (string.IsNullOrEmpty(bound_input_name))
                                bound_input_name = "BIND KEY";

                            __instance.DrawControlItem(bound_input_name, position, UIManager.m_menu_selection == 2010 + i, 130f, false);

                            position.x -= 290f;
                            position.x -= 165f;
                            position.y += taunt_row_pitch;
                        }
                        position.y -= taunt_row_pitch;

                        if (MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT > taunt_visible_rows)
                            Menus.DrawScrollbar(__instance, ref Menus.mms_taunt_scroll_offset, ref taunt_tab_scrollbar_dragging,
                                378f, // the gap between the joystick column and this tab's own buttons at x = 500
                                taunt_first_row_y, taunt_row_pitch, taunt_visible_rows, MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT);

                        position.x += 175f;

                        // display the frequency band for active taunts
                        Vector2 pos = new Vector2(-570, 0);
                        float[] freqBand = MPAudioTaunts.AClient.calculateFrequencyBand();
                        for (int i = 0; i < 8; i++)
                        {
                            if (freqBand.Length == 8) UIManager.DrawBarVertical(pos, new Vector2(4f, 1f), freqBand[i] * 50f, Color.green * 0.7f, 199);//UIManager.DrawQuadBarVertical(pos, 6f, 1f, freqBand[i] * 50f, Color.yellow, 199); //(pos, new Vector2(pos.x, -freqBand[i] * 200f), 1f, 0f, Color.yellow, 4);
                            pos.x += 10f;
                        }

                        // Extra buttons on the right side
                        Vector2 right_side_position = new Vector2(500f, -167f);
                        __instance.SelectAndDrawItem("Audio Taunts: " + (MPAudioTaunts.AClient.active ? "ON" : "OFF"), right_side_position, 2000, false, 0.27f, 0.4f);
                        right_side_position.y += 62f;
                        __instance.SelectAndDrawItem("Show Audio Spectrum: " + (MPAudioTaunts.AClient.display_audio_spectrum ? "ON" : "OFF"), right_side_position, 2001, false, 0.27f, 0.4f);
                        right_side_position.y += 62f;
                        __instance.SelectAndDrawItem("RELOAD TAUNTS", right_side_position, 2002, false, 0.27f, 0.4f);

                        // Overlayed Menu to handle binding keys
                        if (MenuManager.m_menu_micro_state == 4)
                        {
                            position = __instance.m_position;
                            UIManager.DrawQuadUI(position, 1200f, 400f, UIManager.m_col_black, 1f, 22);
                            UIManager.DrawQuadUI(position, 1200f, 54f, UIManager.m_col_ub2, 1f, 13);
                            UIManager.DrawQuadUI(position - Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                            UIManager.DrawQuadUI(position + Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                            __instance.DrawLabelSmallBright(position - Vector2.up * 25f, Loc.LS("PRESS A BUTTON TO ASSIGN"), 200f, 1f);
                            Color c2 = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.5f * UIElement.FLICKER));
                            __instance.DrawStringSmall("AUDIO TAUNT SLOT " + (1 + MPAudioTaunts.AClient.selected_audio_slot) + " : " + MPAudioTaunts.AClient.local_taunts[MPAudioTaunts.AClient.selected_audio_slot].name, position + Vector2.up * 17f, 1f, StringOffset.CENTER, c2, 1f, -1f);
                        }
                    }
                    break;
                default:
                    break;
            }

            __instance.DrawMenuSeparator(position + Vector2.up * 40f);
            __instance.DrawMenuToolTip(position + Vector2.up * 40f, 15f);
            position.y = UIManager.UI_BOTTOM - 23f;
            __instance.SelectAndDrawItem(Loc.LS("BACK"), position, 100, false, 1f, 0.75f);
            __instance.MaybeShowMpStatus();

            return false;
        }

        private static bool mp_general_tab_scrollbar_dragging = false;
        private static bool taunt_tab_scrollbar_dragging = false;
        public static void DrawTabs(UIElement uie, Vector2 pos, int tab_selected)
        {
            DrawTabs(uie, pos, tab_selected, new string[] { "GENERAL", "TEAM", "LAG COMPENSATION", "AUDIO TAUNTS" }, 200, 265f, 112f, 508f);
        }

        public static void DrawTabs(UIElement uie, Vector2 pos, int tab_selected, string[] tab_names, int first_selection, float spacing, float tab_half_width, float bar_half_width)
        {
            uie.DrawWideBox(pos, bar_half_width, 22f, UIManager.m_col_ub2, uie.m_alpha, 7);
            for (int i = 0; i < tab_names.Length; i++)
            {
                pos.x = ((float)i - (tab_names.Length - 1) * 0.5f) * spacing;
                uie.TestMouseInRect(pos, tab_half_width, 16f, first_selection + i, false);
                if (UIManager.m_menu_selection == first_selection + i)
                {
                    uie.DrawWideBox(pos, tab_half_width, 19f, UIManager.m_col_ui4, uie.m_alpha, 7);
                }
                if (i == tab_selected)
                {
                    uie.DrawWideBox(pos, tab_half_width, 16f, UIManager.m_col_ui4, uie.m_alpha, 12);
                    uie.DrawStringSmall(tab_names[i], pos, 0.6f, StringOffset.CENTER, UIManager.m_col_ub3, 1f, -1f);
                }
                else
                {
                    uie.DrawWideBox(pos, tab_half_width, 16f, UIManager.m_col_ui0, uie.m_alpha, 8);
                    uie.DrawStringSmall(tab_names[i], pos, 0.6f, StringOffset.CENTER, UIManager.m_col_ui1, 1f, -1f);
                }
            }
        }

        // Tweak of original SelectAndDrawSliderItem to support non-100 max, tooltip
        public static void SelectAndDrawSliderItem(UIElement uie, string s, Vector2 pos, int selection, float amt, float max, string tool_tip, bool fade = false, string value_text = null)
        {
            float num = 750f;
            int quad_index = UIManager.m_quad_index;
            if (!fade)
                uie.TestMouseInRect(pos, num * 0.5f + 22f, 24f, selection, true);
            float x = pos.x;
            pos.x += num * 0.5f - 123f;
            if (!fade)
                uie.TestMouseInRectSlider(pos, 132f, 22f, selection, false);
            pos.x = x;
            bool flag = UIManager.m_menu_selection == selection;
            if (flag)
            {
                MenuManager.option_dir = true;
                if (tool_tip != string.Empty)
                {
                    UIElement.ToolTipActive = true;
                    UIElement.ToolTipTitle = s;
                    UIElement.ToolTipDescription = tool_tip;
                }
            }
            float num2 = 17f;
            Color c;
            Color color;
            Color color2;
            if (flag)
            {
                c = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.2f * UIElement.FLICKER) + UIManager.m_select_flash * 0.05f);
                float a = 1f - Mathf.Pow(1f - uie.m_alpha, 8f);
                c.a = a;
                UIManager.DrawQuadBarHorizontal(pos, 22f, 22f, num, c, 12);
                color = UIManager.m_col_ub3;
                color.a = a;
                color2 = color;
                c = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui7, UnityEngine.Random.Range(0f, 0.1f) + UIManager.m_select_flash * 0.5f);
                c.a = a;
            }
            else
            {
                c = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.5f * UIElement.FLICKER));
                float num3 = 1f - Mathf.Pow(1f - uie.m_alpha, 6f);
                c.a = num3;
                UIManager.DrawQuadBarHorizontal(pos, 22f, 22f, num, c, 7);
                color2 = UIManager.m_col_ub0;
                color2.a = num3 * 0.1f;
                UIManager.DrawQuadBarHorizontal(pos, num2, num2, num, color2, 12);
                color = UIManager.m_col_ui2;
                color.a = uie.m_alpha;
                color2 = UIManager.m_col_ui0;
                color2.a = uie.m_alpha;
            }
            uie.DrawStringSmallOverrideAlpha(s, pos - Vector2.right * (num * 0.5f + 15f), 0.75f, StringOffset.LEFT, color2, 450f);
            UIManager.DrawQuadUI(pos + Vector2.right * 90f - Vector2.up * 15f, 20f, 1.25f, color2, uie.m_alpha, 12);
            if (value_text == null)
                uie.DrawDigitsThree(pos + Vector2.right * 90f, (int)(amt), 0.6f, StringOffset.CENTER, color, uie.m_alpha);
            else
                uie.DrawStringSmall(value_text, pos + Vector2.right * 90f, 0.6f, StringOffset.CENTER, color, uie.m_alpha);
            UIManager.DrawQuadUI(pos + Vector2.right * 90f + Vector2.up * 15f, 20f, 1.25f, color2, uie.m_alpha, 12);
            pos.x += num * 0.5f - 123f;
            if (flag)
            {
                UIManager.DrawQuadBarHorizontal(pos, 17f, 17f, 246f, color, 12);
            }
            else
            {
                uie.DrawOutlineBackdrop(pos, 17f, 246f, color, 2);
            }
            UIManager.DrawQuadUIInner(pos - Vector2.right * (132f - (132f * (amt / max))), 132f * (amt / max), 10f, c, uie.m_alpha, 11, 0.75f);
            if (fade)
                UIManager.PreviousQuadsAlpha(quad_index, 0.3f);
        }
    }

    class Menus_MenuManager_MpOptionsUpdate
    {
        private static MethodInfo _MenuManager_GoBack_Method = AccessTools.Method(typeof(MenuManager), "GoBack");
        private static MethodInfo _MenuManager_PlayHighlightSound_Method = AccessTools.Method(typeof(MenuManager), "PlayHighlightSound");

        private static int previous_selection = -1;

        // Scrolls the general tab when UP/DOWN is pressed on the edge row of the
        // visible window, so the keyboard can reach the off-screen rows.
        private static void ScrollGeneralTabWithSelection()
        {
            int[] row_ids = Menus_UIElement_DrawMpOptions.mp_general_tab_row_ids;
            int selected_row = Array.IndexOf(row_ids, previous_selection);
            if (selected_row >= 0 && Controls.JustPressedMenuDirection())
            {
                float menu_dir_y = Controls.MenuDirection().y;
                int visible_rows = Math.Min(Menus.SCROLL_ELEMENT_PAGE_VISIBLE_ROWS, row_ids.Length);
                if (menu_dir_y > 0.45f && selected_row == Menus.mms_mp_general_scroll_offset + visible_rows - 1 && selected_row + 1 < row_ids.Length)
                {
                    Menus.mms_mp_general_scroll_offset++;
                    SelectRow(row_ids[selected_row + 1]);
                }
                else if (menu_dir_y < -0.45f && selected_row == Menus.mms_mp_general_scroll_offset && Menus.mms_mp_general_scroll_offset > 0)
                {
                    Menus.mms_mp_general_scroll_offset--;
                    SelectRow(row_ids[selected_row - 1]);
                }
            }
        }

        private static readonly int[] taunt_column_bases = { 16, 1610, 1810, 2010 };

        // A taunt row is four columns of one selection id per slot, so a selection
        // splits into the column it belongs to and the slot it points at.
        private static bool DecodeTauntSelection(int selection, out int column_base, out int slot)
        {
            foreach (int candidate_base in taunt_column_bases)
                if (selection >= candidate_base && selection < candidate_base + MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT)
                {
                    column_base = candidate_base;
                    slot = selection - candidate_base;
                    return true;
                }

            column_base = -1;
            slot = -1;
            return false;
        }

        // Scrolls the audio taunt tab when UP/DOWN is pressed on the edge row of the
        // visible window, so the keyboard can reach the off-screen slots.
        private static void ScrollTauntTabWithSelection()
        {
            int column_base, slot;
            if (!DecodeTauntSelection(previous_selection, out column_base, out slot) || !Controls.JustPressedMenuDirection())
                return;

            float menu_dir_y = Controls.MenuDirection().y;
            int visible_rows = Math.Min(MPAudioTaunts.TAUNTS_MAX_VISIBLE, MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT);
            if (menu_dir_y > 0.45f && slot == Menus.mms_taunt_scroll_offset + visible_rows - 1 && slot + 1 < MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT)
            {
                Menus.mms_taunt_scroll_offset++;
                SelectRow(column_base + slot + 1);
            }
            else if (menu_dir_y < -0.45f && slot == Menus.mms_taunt_scroll_offset && Menus.mms_taunt_scroll_offset > 0)
            {
                Menus.mms_taunt_scroll_offset--;
                SelectRow(column_base + slot - 1);
            }
        }

        private static void SelectRow(int selection)
        {
            bool engine_already_moved = UIManager.m_menu_selection != previous_selection;
            UIManager.m_menu_selection = selection;
            UIManager.m_sl_prev_valid = false;
            if (!engine_already_moved)
                MenuManager.PlayMoveSound();
        }

        private const int TAB_COUNT = 4;

        // Moves the selection onto the tab button, because the row it was on may not exist on the new tab.
        private static void SelectTab(int tab)
        {
            MenuManager.m_menu_micro_state = tab;
            UIManager.m_menu_selection = 200 + tab;
            MenuManager.UIPulse(1f);
            _MenuManager_PlayHighlightSound_Method.Invoke(null, new object[] { 0.4f, 0.07f });
        }

        internal static bool MpOptionsUpdate(ref float ___m_menu_state_timer)
        {

            MenuManager.UpdateMPStatus();
            UIManager.MouseSelectUpdate();
            MenuSubState menu_sub_state = MenuManager.m_menu_sub_state;
            if (menu_sub_state != MenuSubState.INIT)
            {
                if (menu_sub_state == MenuSubState.ACTIVE)
                {
                    if(!(!UIManager.PushedSelect(100) & MenuManager.m_menu_micro_state == 3 & UIManager.m_menu_selection > 15 & UIManager.m_menu_selection < 16 + MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT ) 
                        | (!Input.inputString.ToUpper().Contains('W') & !Input.inputString.ToUpper().Contains('A') 
                          &!Input.inputString.ToUpper().Contains('S') & !Input.inputString.ToUpper().Contains('D')))
                        UIManager.ControllerMenu();
                    if (Controls.JustPressed(CCInput.MENU_SECONDARY))
                    {
                        MenuManager.m_mp_status_minimized = !MenuManager.m_mp_status_minimized;
                        MenuManager.PlayCycleSound(1f, 1f);
                    }
                    if (Controls.JustPressed(CCInput.MENU_PGUP))
                        SelectTab((MenuManager.m_menu_micro_state + TAB_COUNT - 1) % TAB_COUNT);
                    else if (Controls.JustPressed(CCInput.MENU_PGDN))
                        SelectTab((MenuManager.m_menu_micro_state + 1) % TAB_COUNT);
                    if (UIManager.PushedSelect(100) || (MenuManager.option_dir && UIManager.PushedDir()))
                    {
                        MenuManager.MaybeReverseOption();
                        int menu_selection = UIManager.m_menu_selection;
                        switch (menu_selection)
                        {
                            case 200:
                            case 201:
                            case 202:
                            case 203:
                                SelectTab(menu_selection - 200);
                                break;
                            default:
                                if (menu_selection == 100)
                                {
                                    _MenuManager_GoBack_Method.Invoke(null, null);
                                    UIManager.DestroyAll(false);
                                    MenuManager.PlaySelectSound(1f);
                                }
                                break;
                        }

                        switch (MenuManager.m_menu_micro_state)
                        {
                            case 0:
                                switch (menu_selection)
                                {
                                    case 0:
                                        MenuManager.opt_mp_text_chat = (MenuManager.opt_mp_text_chat + 4 + UIManager.m_select_dir) % 4;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 1:
                                        MenuManager.ChangeMenuState(MenuState.MP_QC_OPTIONS, false);
                                        UIManager.DestroyAll(false);
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 2:
                                        MenuManager.opt_mp_auto_respawn = (MenuManager.opt_mp_auto_respawn + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, 1f);
                                        break;
                                    case 3:
                                        MPDeathReview.mms_sticky_death_summary = !MPDeathReview.mms_sticky_death_summary;
                                        MPDeathReview.stickyDeathReview = MPDeathReview.mms_sticky_death_summary;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 4:
                                        MPDamageEffects.mms_damageeffect_drunk_blur_mult = (int)(UIElement.SliderPos * 100f);
                                        if (Input.GetMouseButtonDown(0))
                                            MenuManager.PlayCycleSound(1f, (float)((double)UIElement.SliderPos * 5.0 - 3.0));
                                        break;
                                    case 5:
                                        MPDamageEffects.mms_damageeffect_alpha_mult = (int)(UIElement.SliderPos * 100f);
                                        if (Input.GetMouseButtonDown(0))
                                            MenuManager.PlayCycleSound(1f, (float)((double)UIElement.SliderPos * 5.0 - 3.0));
                                        break;
                                    case 6:
                                        MPDeathExplosion.mms_reduced_ship_explosions = !MPDeathExplosion.mms_reduced_ship_explosions;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 7:
                                        MPColoredPlayerNames.isActive = !MPColoredPlayerNames.isActive;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 8:
                                        DisableProfanityFilter.profanity_filter = !DisableProfanityFilter.profanity_filter;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 9:
                                        MPLoadouts.mms_loadout_hotkeys = (MPLoadouts.mms_loadout_hotkeys + UIManager.m_select_dir) % 4;
                                        if (MPLoadouts.mms_loadout_hotkeys < 0)
                                        {
                                            MPLoadouts.mms_loadout_hotkeys = 3;
                                        }
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 10:
                                        MPSuperAlert.mms_super_countdown = !MPSuperAlert.mms_super_countdown;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 11:
                                        MPSpawnHealth.CycleMenuOption();
                                        break;
                                }
                                break;
                            case 1:
                                switch (menu_selection)
                                {
                                    case 0:
                                        MenuManager.opt_mp_teammates = (MenuManager.opt_mp_teammates + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 1:
                                        MPTeams.mms_team_color_default = !MPTeams.mms_team_color_default;
                                        MenuManager.PlaySelectSound(1f);
                                        MPTeams.UpdateClientColors();
                                        break;
                                    case 2:
                                        MPTeams.mms_team_color_self = (MPTeams.mms_team_color_self + 9 + UIManager.m_select_dir) % 9;
                                        if (MPTeams.mms_team_color_self == MPTeams.mms_team_color_enemy)
                                            MPTeams.mms_team_color_self = (MPTeams.mms_team_color_self + 9 + UIManager.m_select_dir) % 9;
                                        MenuManager.PlaySelectSound(1f);
                                        MPTeams.UpdateClientColors();
                                        break;
                                    case 3:
                                        MPTeams.mms_team_color_enemy = (MPTeams.mms_team_color_enemy + 9 + UIManager.m_select_dir) % 9;
                                        if (MPTeams.mms_team_color_enemy == MPTeams.mms_team_color_self)
                                            MPTeams.mms_team_color_enemy = (MPTeams.mms_team_color_enemy + 9 + UIManager.m_select_dir) % 9;
                                        MenuManager.PlaySelectSound(1f);
                                        MPTeams.UpdateClientColors();
                                        break;
                                    case 4:
                                        MPObserver.mms_team_health = !MPObserver.mms_team_health;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 5:
                                        MPObserver.mms_client_damage_numbers = !MPObserver.mms_client_damage_numbers;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                    case 6:
                                        MPTeams.mms_creeper_colors = !MPTeams.mms_creeper_colors;
                                        MenuManager.PlaySelectSound(1f);
                                        break;
                                }
                                break;
                            case 2:
                                switch (menu_selection)
                                {
                                    case 1:
                                        MPClientExtrapolation.mms_lag_compensation = (MPClientExtrapolation.mms_lag_compensation + 4 + UIManager.m_select_dir) % 4;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 2:
                                        MPClientExtrapolation.mms_lag_compensation_advanced = !MPClientExtrapolation.mms_lag_compensation_advanced;
                                        if (!MPClientExtrapolation.mms_lag_compensation_advanced)
                                        {
                                            MPClientExtrapolation.SetLagCompensationDefaults();
                                        }
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 3:
                                        MPClientExtrapolation.mms_ship_lag_compensation_max = (int)(UIElement.SliderPos * 250f);
                                        MPClientExtrapolation.mms_weapon_lag_compensation_max = MPClientExtrapolation.mms_ship_lag_compensation_max;
                                        break;
                                    case 4:
                                        MPClientExtrapolation.mms_lag_compensation_strength = (MPClientExtrapolation.mms_lag_compensation_strength + 3 + UIManager.m_select_dir) % 3;
                                        MPClientExtrapolation.mms_weapon_lag_compensation_scale = (int)Math.Round((MPClientExtrapolation.mms_lag_compensation_strength + 1) * 100f / 3f, 0);
                                        MPClientExtrapolation.mms_ship_lag_compensation_scale = MPClientExtrapolation.mms_weapon_lag_compensation_scale;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 5:
                                        MPClientExtrapolation.mms_lag_compensation_use_interpolation = (MPClientExtrapolation.mms_lag_compensation_use_interpolation + 4 + UIManager.m_select_dir) % 4;
                                        MPClientExtrapolation.mms_lag_compensation_ship_added_lag = (int)Math.Round(MPClientExtrapolation.mms_lag_compensation_use_interpolation * 1000f / 60f, 0);
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 6:
                                        MPClientExtrapolation.mms_weapon_lag_compensation_max = (int)(UIElement.SliderPos * 250f);
                                        break;
                                    case 7:
                                        MPClientExtrapolation.mms_ship_lag_compensation_max = (int)(UIElement.SliderPos * 250f);
                                        break;
                                    case 8:
                                        MPClientExtrapolation.mms_weapon_lag_compensation_scale = (int)(UIElement.SliderPos * 100f);
                                        break;
                                    case 9:
                                        MPClientExtrapolation.mms_ship_lag_compensation_scale = (int)(UIElement.SliderPos * 100f);
                                        break;
                                    case 10:
                                        MPClientExtrapolation.mms_lag_compensation_ship_added_lag = (int)(UIElement.SliderPos * 50f);
                                        break;
                                    case 11:
                                        MPClientExtrapolation.mms_lag_compensation_collision_limit = (int)(UIElement.SliderPos * 100f + 0.5f);
                                        break;
                                    case 12:
                                        MPClientExtrapolation.mms_lag_compensation_prediction_mode = (MPClientExtrapolation.mms_lag_compensation_prediction_mode + 4 + UIManager.m_select_dir) % 4;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                    case 13:
                                        MPClientExtrapolation.mms_lag_compensation_rotation_strength = (MPClientExtrapolation.mms_lag_compensation_rotation_strength + 5 - UIManager.m_select_dir) % 5; // scroll it backwards
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        break;
                                }
                                break;
                            case 3:
                                int taunt_column_base, taunt_slot;
                                if (DecodeTauntSelection(menu_selection, out taunt_column_base, out taunt_slot))
                                    menu_selection = taunt_column_base;
                                switch (menu_selection)
                                {
                                    case 16:
                                        // these buttons handle changing the selected audio taunt
                                        if (MPAudioTaunts.AClient.initialized)
                                        {
                                            // do not allow the selected audiotaunts to change after the sharing of the taunts began
                                            if(NetworkMatch.GetMatchState() != MatchState.PLAYING 
                                                & NetworkMatch.GetMatchState() != MatchState.LOBBY
                                                & NetworkMatch.GetMatchState() != MatchState.LOBBY_LOAD_COUNTDOWN
                                                & NetworkMatch.GetMatchState() != MatchState.LOBBY_LOADING_SCENE
                                                & NetworkMatch.GetMatchState() != MatchState.PREGAME)
                                            {
                                                int index = MPAudioTaunts.AClient.taunts.IndexOf(MPAudioTaunts.AClient.local_taunts[taunt_slot]);
                                                if (MPAudioTaunts.AClient.taunts.Count > 0)
                                                {
                                                    int next_index;
                                                    if (index != -1)
                                                        next_index = MPAudioTaunts.AClient.GetNextSelectableAudioTauntIndex(index, UIManager.m_select_dir);
                                                    else
                                                    {
                                                        next_index = MPAudioTaunts.AClient.GetNextSelectableAudioTauntIndex(0, 1);
                                                        if (next_index == -1)
                                                            MPAudioTaunts.AClient.local_taunts[taunt_slot] = new MPAudioTaunts.AudioTaunt
                                                            {
                                                                hash = "EMPTY",
                                                                name = "EMPTY",
                                                                audioclip = null,
                                                                ready_to_play = false
                                                            };
                                                    }

                                                    if (next_index != -1)
                                                        MPAudioTaunts.AClient.local_taunts[taunt_slot] = MPAudioTaunts.AClient.taunts[next_index];

                                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                                }
                                                else
                                                    GameManager.m_audio.PlayCue2D(133, 1f, 0.07f, 0.31f, false);
                                            }
                                            else
                                                GameManager.m_audio.PlayCue2D(133, 1f, 0.07f, 0.31f, false);

                                        }
                                        goto AVOID_INPUTMAPPING_DIALOG;
                                    case 1610:
                                        // audio taunt play selected buttons
                                        if (MPAudioTaunts.AClient.initialized)
                                        {
                                            if(MPAudioTaunts.AClient.local_taunts[taunt_slot].audioclip != null)
                                            {
                                                MPAudioTaunts.AClient.PlayAudioTauntFromAudioclip(MPAudioTaunts.AClient.local_taunts[taunt_slot].audioclip, "");
                                                MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                            }
                                            else
                                                GameManager.m_audio.PlayCue2D(133, 1f, 0.07f, 0.31f, false);
                                        }
                                        goto AVOID_INPUTMAPPING_DIALOG;
                                    case 1810:
                                        MPAudioTaunts.AClient.selected_audio_slot = taunt_slot;
                                        break;
                                    case 2000:
                                        MPAudioTaunts.AClient.active = !MPAudioTaunts.AClient.active;
                                        MenuManager.PlaySelectSound(1f);
                                        goto AVOID_INPUTMAPPING_DIALOG;
                                    case 2001:
                                        MPAudioTaunts.AClient.display_audio_spectrum = !MPAudioTaunts.AClient.display_audio_spectrum;
                                        MenuManager.PlaySelectSound(1f);
                                        goto AVOID_INPUTMAPPING_DIALOG;
                                    case 2002:
                                        MPAudioTaunts.AClient.Reload();
                                        MenuManager.PlaySelectSound(1f);
                                        goto AVOID_INPUTMAPPING_DIALOG;
                                    case 2010:
                                        MPAudioTaunts.AClient.selected_audio_slot = taunt_slot;
                                        break;
                                    default:
                                        goto AVOID_INPUTMAPPING_DIALOG;

                                }

                                MenuManager.m_menu_micro_state = 4;
                                MenuManager.m_menu_sub_state = MenuSubState.GET_INPUT;
                                MenuManager.control_remap_alt = (UIManager.m_menu_selection >= 50);
                                MenuManager.control_remap_index = UIManager.m_menu_selection % 50;
                                MenuManager.control_remap_name = Controls.GetInputName((CCInput)MenuManager.control_remap_index);
                                MenuManager.PlaySelectSound(1f);
                            AVOID_INPUTMAPPING_DIALOG:
                                break;

                        }
                        MenuManager.UnReverseOption();
                    }
                    else
                    {
                        switch (MenuManager.m_menu_micro_state)
                        {
                            case 3:
                                int taunt_column_base, taunt_slot;
                                int menu_selection = DecodeTauntSelection(UIManager.m_menu_selection, out taunt_column_base, out taunt_slot)
                                    ? taunt_column_base
                                    : UIManager.m_menu_selection;
                                switch (menu_selection)
                                {
                                    case 16:
                                        if (MPAudioTaunts.AClient.initialized)
                                        {
                                            if (Input.GetKeyDown(KeyCode.Delete))
                                                MPAudioTaunts.AClient.local_taunts[taunt_slot] = new MPAudioTaunts.AudioTaunt
                                                {
                                                    hash = "EMPTY",
                                                    name = "EMPTY",
                                                    audioclip = null,
                                                    ready_to_play = false
                                                };
                                            else
                                            {
                                                // do not allow the selected audiotaunts to change after the sharing of the taunts began
                                                if (NetworkMatch.GetMatchState() != MatchState.PLAYING
                                                    & NetworkMatch.GetMatchState() != MatchState.LOBBY
                                                    & NetworkMatch.GetMatchState() != MatchState.LOBBY_LOAD_COUNTDOWN
                                                    & NetworkMatch.GetMatchState() != MatchState.LOBBY_LOADING_SCENE
                                                    & NetworkMatch.GetMatchState() != MatchState.PREGAME)
                                                {
                                                    int index = MPAudioTaunts.AClient.taunts.IndexOf(MPAudioTaunts.AClient.local_taunts[taunt_slot]);
                                                    if (MPAudioTaunts.AClient.taunts.Count > 0 & Input.inputString.Length > 0)
                                                    {
                                                        int next_index = MPAudioTaunts.AClient.GetNextIndexThatStartsWithStringSequence(0, index == -1 ? 0 : index, Input.inputString);
                                                        if (next_index != -1 & next_index != index)
                                                        {
                                                            MPAudioTaunts.AClient.local_taunts[taunt_slot] = MPAudioTaunts.AClient.taunts[next_index];
                                                            MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        break;
                                    case 1810:
                                        if (Input.GetKeyDown(KeyCode.Delete) | Controls.JustPressed(CCInput.MENU_DELETE))
                                            MPAudioTaunts.AClient.keybinds[taunt_slot] = -1;
                                        break;
                                    case 2010:
                                        if (Input.GetKeyDown(KeyCode.Delete) | Controls.JustPressed(CCInput.MENU_DELETE))
                                        {
                                            Controls.ResetControlJoy((int)CCInputExt.TAUNT_1 + taunt_slot, 0);
                                            Controls.ResetControlJoy((int)CCInputExt.TAUNT_1 + taunt_slot, 1);
                                        }
                                        break;
                                }
                                break;
                        }
                    }

                    if (MenuManager.m_menu_micro_state == 0)
                    {
                        Menus.mms_mp_general_scroll_offset = Math.Max(0, Menus.mms_mp_general_scroll_offset + MouseWheel.Step());
                        ScrollGeneralTabWithSelection();
                    }
                    else if (MenuManager.m_menu_micro_state == 3 && MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT > MPAudioTaunts.TAUNTS_MAX_VISIBLE)
                    {
                        Menus.mms_taunt_scroll_offset = Mathf.Clamp(Menus.mms_taunt_scroll_offset + MouseWheel.Step(),
                            0, MPAudioTaunts.AMOUNT_OF_TAUNTS_PER_CLIENT - MPAudioTaunts.TAUNTS_MAX_VISIBLE);
                        ScrollTauntTabWithSelection();
                    }
                    previous_selection = UIManager.m_menu_selection;
                }
                else if (menu_sub_state == MenuSubState.GET_INPUT)
                {
                    bool flag = false;
                    int menu_micro_state2 = MenuManager.m_menu_micro_state;

                    if (menu_micro_state2 == 4)
                    {
                        if (UIManager.m_menu_selection < 2000) // Keyboard bindings
                        {
                            if (Input.GetKeyDown(KeyCode.Escape))
                            {
                                MenuManager.PlaySelectSound(1f);
                                flag = true;
                            }
                            else if (Controls.DetectKBType())
                            {
                                if (Controls.m_captured_input == KeyCode.LeftCommand || Controls.m_captured_input == KeyCode.RightCommand || Controls.m_captured_input == KeyCode.LeftWindows || Controls.m_captured_input == KeyCode.RightWindows) { }
                                else
                                {
                                    if (!MPAudioTaunts.AClient.IsKeyCodeAlreadyUsed((int)Controls.m_captured_input))
                                    {
                                        MPAudioTaunts.AClient.keybinds[MPAudioTaunts.AClient.selected_audio_slot] = (int)Controls.m_captured_input;
                                        MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                        flag = true;
                                    }
                                    else
                                        GameManager.m_audio.PlayCue2D(133, 1f, 0.07f, 0.31f, false);
                                }
                            }
                        }
                        else // Joystick bindings
                        {
                            if (Input.GetKeyDown(KeyCode.Escape) || Controls.JoyButtonPressed(CCInput.PAUSE))
                            {
                                MenuManager.PlaySelectSound(1f);
                                flag = true;
                            }
                            else
                            {
                                RWInput rwi = Controls.DetectButtonOrAxis();
                                if (rwi.IsValid)
                                {
                                    Controls.SetInputJoystick(UIManager.m_menu_selection - 1949, false, rwi);
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    flag = true;
                                }
                            }
                        }

                        if (flag)
                        {
                            MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                            MenuManager.m_menu_micro_state = 3;
                            //UIManager.m_menu_selection = 2010;
                            MenuManager.SetDefaultSelection(0);
                        }
                    }
                }

            }
            else if (___m_menu_state_timer > 0.25f)
            {
                UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, UIElementType.MP_OPTIONS);
                MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                MenuManager.SetDefaultSelection(0);
            }
            else
            {
                MenuManager.m_menu_micro_state = 0;
            }

            return false;
        }

    }

    /// <summary>
    /// https://github.com/overload-development-community/olmod/issues/148
    /// </summary>
}
