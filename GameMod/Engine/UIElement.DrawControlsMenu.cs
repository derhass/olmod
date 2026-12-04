using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Func<UIElement, MouseMovement, string> GetMouseAxisName = EngineAccess.Method<Func<UIElement, MouseMovement, string>>(typeof(UIElement), "GetMouseAxisName");
        static readonly Func<UIElement, string, string> TranslateAxisName = EngineAccess.Method<Func<UIElement, string, string>>(typeof(UIElement), "TranslateAxisName");
        static readonly Action<UIElement, Vector2, StringOffset, bool> ListControllers = EngineAccess.Method<Action<UIElement, Vector2, StringOffset, bool>>(typeof(UIElement), "ListControllers");

        public static void DrawControlsMenu(UIElement uie)
        {
            UIManager.X_SCALE = 0.11f;
            UIManager.ui_bg_dark = true;
            uie.DrawMenuBG();
            UIElement.ToolTipActive = false;
            Vector2 position = uie.m_position;
            switch (MenuManager.m_menu_micro_state)
            {
                case 0:
                    {
                        uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("CONTROL OPTIONS - GENERAL"));
                        position.y -= 186f;
                        uie.DrawMenuSeparator(position - Vector2.up * 40f);
                        uie.SelectAndDrawItem(Loc.LS("JOYSTICK/GAMEPAD OPTIONS"), position, 0, fade: false);
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("MOUSE & KEYBOARD OPTIONS"), position, 1, fade: false);
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("ADVANCED OPTIONS"), position, 8, fade: false);
                        position.y += 62f;
                        uie.SelectAndDrawStringOptionItem(Loc.LS("AUTO-LEVELING"), position, 2, MenuManager.GetOptionAutoLeveling(), Loc.LS("AUTOMATICALLY ALIGN THE SHIP'S ROLL AXIS WITH FLOORS, CEILINGS, OR WALLS"));
                        position.y += 62f;
                        uie.SelectAndDrawStringOptionItem(Loc.LS("AIM ASSIST"), position, 3, MenuManager.GetOptionAimAssist(), Loc.LS("SLIGHTLY TURN TOWARDS TARGETS WHEN AIMING AND MOVING"));
                        position.y += 62f;
                        string s2 = ((Controls.m_vibration_controller != -1) ? (Controls.m_vibration_controller + 1 + ": " + Controls.m_controllers[Controls.m_vibration_controller].name) : Loc.LS("OFF"));
                        uie.SelectAndDrawStringOptionItem(Loc.LS("VIBRATION"), position, 4, s2, string.Empty);
                        position.y += 62f;
                        uie.SelectAndDrawStringOptionItem(Loc.LS("USE MOUSE"), position, 5, MenuManager.GetMouseEnabled(), string.Empty);
                        uie.DrawMenuSeparator(position + Vector2.up * 40f);
                        uie.DrawMenuToolTip(position + Vector2.up * 40f);
                        position.x = uie.m_position.x;
                        position.y = UIManager.UI_BOTTOM - 30f;
                        uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                        break;
                    }
                case 5:
                    uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("MOUSE & KEYBOARD OPTIONS"));
                    position.y -= 248f;
                    uie.DrawMenuSeparator(position - Vector2.up * 40f);
                    uie.SelectAndDrawItem(Loc.LS("REMAP MOUSE/KEYBOARD"), position, 0, fade: false);
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE SMOOTHING"), position, 1, MenuManager.GetMouseSmooth(), Loc.LS("SMOOTHS OUT MOUSE INPUT ACROSS MULTIPLE FRAMES"));
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE LIMITING"), position, 2, MenuManager.GetMouseLimit(), Loc.LS("LIMITS THE MAXIMUM SPEED OF MOUSE TURNING"));
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("INVERT MOUSE Y"), position, 3, MenuManager.GetMouseInvert(), string.Empty);
                    position.y += 62f;
                    uie.SelectAndDrawSliderItem(Loc.LS("X SENSITIVITY"), position, 4, (float)MenuManager.opt_mouse_sens_x / 100f);
                    position.y += 62f;
                    uie.SelectAndDrawSliderItem(Loc.LS("Y SENSITIVITY"), position, 5, (float)MenuManager.opt_mouse_sens_y / 100f);
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE ROLLING"), position, 6, MenuManager.GetMouseRoll(), Loc.LS("AMOUNT OF ROLLING BASED ON MOUSE TURNING"));
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE X"), position, 8, GetMouseAxisName(uie, MenuManager.opt_mouse_x), Loc.LS("WHAT THE MOUSE X-AXIS CONTROLS"));
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE Y"), position, 9, GetMouseAxisName(uie, MenuManager.opt_mouse_y), Loc.LS("WHAT THE MOUSE Y-AXIS CONTROLS"));
                    uie.DrawMenuSeparator(position + Vector2.up * 40f);
                    uie.DrawMenuToolTip(position + Vector2.up * 40f);
                    position.y = UIManager.UI_BOTTOM - 30f;
                    uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                    break;
                case 1:
                    {
                        string s = Loc.LS("JOYSTICK/GAMEPAD OPTIONS");
                        uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), s);
                        position.y -= 124f;
                        uie.DrawMenuSeparator(position - Vector2.up * 40f);
                        uie.SelectAndDrawItem(Loc.LS("REMAP CONTROLLER"), position, 0, fade: false);
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("INVERT CONTROLLER Y"), position, 1, fade: false);
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("CONTROLLER AXIS SETTINGS"), position, 2, Controls.GetNextControllerWithAxes(-1) == -1);
                        position.y += 62f;
                        uie.SelectAndDrawStringOptionItem(Loc.LS("PRIMARY CONTROLLER"), position, 3, Controls.GetPrimaryControllerNewName(), Loc.LS("SPECIFY THE CONTROLLER USED FOR MENUS & DEFAULTS"));
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("APPLY PRIMARY CHANGE"), position, 4, Controls.m_primary_controller_new == Controls.m_primary_controller);
                        uie.DrawMenuSeparator(position + Vector2.up * 40f);
                        uie.DrawMenuToolTip(position + Vector2.up * 40f);
                        position.y = UIManager.UI_BOTTOM - 30f;
                        uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                        break;
                    }
                case 2:
                    uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("CONTROL OPTIONS - ADVANCED"));
                    Menus_UIElement_DrawControlsMenu.DrawAdvancedOptions(uie, position);
                    break;
                case 6:
                    {
                        uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("CONTROLLER AXIS SETTINGS"));
                        Controller controller = Controls.m_controllers[MenuManager.m_calibration_current_controller];
                        if (!controller.isConnected)
                        {
                            uie.DrawStringLarge(Loc.LS("CONTROLLER DISCONNECTED"), position, 1f, StringOffset.CENTER, UIManager.m_col_ui0, 1f);
                        }
                        else
                        {
                            position.y = -230f;
                            uie.DrawMenuSeparator(position - Vector2.up * 40f);
                            uie.SelectAndDrawStringOptionItem(Loc.LS("CONTROLLER"), position, 0, MenuManager.m_calibration_current_controller + 1 + ": " + controller.name, Loc.LS("CONTROLLER TO BE CALIBRATED"));
                            position.y += 62f;
                            uie.SelectAndDrawStringOptionItem(Loc.LS("AXIS"), position, 1, MenuManager.m_calibration_current_axis + ": " + TranslateAxisName(uie, controller.m_joystick.AxisElementIdentifiers[MenuManager.m_calibration_current_axis].name), Loc.LS("AXIS TO BE CALIBRATED"));
                            position.y += 71f;
                            uie.SelectAndDrawItem(Loc.LS("SET DEFAULT CALIBRATION"), position, 5, fade: false);
                            uie.DrawStringSmall(string.Format(Loc.LS("CURRENT SETTINGS:  MIN {0}  MAX {1}  ZERO {2}"), controller.GetAxisMin(MenuManager.m_calibration_current_axis).ToString("F2"), controller.GetAxisMax(MenuManager.m_calibration_current_axis).ToString("F2"), controller.GetAxisZero(MenuManager.m_calibration_current_axis).ToString("F2")), position - Vector2.up * 35f, 0.5f, StringOffset.CENTER, UIManager.m_col_ui1, 1f);
                            position.y += 62f;
                            Vector2 calibratePosition = position;
                            JoystickCurveEditor.DrawEditCurveOption(uie, ref position);
                            uie.SelectAndDrawItem(Loc.LS("CALIBRATE"), calibratePosition, 2, fade: false);
                            position.y += 93f;
                            Controllers.DrawItem(uie, ref position);
                            uie.SelectAndDrawItem(Loc.LS("APPLY TO ALL AXES"), position, 6, fade: false);
                            if (UIManager.m_menu_selection == 6)
                            {
                                UIElement.ToolTipTitle = Loc.LS("APPLY TO ALL AXES");
                                UIElement.ToolTipDescription = Loc.LS("APPLY SENSITIVITY AND DEADZONE SETTINGS TO ALL AXES");
                                UIElement.ToolTipActive = true;
                            }
                            uie.DrawMenuSeparator(position + Vector2.up * 40f);
                            uie.DrawMenuToolTip(position + Vector2.up * 40f);
                        }
                        position.y = UIManager.UI_BOTTOM - 30f;
                        uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                        break;
                    }
                case 9:
                    {
                        uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("CALIBRATING"));
                        Controller controller = Controls.m_controllers[MenuManager.m_calibration_current_controller];
                        position.y = -135f;
                        uie.DrawMenuSeparator(position - Vector2.up * 40f);
                        uie.DrawLabelSmall(position, controller.name, 300f);
                        position.y += 40f;
                        uie.DrawStringLarge(Loc.LS("AXIS:") + " " + TranslateAxisName(uie, controller.m_joystick.AxisElementIdentifiers[MenuManager.m_calibration_current_axis].name), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui0, 1f);
                        position.y += 75f;
                        UIManager.DrawQuadUI(position - Vector2.up * 20f, 400f, 1.2f, UIManager.m_col_ui0, uie.m_alpha, 20);
                        UIManager.DrawQuadUI(position + Vector2.up * 20f, 400f, 1.2f, UIManager.m_col_ui0, uie.m_alpha, 20);
                        if (MenuManager.m_calibration_step != 10)
                        {
                            uie.DrawStringLarge(Loc.LS("AXIS POSITION:") + " " + controller.m_joystick.GetAxisRaw(MenuManager.m_calibration_current_axis).ToString("F2"), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui4, 1f);
                        }
                        else
                        {
                            uie.DrawStringLarge(Loc.LS("CALIBRATION ERROR"), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui4, 1f);
                        }
                        switch (MenuManager.m_calibration_step)
                        {
                            case 0:
                            case 1:
                            case 2:
                                {
                                    int calibration_step = MenuManager.m_calibration_step;
                                    position.y += 75f;
                                    UIManager.DrawQuadUI(position + Vector2.up * (40f * (float)calibration_step), 600f, 17f, UIManager.m_col_ub2, uie.m_alpha * 0.5f, 20);
                                    uie.DrawStringLarge(string.Format(Loc.LS("MOVE AXIS TO LOWEST POSITION AND PRESS {0}"), ScriptTutorialMessage.ControlString(CCInput.MENU_SELECT)), position, 0.4f, StringOffset.CENTER, (calibration_step != 0) ? UIManager.m_col_ub2 : UIManager.m_col_ui4, 1f);
                                    position.y += 40f;
                                    uie.DrawStringLarge(string.Format(Loc.LS("MOVE AXIS TO HIGHEST POSITION AND PRESS {0}"), ScriptTutorialMessage.ControlString(CCInput.MENU_SELECT)), position, 0.4f, StringOffset.CENTER, (calibration_step != 1) ? UIManager.m_col_ub2 : UIManager.m_col_ui4, 1f);
                                    position.y += 40f;
                                    uie.DrawStringLarge(string.Format(Loc.LS("MOVE AXIS TO NEUTRAL POSITION AND PRESS {0}"), ScriptTutorialMessage.ControlString(CCInput.MENU_SELECT)), position, 0.4f, StringOffset.CENTER, (calibration_step != 2) ? UIManager.m_col_ub2 : UIManager.m_col_ui4, 1f);
                                    uie.DrawMenuSeparator(position + Vector2.up * 40f);
                                    break;
                                }
                            case 10:
                                position.y += 75f;
                                uie.DrawStringLarge(Loc.LS("INVALID VALUE: MAX MUST BE GREATER THAN MIN"), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui0, 1f);
                                position.y += 40f;
                                uie.DrawStringLarge(Loc.LS("AND ZERO MUST BE BETWEEN MIN AND MAX"), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui0, 1f);
                                position.y += 40f;
                                UIManager.DrawQuadUI(position, 600f, 17f, UIManager.m_col_ub2, uie.m_alpha * 0.5f, 20);
                                uie.DrawStringLarge(string.Format(Loc.LS("PRESS {0} TO CONTINUE"), ScriptTutorialMessage.ControlString(CCInput.MENU_SELECT)), position, 0.4f, StringOffset.CENTER, UIManager.m_col_ui4, 1f);
                                uie.DrawMenuSeparator(position + Vector2.up * 40f);
                                break;
                        }
                        break;
                    }
                case 7:
                case 8:
                    position.y = UIManager.UI_TOP + 20f;
                    uie.DrawStringSmall(ScriptTutorialMessage.ControlString(CCInput.MENU_DELETE) + " - " + Loc.LS("RESET CONTROL"), position, 0.5f, StringOffset.CENTER, UIManager.m_col_ui2, 1f);
                    if (MenuManager.control_remap_page2)
                    {
                        position.x = -300f;
                        position.y = -300f;
                        CCInput cCInput2 = CCInput.TOGGLE_HUD;
                        for (int m = 23; m <= (int)cCInput2; m++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)m), position, m);
                            position.y += 48f;
                        }
                        Menus_UIElement_DrawControlsMenu.DrawAdditionalBindings(uie, position, true);
                        position.x = 300f;
                        position.y = -300f;
                        for (int n = 33; n < 45; n++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)n), position, n);
                            position.y += 48f;
                        }
                    }
                    else
                    {
                        position.x = -300f;
                        position.y = -300f;
                        for (int num = 0; num < 12; num++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)num), position, num);
                            position.y += 48f;
                        }
                        position.x = 300f;
                        position.y = -300f;
                        for (int num2 = 12; num2 < 23; num2++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)num2), position, num2);
                            position.y += 48f;
                        }
                        int primary_controller = Controls.m_primary_controller;
                        uie.SelectAndDrawHalfItem(Loc.LS("GAMEPAD DEFAULT") + ((primary_controller != -1) ? (" J" + (primary_controller + 1)) : string.Empty), position - Vector2.right * 125f, 101, primary_controller == -1);
                        uie.SelectAndDrawHalfItem(Loc.LS("JOYSTICK DEFAULT") + ((primary_controller != -1) ? (" J" + (primary_controller + 1)) : string.Empty), position + Vector2.right * 125f, 103, primary_controller == -1);
                    }
                    position.x = 300f;
                    position.y = 288f;
                    uie.SelectAndDrawItem(Loc.LS("CLEAR ALL"), position, 104, fade: false);
                    position.x = -300f;
                    uie.SelectAndDrawItem((!MenuManager.control_remap_page2) ? Loc.LS("ADDITIONAL CONTROLS") : Loc.LS("MAIN CONTROLS"), position, 105, fade: false);
                    position.y = -332f;
                    position.x = -565f;
                    ListControllers(uie, position, StringOffset.LEFT, true);
                    position.y = -332f;
                    position.x = 565f;
                    ListControllers(uie, position, StringOffset.RIGHT, false);
                    if (MenuManager.m_menu_micro_state == 8)
                    {
                        position = uie.m_position;
                        UIManager.DrawQuadUI(position, 1200f, 400f, UIManager.m_col_black, 1f, 22);
                        UIManager.DrawQuadUI(position, 1200f, 54f, UIManager.m_col_ub2, 1f, 13);
                        UIManager.DrawQuadUI(position - Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                        UIManager.DrawQuadUI(position + Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                        uie.DrawLabelSmallBright(position - Vector2.up * 25f, Loc.LS("PRESS A BUTTON TO ASSIGN"));
                        Color c2 = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.5f * UIElement.FLICKER));
                        uie.DrawStringSmall(MenuManager.control_remap_name, position + Vector2.up * 17f, 1f, StringOffset.CENTER, c2, 1f);
                    }
                    position.y = UIManager.UI_BOTTOM - 30f;
                    position.x = 0f;
                    uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                    break;
                case 3:
                case 4:
                    position.y = UIManager.UI_TOP + 20f;
                    uie.DrawStringSmall(ScriptTutorialMessage.ControlString(CCInput.MENU_DELETE) + " - " + Loc.LS("RESET CONTROL"), position, 0.5f, StringOffset.CENTER, UIManager.m_col_ui2, 1f);
                    if (MenuManager.control_remap_page2)
                    {
                        position.x = -300f;
                        position.y = -300f;
                        CCInput cCInput = CCInput.TOGGLE_HUD;
                        for (int i = 23; i <= (int)cCInput; i++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)i), position, i, joystick: false);
                            position.y += 48f;
                        }
                        Menus_UIElement_DrawControlsMenu.DrawAdditionalBindings(uie, position, false);
                        position.x = 300f;
                        position.y = -300f;
                        for (int j = 33; j < 45; j++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)j), position, j, joystick: false);
                            position.y += 48f;
                        }
                    }
                    else
                    {
                        position.x = -300f;
                        position.y = -300f;
                        for (int k = 0; k < 12; k++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)k), position, k, joystick: false);
                            position.y += 48f;
                        }
                        position.x = 300f;
                        position.y = -300f;
                        for (int l = 12; l < 23; l++)
                        {
                            uie.SelectAndDrawControlOption(Controls.GetInputName((CCInput)l), position, l, joystick: false);
                            position.y += 48f;
                        }
                        uie.SelectAndDrawHalfItem(Loc.LS("MOUSE + KB DEFAULT"), position - Vector2.right * 125f, 101, fade: false);
                        uie.SelectAndDrawHalfItem(Loc.LS("KB ONLY DEFAULT"), position + Vector2.right * 125f, 102, fade: false);
                    }
                    position.x = 300f;
                    position.y = 288f;
                    uie.SelectAndDrawItem(Loc.LS("CLEAR ALL"), position, 103, fade: false);
                    position.x = -300f;
                    uie.SelectAndDrawItem((!MenuManager.control_remap_page2) ? Loc.LS("ADDITIONAL CONTROLS") : Loc.LS("MAIN CONTROLS"), position, 105, fade: false);
                    if (MenuManager.m_menu_micro_state == 4)
                    {
                        position = uie.m_position;
                        UIManager.DrawQuadUI(position, 1200f, 400f, UIManager.m_col_black, 1f, 22);
                        UIManager.DrawQuadUI(position, 1200f, 54f, UIManager.m_col_ub2, 1f, 13);
                        UIManager.DrawQuadUI(position - Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                        UIManager.DrawQuadUI(position + Vector2.up * 50f, 1200f, 2f, UIManager.m_col_ui4, 1f, 4);
                        uie.DrawLabelSmallBright(position - Vector2.up * 25f, Loc.LS("PRESS A BUTTON TO ASSIGN"));
                        Color c = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6, UnityEngine.Random.Range(0f, 0.5f * UIElement.FLICKER));
                        uie.DrawStringSmall(MenuManager.control_remap_name, position + Vector2.up * 17f, 1f, StringOffset.CENTER, c, 1f);
                    }
                    position.y = UIManager.UI_BOTTOM - 30f;
                    position.x = 0f;
                    uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
                    break;
            }
            uie.MaybeShowMpStatus();
        }
    }
}
