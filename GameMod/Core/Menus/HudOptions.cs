using System.Reflection;
using HarmonyLib;
using Overload;

namespace GameMod {
    partial class Menus_MenuManager_HUDOptionsUpdate
    {
        private static MethodInfo _MenuManager_GoBack_Method = AccessTools.Method(typeof(MenuManager), "GoBack");
        private static MethodInfo _MenuManager_PlayHighlightSound_Method = AccessTools.Method(typeof(MenuManager), "PlayHighlightSound");
        private static FieldInfo _MenuManager_m_menu_state_timer_Field = AccessTools.Field(typeof(MenuManager), "m_menu_state_timer");

        internal static bool HUDOptionsUpdate()
        {
            MenuManager.UpdateMPStatus();
            UIManager.MouseSelectUpdate();
            MenuSubState menu_sub_state = MenuManager.m_menu_sub_state;
            if (menu_sub_state != MenuSubState.INIT)
            {
                if (menu_sub_state == MenuSubState.ACTIVE)
                {
                    UIManager.ControllerMenu();
                    if (Controls.JustPressed(CCInput.MENU_SECONDARY))
                    {
                        MenuManager.m_mp_status_minimized = !MenuManager.m_mp_status_minimized;
                        MenuManager.PlayCycleSound(1f, 1f);
                    }
                    if (Controls.JustPressed(CCInput.MENU_PGUP) || (UIManager.PushedSelect(-1) && UIManager.m_menu_selection == 198))
                    {
                        _MenuManager_PlayHighlightSound_Method.Invoke(null, new object[] { 0.4f, 0.05f });
                        MenuManager.UIPulse(1f);
                        MenuManager.m_menu_micro_state = 1 - MenuManager.m_menu_micro_state;
                    }
                    else if (Controls.JustPressed(CCInput.MENU_PGDN) || (UIManager.PushedSelect(-1) && UIManager.m_menu_selection == 199))
                    {
                        _MenuManager_PlayHighlightSound_Method.Invoke(null, new object[] { 0.4f, 0.05f });
                        MenuManager.UIPulse(1f);
                        MenuManager.m_menu_micro_state = 1 - MenuManager.m_menu_micro_state;
                    }
                    else
                    {
                        if (UIManager.PushedSelect(100) || (MenuManager.option_dir && UIManager.PushedDir()))
                        {
                            MenuManager.MaybeReverseOption();
                            int menu_selection = UIManager.m_menu_selection;
                            switch (menu_selection)
                            {
                                case 0:
                                    MenuManager.opt_hud_color = (MenuManager.opt_hud_color + 5 + UIManager.m_select_dir) % 5;
                                    UIManager.UpdateUIColors(MenuManager.opt_hud_color);
                                    Robot.GuidebotFadeAmt -= 0.01f;
                                    AutomapMarker.m_update_color = true;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 1:
                                    MenuManager.opt_hud_reticle = (MenuManager.opt_hud_reticle + 3 + UIManager.m_select_dir) % 3;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 2:
                                    MenuManager.opt_hud_weapons = (MenuManager.opt_hud_weapons + 2 + UIManager.m_select_dir) % 2;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 3:
                                    MenuManager.opt_hud_sway = (MenuManager.opt_hud_sway + 3 + UIManager.m_select_dir) % 3;
                                    GameManager.m_player_ship.ResetCameraSway(false);
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 4:
                                    GameManager.m_player_ship.ToggleCockpitVisible();
                                    if (GameManager.m_player_ship.c_player.m_cloaked)
                                    {
                                        GameManager.m_player_ship.CloakUpdateCockpit();
                                    }
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 6:
                                    MenuManager.opt_hud_banner_messages = (MenuManager.opt_hud_banner_messages + 2 + UIManager.m_select_dir) % 2;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 7:
                                    MenuManager.opt_text_for_audio = (MenuManager.opt_text_for_audio + 2 + UIManager.m_select_dir) % 2;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 8:
                                    MenuManager.opt_speedrun_timers = !MenuManager.opt_speedrun_timers;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 9:
                                    MenuManager.opt_hud_shake = (MenuManager.opt_hud_shake + 3 + UIManager.m_select_dir) % 3;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 10:
                                    MenuManager.opt_hud_flicker = (MenuManager.opt_hud_flicker + 3 + UIManager.m_select_dir) % 3;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 11:
                                    RearView.Toggle();
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 12:
                                    HUDVelocity.MenuManagerEnabled = !HUDVelocity.MenuManagerEnabled;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 13:
                                    FrameTime.mms_show_framerate = !FrameTime.mms_show_framerate;
                                    GameManager.m_display_fps = FrameTime.mms_show_framerate;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
                                    break;
                                case 14:
                                    MPScoreboards.ShowScores = !MPScoreboards.ShowScores;
                                    MenuManager.PlayCycleSound(1f, (float)UIManager.m_select_dir);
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
                            MenuManager.UnReverseOption();
                        }
                    }                    
                }
            }
            else if ((float)_MenuManager_m_menu_state_timer_Field.GetValue(null) > 0.25f)
            {
                UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, UIElementType.HUD_MENU);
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
}
