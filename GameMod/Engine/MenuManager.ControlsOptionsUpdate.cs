using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class MenuManagerOverride
    {
        static readonly Action GoBack = EngineAccess.Method<Action>(typeof(MenuManager), "GoBack");
        static readonly Func<float> get_m_menu_state_timer = EngineAccess.StaticGetter<float>(typeof(MenuManager), "m_menu_state_timer");
        static readonly Func<float> get_m_calibration_axis_min = EngineAccess.StaticGetter<float>(typeof(MenuManager), "m_calibration_axis_min");
        static readonly Action<float> set_m_calibration_axis_min = EngineAccess.StaticSetter<float>(typeof(MenuManager), "m_calibration_axis_min");
        static readonly Func<float> get_m_calibration_axis_max = EngineAccess.StaticGetter<float>(typeof(MenuManager), "m_calibration_axis_max");
        static readonly Action<float> set_m_calibration_axis_max = EngineAccess.StaticSetter<float>(typeof(MenuManager), "m_calibration_axis_max");

        public static void ControlsOptionsUpdate()
        {
            MenuManager.UpdateMPStatus();
            if (MenuManager.m_menu_sub_state != MenuSubState.BACK)
            {
                UIManager.MouseSelectUpdate();
            }
            switch (MenuManager.m_menu_sub_state)
            {
                case MenuSubState.INIT:
                    if (get_m_menu_state_timer() > 0.25f)
                    {
                        UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, UIElementType.CONTROLS_MENU);
                        MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                        MenuManager.m_menu_micro_state = MenuManager.control_options_next_micro_state;
                        MenuManager.SetDefaultSelection(MenuManager.control_options_next_selection);
                    }
                    break;
                case MenuSubState.ACTIVE:
                    UIManager.ControllerMenu();
                    if (Controls.JustPressed(CCInput.MENU_SECONDARY))
                    {
                        MenuManager.m_mp_status_minimized = !MenuManager.m_mp_status_minimized;
                        MenuManager.PlayCycleSound();
                    }
                    if (Controls.JustPressed(CCInput.MENU_DELETE) && UIManager.m_menu_selection > -1 && UIManager.m_menu_selection < 100)
                    {
                        switch (MenuManager.m_menu_micro_state)
                        {
                            case 7:
                                Menus_MenuManager_ControlsOptionsUpdate.ResetControlJoy(UIManager.m_menu_selection % 50, (UIManager.m_menu_selection >= 50) ? 1 : 0);
                                MenuManager.PlayCycleSound(0.8f, -2f);
                                break;
                            case 3:
                                Menus_MenuManager_ControlsOptionsUpdate.ResetControlKB(UIManager.m_menu_selection % 50, (UIManager.m_menu_selection >= 50) ? 1 : 0);
                                MenuManager.PlayCycleSound(0.8f, -2f);
                                break;
                        }
                    }
                    if (!UIManager.PushedSelect(100) && (!MenuManager.option_dir || !UIManager.PushedDir()) && !UIManager.SliderMouseDown())
                    {
                        break;
                    }
                    MenuManager.MaybeReverseOption();
                    Menus_MenuManager_ControlsOptionsUpdate.ProcessAdvancedOptions();
                    switch (MenuManager.m_menu_micro_state)
                    {
                        case 0:
                            switch (UIManager.m_menu_selection)
                            {
                                case 0:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_JOYSTICK);
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 1:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_MOUSE);
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 8:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_ADVANCED);
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 2:
                                    MenuManager.SetAutoLevel((MenuManager.opt_auto_leveling + 4 + UIManager.m_select_dir) % 4);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 3:
                                    MenuManager.SetAimAssist((MenuManager.opt_aim_assist + 3 + UIManager.m_select_dir) % 3);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 4:
                                    Controls.m_vibration_controller = ((UIManager.m_select_dir != 1) ? Controls.GetPrevControllerWithVibration(Controls.m_vibration_controller) : Controls.GetNextControllerWithVibration(Controls.m_vibration_controller));
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 5:
                                    MenuManager.SetUseMouse((MenuManager.opt_use_mouse + 2 + UIManager.m_select_dir) % 2);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 100:
                                    GoBack();
                                    MenuManager.control_options_next_selection = 0;
                                    MenuManager.control_options_next_micro_state = 0;
                                    UIManager.DestroyAll();
                                    MenuManager.PlaySelectSound();
                                    break;
                            }
                            break;
                        case 1:
                            switch (UIManager.m_menu_selection)
                            {
                                case 0:
                                    MenuManager.SwitchMicroState(ControlsMicroState.JOYSTICK_REMAP);
                                    MenuManager.control_remap_page2 = false;
                                    Controls.ApplyPrimaryControllerNew();
                                    MenuManager.control_options_next_selection = 100;
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 1:
                                    Controls.InvertJoyY();
                                    MenuManager.PopupMessage(Loc.LS("INVERTED Y-AXIS ON STICK CONTROLS"), string.Empty, -300f);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 2:
                                    MenuManager.m_calibration_current_controller = Controls.GetNextControllerWithAxes(-1);
                                    MenuManager.m_calibration_current_axis = 0;
                                    MenuManager.SwitchMicroState(ControlsMicroState.JOYSTICK_AXES);
                                    Controls.ApplyPrimaryControllerNew();
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 3:
                                    if (Controls.GetNumConnectedControlers() > 1)
                                    {
                                        Controls.CyclePrimaryControllerNew(UIManager.m_select_dir);
                                        MenuManager.PlaySelectSound();
                                    }
                                    break;
                                case 4:
                                    Controls.ApplyPrimaryControllerNew();
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 100:
                                    Controls.ApplyPrimaryControllerNew();
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_GENERAL);
                                    MenuManager.PlaySelectSound();
                                    break;
                            }
                            break;
                        case 2:
                            switch (UIManager.m_menu_selection)
                            {
                                case 0:
                                    JoystickRotationFix.ProcessTurnRampModeButtonPress();
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 1:
                                    MenuManager.SetJoySpeed((MenuManager.opt_joy_speed + 8 + UIManager.m_select_dir) % 8);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 4:
                                    MenuManager.SetJoySpeedRoll((MenuManager.opt_joy_speed_roll + 8 + UIManager.m_select_dir) % 8);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 5:
                                    MenuManager.SetJoyRamp((MenuManager.opt_joy_ramp + 4 + UIManager.m_select_dir) % 4);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 6:
                                    MenuManager.SetTurnSpeedLimit((MenuManager.opt_turn_speed_limit + 5 - UIManager.m_select_dir) % 5);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 2:
                                    if (UIManager.m_select_dir > 0)
                                    {
                                        MenuManager.opt_trichord = (MenuManager.opt_trichord + 1) % PlayerShip.NumTCSettings;
                                        if (MenuManager.opt_trichord == 0)
                                        {
                                            MenuManager.opt_trichord = 1;
                                        }
                                    }
                                    else
                                    {
                                        MenuManager.opt_trichord = (MenuManager.opt_trichord + 3) % PlayerShip.NumTCSettings;
                                        if (MenuManager.opt_trichord == 0)
                                        {
                                            MenuManager.opt_trichord = 3;
                                        }
                                    }
                                    MenuManager.SetTrichord(MenuManager.opt_trichord);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 3:
                                    MenuManager.opt_smash_combo = (MenuManager.opt_smash_combo + 4 + UIManager.m_select_dir) % 4;
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 7:
                                    MenuManager.opt_kb_ramping = (MenuManager.opt_kb_ramping + 4 + UIManager.m_select_dir) % 4;
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 8:
                                    MenuManager.SetInvertSlide(!MenuManager.opt_invert_slide_modifier);
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 100:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_GENERAL);
                                    MenuManager.PlaySelectSound();
                                    break;
                            }
                            break;
                        case 5:
                            switch (UIManager.m_menu_selection)
                            {
                                case 0:
                                    MenuManager.SwitchMicroState(ControlsMicroState.KEYBOARD_REMAP);
                                    MenuManager.control_remap_page2 = false;
                                    MenuManager.PlaySelectSound();
                                    MenuManager.control_options_next_selection = 100;
                                    break;
                                case 1:
                                    MenuManager.SetMouseSmooth((MenuManager.opt_mouse_smooth + 4 + UIManager.m_select_dir) % 4);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 2:
                                    MenuManager.SetMouseLimit((MenuManager.opt_mouse_limit + 7 + UIManager.m_select_dir) % 7);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 3:
                                    MenuManager.SetInvertMouse((MenuManager.opt_invert_mouse + 2 + UIManager.m_select_dir) % 2);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 4:
                                    if (UIManager.m_menu_use_mouse)
                                    {
                                        if (UIElement.SliderValid)
                                        {
                                            MenuManager.SetMouseSensX((int)(UIElement.SliderPos * 100f));
                                            if (Input.GetMouseButtonDown(0))
                                            {
                                                MenuManager.PlayCycleSound(1f, UIElement.SliderPos * 5f - 3f);
                                            }
                                        }
                                    }
                                    else
                                    {
                                        MenuManager.SetMouseSensX(MenuManager.AdjustSensitivity(UIManager.m_select_dir, MenuManager.opt_mouse_sens_x));
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    }
                                    break;
                                case 5:
                                    if (UIManager.m_menu_use_mouse)
                                    {
                                        if (UIElement.SliderValid)
                                        {
                                            MenuManager.SetMouseSensY((int)(UIElement.SliderPos * 100f));
                                            if (Input.GetMouseButtonDown(0))
                                            {
                                                MenuManager.PlayCycleSound(1f, UIElement.SliderPos * 5f - 3f);
                                            }
                                        }
                                    }
                                    else
                                    {
                                        MenuManager.SetMouseSensY(MenuManager.AdjustSensitivity(UIManager.m_select_dir, MenuManager.opt_mouse_sens_y));
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    }
                                    break;
                                case 6:
                                    MenuManager.SetMouseRoll((MenuManager.opt_mouse_roll + 4 + UIManager.m_select_dir) % 4);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 8:
                                    MenuManager.SetUseMouseX((MouseMovement)((int)(MenuManager.opt_mouse_x + 4 + UIManager.m_select_dir) % 4));
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 9:
                                    MenuManager.SetUseMouseY((MouseMovement)((int)(MenuManager.opt_mouse_y - 3 + 4 + UIManager.m_select_dir) % 4 + 3));
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    break;
                                case 100:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_GENERAL, 1);
                                    MenuManager.PlaySelectSound();
                                    break;
                            }
                            break;
                        case 6:
                            {
                                MenuManager.m_calibration_step = -1;
                                Controller controller2 = Controls.m_controllers[MenuManager.m_calibration_current_controller];
                                Controllers.PatchMenu();
                                switch (UIManager.m_menu_selection)
                                {
                                    case 0:
                                        {
                                            int num = ((UIManager.m_select_dir != 1) ? Controls.GetPrevControllerWithAxes(MenuManager.m_calibration_current_controller) : Controls.GetNextControllerWithAxes(MenuManager.m_calibration_current_controller));
                                            if (num != -1)
                                            {
                                                AxisCountFix.MaybeAdjustAxisSelection(num);
                                                MenuManager.m_calibration_current_controller = num;
                                            }
                                            MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                            break;
                                        }
                                    case 1:
                                        MenuManager.m_calibration_current_axis = (MenuManager.m_calibration_current_axis + controller2.m_joystick.axisCount + UIManager.m_select_dir) % controller2.m_joystick.axisCount;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        Debug.Log("Axis " + MenuManager.m_calibration_current_axis + " enabled: " + Controls.m_controllers[MenuManager.m_calibration_current_controller].m_joystick.calibrationMap.GetAxis(MenuManager.m_calibration_current_axis).enabled);
                                        break;
                                    case 2:
                                        MenuManager.m_calibration_step = 0;
                                        Controls.DisableAxis(MenuManager.m_calibration_current_controller, MenuManager.m_calibration_current_axis);
                                        MenuManager.m_menu_micro_state = 9;
                                        MenuManager.m_menu_sub_state = MenuSubState.CALIBRATE;
                                        MenuManager.PlaySelectSound();
                                        break;
                                    case 3:
                                        controller2.SetAxisSensitivity(MenuManager.m_calibration_current_axis, (controller2.GetAxisSensitivity(MenuManager.m_calibration_current_axis) + 5 + UIManager.m_select_dir) % 5);
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 4:
                                        controller2.SetAxisDeadzone(MenuManager.m_calibration_current_axis, (controller2.GetAxisDeadzone(MenuManager.m_calibration_current_axis) + 5 + UIManager.m_select_dir) % 5);
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 5:
                                        controller2.ResetAxisCalibration(MenuManager.m_calibration_current_axis);
                                        Controllers.ReapplyAxisSettings();
                                        MenuManager.PlaySelectSound();
                                        break;
                                    case 6:
                                        controller2.SetAxisSensitivity(-1, controller2.GetAxisSensitivity(MenuManager.m_calibration_current_axis));
                                        controller2.SetAxisDeadzone(-1, controller2.GetAxisDeadzone(MenuManager.m_calibration_current_axis));
                                        Controllers.SetAxisDeadzone(MenuManager.m_calibration_current_controller, -1, Controllers.m_menu_deadzone);
                                        MenuManager.PlaySelectSound();
                                        break;
                                    case 100:
                                        MenuManager.SwitchMicroState(ControlsMicroState.MAIN_JOYSTICK, 2);
                                        MenuManager.PlaySelectSound();
                                        break;
                                }
                                break;
                            }
                        case 7:
                            switch (UIManager.m_menu_selection)
                            {
                                default:
                                    MenuManager.m_menu_micro_state = 8;
                                    MenuManager.m_menu_sub_state = MenuSubState.GET_INPUT;
                                    MenuManager.control_remap_alt = UIManager.m_menu_selection >= 50;
                                    MenuManager.control_remap_index = UIManager.m_menu_selection % 50;
                                    MenuManager.control_remap_name = Controls.GetInputName((CCInput)MenuManager.control_remap_index);
                                    Menus_MenuManager_ControlsOptionsUpdate.AdjustRemapValues();
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 101:
                                    Controls.SetDefaultsPrimaryControllerEmptySlot(gamepad: true);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 103:
                                    Controls.SetDefaultsPrimaryControllerEmptySlot(gamepad: false);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 104:
                                    Controls.ClearAllJoysticks();
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 105:
                                    MenuManager.control_remap_page2 = !MenuManager.control_remap_page2;
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 100:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_JOYSTICK);
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 97:
                                    break;
                            }
                            break;
                        case 3:
                            switch (UIManager.m_menu_selection)
                            {
                                default:
                                    MenuManager.m_menu_micro_state = 4;
                                    MenuManager.m_menu_sub_state = MenuSubState.GET_INPUT;
                                    MenuManager.control_remap_alt = UIManager.m_menu_selection >= 50;
                                    MenuManager.control_remap_index = UIManager.m_menu_selection % 50;
                                    MenuManager.control_remap_name = Controls.GetInputName((CCInput)MenuManager.control_remap_index);
                                    Menus_MenuManager_ControlsOptionsUpdate.AdjustRemapValues();
                                    MenuManager.PlaySelectSound();
                                    break;
                                case 101:
                                    Controls.SetKBMouseDefaults();
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 102:
                                    Controls.SetKBMouseDefaults(kb_only: true);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 103:
                                    Controls.ClearKBMouse();
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 105:
                                    MenuManager.control_remap_page2 = !MenuManager.control_remap_page2;
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    MenuManager.UIPulse();
                                    break;
                                case 100:
                                    MenuManager.SwitchMicroState(ControlsMicroState.MAIN_MOUSE);
                                    MenuManager.PlaySelectSound();
                                    break;
                            }
                            break;
                    }
                    MenuManager.UnReverseOption();
                    break;
                case MenuSubState.CALIBRATE:
                    if (!UIManager.PushedSelectSpecial(0, 100))
                    {
                        break;
                    }
                    switch (UIManager.m_menu_selection)
                    {
                        case 0:
                            {
                                Controller controller = Controls.m_controllers[MenuManager.m_calibration_current_controller];
                                Controllers.PatchMenu();
                                float axisRaw = controller.m_joystick.GetAxisRaw(MenuManager.m_calibration_current_axis);
                                if (MenuManager.m_calibration_step == 0)
                                {
                                    set_m_calibration_axis_min(axisRaw);
                                    MenuManager.m_calibration_step++;
                                    MenuManager.UIPulse();
                                    MenuManager.PlayCycleSound();
                                }
                                else if (MenuManager.m_calibration_step == 1)
                                {
                                    if (axisRaw <= get_m_calibration_axis_min())
                                    {
                                        MenuManager.m_calibration_step = 10;
                                        break;
                                    }
                                    set_m_calibration_axis_max(axisRaw);
                                    MenuManager.m_calibration_step++;
                                    MenuManager.UIPulse();
                                    MenuManager.PlayCycleSound();
                                }
                                else if (MenuManager.m_calibration_step == 2)
                                {
                                    if (axisRaw <= get_m_calibration_axis_min() || axisRaw >= get_m_calibration_axis_max())
                                    {
                                        MenuManager.m_calibration_step = 10;
                                        MenuManager.UIPulse();
                                        MenuManager.PlayCycleSound();
                                    }
                                    else
                                    {
                                        controller.SetAxisCalibration(MenuManager.m_calibration_current_axis, get_m_calibration_axis_min(), get_m_calibration_axis_max(), axisRaw);
                                        Controls.DisableAxis(-1, -1);
                                        MenuManager.PlaySelectSound();
                                        MenuManager.SwitchMicroState(ControlsMicroState.JOYSTICK_AXES);
                                    }
                                }
                                else if (MenuManager.m_calibration_step == 10)
                                {
                                    Controls.DisableAxis(-1, -1);
                                    MenuManager.PlaySelectSound();
                                    MenuManager.SwitchMicroState(ControlsMicroState.JOYSTICK_AXES);
                                }
                                break;
                            }
                        case 100:
                            Controls.DisableAxis(-1, -1);
                            MenuManager.SwitchMicroState(ControlsMicroState.JOYSTICK_AXES);
                            MenuManager.PlaySelectSound();
                            break;
                    }
                    break;
                case MenuSubState.GET_INPUT:
                    {
                        bool flag = false;
                        switch (MenuManager.m_menu_micro_state)
                        {
                            case 8:
                                if (Input.GetKeyDown(KeyCode.Escape) || Controls.JoyButtonPressed(CCInput.PAUSE))
                                {
                                    MenuManager.PlaySelectSound();
                                    flag = true;
                                }
                                else
                                {
                                    RWInput rwi = Controls.DetectButtonOrAxis();
                                    if (rwi.IsValid)
                                    {
                                        Controls.SetInputJoystick(MenuManager.control_remap_index, MenuManager.control_remap_alt, rwi);
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        flag = true;
                                    }
                                }
                                if (flag)
                                {
                                    MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                                    MenuManager.m_menu_micro_state = 7;
                                    UIManager.m_menu_selection = MenuManager.control_remap_index + (MenuManager.control_remap_alt ? 50 : 0);
                                    Menus_MenuManager_ControlsOptionsUpdate.AdjustMenuSelection();
                                }
                                break;
                            case 4:
                                if (Input.GetKeyDown(KeyCode.Escape))
                                {
                                    MenuManager.PlaySelectSound();
                                    flag = true;
                                }
                                else if (Controls.DetectKBType())
                                {
                                    if (Controls.m_captured_input == KeyCode.LeftCommand || Controls.m_captured_input == KeyCode.RightCommand || Controls.m_captured_input == KeyCode.LeftWindows || Controls.m_captured_input == KeyCode.RightWindows || ((Controls.m_captured_input == KeyCode.Joystick8Button11 || Controls.m_captured_input == KeyCode.Joystick8Button10) && (MenuManager.control_remap_index <= 11 || MenuManager.control_remap_index == 19 || MenuManager.control_remap_index == 22 || MenuManager.control_remap_index == 24)))
                                    {
                                        break;
                                    }
                                    Menus_MenuManager_ControlsOptionsUpdate.SetInputKB(MenuManager.control_remap_index, MenuManager.control_remap_alt, Controls.m_captured_input);
                                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                    flag = true;
                                }
                                if (flag)
                                {
                                    MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                                    MenuManager.m_menu_micro_state = 3;
                                    UIManager.m_menu_selection = MenuManager.control_remap_index + (MenuManager.control_remap_alt ? 50 : 0);
                                    Menus_MenuManager_ControlsOptionsUpdate.AdjustMenuSelection();
                                }
                                break;
                        }
                        break;
                    }
            }
        }
    }
}
