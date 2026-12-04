using System.Linq;
using Overload;
using UnityEngine;

namespace GameMod {
    public static class Menus
    {
        //public static MenuState msServerBrowser = (MenuState)75;
        //public static MenuState msLagCompensation = (MenuState)76;
        //public static MenuState msTeamColors = (MenuState)79;
        //public static UIElementType uiServerBrowser = (UIElementType)89;
        //public static UIElementType uiLagCompensation = (UIElementType)90;
        //public static UIElementType uiTeamColors = (UIElementType)93;

        public static int mms_mp_general_scroll_offset = 0;
        public static int mms_taunt_scroll_offset = 0;
        public const int SCROLL_ELEMENT_PAGE_VISIBLE_ROWS = 10;

        public static void DrawScrollbar(UIElement uie, ref int scroll_offset, ref bool dragging, float scrollbar_center_x, float first_row_y, float row_pitch, int visible_rows, int total_rows)
        {
            int max_scroll_offset = total_rows - visible_rows;
            float track_top_y = first_row_y - 10f;
            float track_bottom_y = first_row_y + (visible_rows - 1) * row_pitch + 10f;
            float track_height = track_bottom_y - track_top_y;
            float thumb_height = track_height * visible_rows / total_rows;

            bool mouse_on_track = Mathf.Abs(UIManager.m_mouse_pos.x - scrollbar_center_x) <= 14f
                && UIManager.m_mouse_pos.y >= track_top_y - 6f && UIManager.m_mouse_pos.y <= track_bottom_y + 6f;
            if (Input.GetMouseButtonDown(0) && mouse_on_track)
                dragging = true;
            if (!Input.GetMouseButton(0))
                dragging = false;
            if (dragging)
            {
                float drag_range = track_height - thumb_height;
                float drag_fraction = drag_range > 0f ? Mathf.Clamp01((UIManager.m_mouse_pos.y - track_top_y - thumb_height * 0.5f) / drag_range) : 0f;
                scroll_offset = Mathf.RoundToInt(drag_fraction * max_scroll_offset);
            }

            Vector2 track_center = new Vector2(scrollbar_center_x, (track_top_y + track_bottom_y) * 0.5f);
            UIManager.DrawQuadUI(track_center, 6f, track_height * 0.5f + 4f, UIManager.m_col_ub0, uie.m_alpha * 0.1f, 12);
            UIManager.DrawQuadUI(track_center, 1.2f, track_height * 0.5f, UIManager.m_col_ui0, uie.m_alpha * 0.5f, 12);

            float thumb_top_y = track_top_y + scroll_offset * (track_height - thumb_height) / max_scroll_offset;
            Vector2 thumb_center = new Vector2(scrollbar_center_x, thumb_top_y + thumb_height * 0.5f);
            Color thumb_color = (dragging || mouse_on_track)
                ? Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.2f * UIElement.FLICKER))
                : UIManager.m_col_ui2;
            UIManager.DrawQuadUIInner(thumb_center, 5f, thumb_height * 0.5f, thumb_color, uie.m_alpha, 11, 0.75f);
        }

        /// <summary>
        /// Add Rear View, Ship Velocity, Frame Rate options to Options -> Cockpit & HUD Options
        /// </summary>
        internal static bool DrawHUDMenu(UIElement __instance)
        {
            UIManager.ui_bg_dark = true;
            Vector2 position = __instance.m_position;
            __instance.DrawMenuBG();
            UIElement.ToolTipActive = false;
            __instance.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("COCKPIT & HUD OPTIONS"), 265f);
            position.y -= 296f;
            __instance.DrawMenuSeparator(position);
            position.y += 40f;

            switch (MenuManager.m_menu_micro_state)
            {
                case 0:
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("UI PRIMARY COLOR"), position, 0, MenuManager.GetHUDColor(), string.Empty, 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("CAMERA SHAKE"), position, 9, MenuManager.GetHUDShake(), string.Empty, 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SCREEN FLICKER"), position, 10, MenuManager.GetHUDFlicker(), string.Empty, 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("RETICLE STYLE"), position, 1, MenuManager.GetHUDReticle(), string.Empty, 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("HUD RIGHT SIDE DISPLAY"), position, 2, MenuManager.GetHUDWeapons(), Loc.LS("SWAP WEAPONS TO THE RIGHT SIDE (BEST FOR GAMEPAD CONTROLS)"), 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW LARGE BANNER MESSAGES"), position, 6, MenuManager.GetHUDBannerMessages(), Loc.LS("DISPLAY LARGE BANNER MESSAGES IN CENTER OF SCREEN"), 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW TEXT FOR AUDIO MESSAGES"), position, 7, MenuManager.GetTextForAudio(), Loc.LS("DISPLAYS ENGLISH TEXT FOR COMM AND LOG AUDIO MESSAGES"), 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("COCKPIT SWAY"), position, 3, MenuManager.GetHUDSway(), Loc.LS("ADD MOTION TO COCKPIT WHEN MOVING"), 1.5f, false);
                    
                    break;
                case 1:
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW SPEEDRUN TIMERS"), position, 8, (!MenuManager.opt_speedrun_timers) ? Loc.LS("NO") : Loc.LS("YES"), Loc.LS("SHOW CURRENT LEVEL AND MISSION TIME ON HUD"), 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW REAR VIEW CAMERA"), position, 11, RearView.MenuManagerEnabled ? "ON" : "OFF", "SHOW REAR VIEW CAMERA ON HUD", 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW SHIP VELOCITY"), position, 12, HUDVelocity.MenuManagerEnabled ? "ON" : "OFF", "SHOW SHIP VELOCITY ON HUD", 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW FRAME RATE"), position, 13, FrameTime.mms_show_framerate ? "ON" : "OFF", "SHOW FRAME RATE ON HUD (FPS)", 1.5f, false);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SHOW SCORES ON HUD"), position, 14, MPScoreboards.ShowScores ? "ON" : "OFF", "SHOW SCORES NEXT TO PLAYER NAMES ON HUD IN MULTIPLAYER", 1.5f, false);

                    break;
                default:
                    break;
            }

            position.y = UIManager.UI_BOTTOM - 180f;
            __instance.DrawMenuSeparator(position + Vector2.up * 40f);
            __instance.DrawMenuToolTip(position + Vector2.up * 40f, 15f);
            __instance.DrawPageControls(position + Vector2.up * 85f, string.Format(Loc.LS("PAGE {0} OF {1}"), MenuManager.m_menu_micro_state + 1, 2), true, true, false, false, 420, 302, false);
            position.y = UIManager.UI_BOTTOM - 30f;
            __instance.SelectAndDrawItem(Loc.LS("BACK"), position, 100, false, 1f, 0.75f);
            __instance.MaybeShowMpStatus();

            return false;
        }

        // Fix next/previous resolution buttons.
        internal static bool SelectNextResolution() {
            var resolutions = Screen.resolutions.Where(r => r.width >= 800 && r.height >= 540).Select(r => new Resolution { width = r.width, height = r.height }).Distinct().ToList();

            resolutions.Sort((a, b) => {
                return a.width == b.width ? a.height - b.height : a.width - b.width;
            });

            var index = resolutions.IndexOf(new Resolution { width = MenuManager.m_resolution_width, height = MenuManager.m_resolution_height });

            if (index == -1) {
                index = resolutions.Count() - 1;
            } else if (UIManager.m_select_dir > 0) {
                index++;
                if (index >= resolutions.Count()) {
                    index = 0;
                }
            } else {
                index--;
                if (index < 0) {
                    index = resolutions.Count() - 1;
                }
            }

            MenuManager.m_resolution_width = resolutions[index].width;
            MenuManager.m_resolution_height = resolutions[index].height;

            return false;
        }

    }
}
