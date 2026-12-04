using Overload;
using UnityEngine;

namespace GameMod {
    /// <summary>
    /// Expands the Advanced Options window to 2-column to allow more toggles. Also draws additional CCInputExt bindings under Controls -> Additional Controls page under Re-center VR
    /// </summary>
    internal class Menus_UIElement_DrawControlsMenu
    {
        const float colwidth = 1.1f;

        internal static void DrawAdvancedOptions(UIElement uie, Vector2 position)
        {
            uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), Loc.LS("CONTROL OPTIONS - ADVANCED"));
            position.y -= 248f;
            uie.DrawMenuSeparator(position - Vector2.up * 40f);
            uie.SelectAndDrawItem(Loc.LS("CONFIGURE AUTOSELECT"), position, 121, false, 1f, 0.75f);
            position.y += 62f;

            // Left column
            position.x = -320f;
            float top = position.y;
            uie.SelectAndDrawStringOptionItem(Loc.LS("JOYSTICK/KB TURN SPEED"), position, 1, MenuManager.GetJoySpeed(), Loc.LS("MAXIMUM SPEED OF TURNING WITH THE JOYSTICK AND KEYBOARD"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("JOYSTICK/KB ROLL SPEED"), position, 4, MenuManager.GetJoySpeedRoll(), Loc.LS("MAXIMUM SPEED OF ROLLING WITH THE JOYSTICK AND KEYBOARD"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("MAX TURN RAMPING"), position, 5, MenuManager.GetJoyRamp(), Loc.LS("ADDITIONAL TURN SPEED WHEN TURNING QUICKLY OR FOR AN EXTENDED TIME (KB/JOYSTICK ONLY)"), colwidth);
            position.y += 62f;
            if (!JoystickRotationFix.server_support && !GameplayManager.IsMultiplayerActive && NetworkMatch.GetMatchState() != MatchState.LOBBY) // TODO @ Lupo - this shouldn't be here in the menu code. I've moved it as-is for now.
            {
                JoystickRotationFix.server_support = true;
                Debug.Log("[Controls] ramping: server_support did not reset properly");
            }
            uie.SelectAndDrawStringOptionItem(Loc.LS("MAX TURN RAMP MODE"), position, 0, JoystickRotationFix.alt_turn_ramp_mode ? "LINEAR" : "DEFAULT", "LINEAR ADDS THE MAX TURN RAMPING SPEED LINEARLY ALONG THE INPUT [KB/JOYSTICK ONLY]", colwidth, !JoystickRotationFix.server_support);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("TURN SPEED LIMITING"), position, 6, MenuManager.GetTurnSpeedLimit(), Loc.LS("ABSOLUTE LIMIT OF PITCH AND YAW ROTATION SPEED (ALL CONTROL TYPES)"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("MOVEMENT SPEED CONFIG"), position, 2, MenuManager.GetMovementConfig(), Loc.LS("SLIGHTLY FASTER OMNI-DIRECTIONAL SPEED (ALL-WAY) OR MUCH FASTER TRI-CHORD SPEED"), colwidth);
            float lbottom = position.y;

            // Right column
            position.x = 320f;
            position.y = top;
            uie.SelectAndDrawStringOptionItem(Loc.LS("OVERDRIVE-ENHANCED TURNING"), position, 10, MPServerOptimization.ODTurning ? Loc.LS("ON") : Loc.LS("OFF"), Loc.LS("OVERDRIVE POWERUPS WILL ALSO GRANT ADDITIONAL TURN SPEED WHEN ENABLED"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("MOUSE AIMING ROLL BEHAVIOR"), position, 11, MPServerOptimization.RollFix ? Loc.LS("INDEPENDENT") : Loc.LS("LIMITED"), Loc.LS("\"INDEPENDENT\" ALLOWS THE FULL SELECTED JOY/KB ROLL SPEED WHILE AIMING WITH MOUSE, \"LIMITED\" RESTRICTS ROLL SPEED WHILE AIMING (STOCK, TECHNICALLY A BUG)"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("SMASH COMBO BUTTONS"), position, 3, MenuManager.GetSmashCombo(), Loc.LS("BUTTON COMBO TO TRIGGER A SMASH ATTACK (IN ADDITION TO DEDICATED BUTTON)"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("KEYBOARD RAMPING"), position, 7, MenuManager.GetKBRamping(), Loc.LS("SMOOTHS OUT KEYBOARD TURNING ACCELERATION (WHEN FIRST PRESSING A KEY)"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("INVERT SLIDE MODIFIER Y"), position, 8, MenuManager.opt_invert_slide_modifier ? Loc.LS("ON") : Loc.LS("OFF"), Loc.LS("IF SET, SLIDE MODIFIER WILL SLIDE IN OPPOSITE DIRECTION FOR KB AND CONTROLLER"), colwidth);
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("ENABLE CONSOLE KEY"), position, 9, MenuManager.GetToggleSetting(Console.KeyEnabled ? 1 : 0), Loc.LS("ACTIVATE CONSOLE WITH ` KEY"), colwidth, false);

            // Menu controls
            position.x = 0f;
            if (lbottom > position.y) { position.y = lbottom; }
            uie.DrawMenuSeparator(position + Vector2.up * 40f);
            uie.DrawMenuToolTip(position + Vector2.up * 40f);
            position.y = UIManager.UI_BOTTOM - 30f;
            uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, fade: false);
        }

        internal static void DrawAdditionalBindings(UIElement uie, Vector2 position, bool joystick)
        {
            uie.SelectAndDrawControlOption("TOGGLE LOADOUT PRIMARY", position, (int)CCInputExt.TOGGLE_LOADOUT_PRIMARY, joystick);
            position.y += 48f;
        }
    }

    /// <summary>
    /// Process the added Advanced Options toggles.
    /// Process changes to menu bindings. Most work focuses around sticking point of original code using CCInput + 50 value for the
    /// "alt" representation and having to adjust to account for new higher CCInputExt values
    /// </summary>
    internal class Menus_MenuManager_ControlsOptionsUpdate
    {
        internal static void ProcessAdvancedOptions()
        {
            if (MenuManager.m_menu_micro_state == 2)
            {
                switch (UIManager.m_menu_selection)
                {
                    case 9:
                        Console.KeyEnabled = !Console.KeyEnabled;
                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                        break;
                    case 10:
                        MPServerOptimization.ODTurning = !MPServerOptimization.ODTurning;
                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                        break;
                    case 11:
                        MPServerOptimization.RollFix = !MPServerOptimization.RollFix;
                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                        break;
                }
            }
        }

        internal static void AdjustRemapValues()
        {
            MenuManager.control_remap_alt = UIManager.m_menu_selection >= 1000;
            MenuManager.control_remap_index = UIManager.m_menu_selection % 1000;
            if ((UIManager.m_menu_selection >= (int)CCInputExt.TOGGLE_LOADOUT_PRIMARY && UIManager.m_menu_selection < 1000)
                || UIManager.m_menu_selection >= (int)CCInputExt.TOGGLE_LOADOUT_PRIMARY + 1000)
            {
                MenuManager.control_remap_name = ControlsExt.GetInputName((CCInputExt)(UIManager.m_menu_selection % 1000));
            }
        }

        internal static void SetInputKB(int idx, bool alt, KeyCode kc)
        {
            // Previously in MPAnticheat.cs Prefix
            if (!(idx != 14 && idx != 15 || kc != KeyCode.Joystick8Button10 && kc != KeyCode.Joystick8Button11))
                return;

            int exclusionMask = ControlsExt.GetExclusionMask((CCInputExt)idx);
            for (int i = 0; i < 45; i++)
            {
                if ((exclusionMask & ControlsExt.GetExclusionMask((CCInputExt)i)) != 0)
                {
                    if (Controls.m_input_kc[0, i] == kc)
                    {
                        Controls.m_input_kc[0, i] = KeyCode.None;
                    }
                    if (Controls.m_input_kc[1, i] == kc)
                    {
                        Controls.m_input_kc[1, i] = KeyCode.None;
                    }
                }
            }
            for (int i = (int)CCInputExt.TOGGLE_LOADOUT_PRIMARY; i < ControlsExt.MAX_ARRAY_SIZE; i++)
            {
                if ((exclusionMask & ControlsExt.GetExclusionMask((CCInputExt)i)) != 0)
                {
                    if (Controls.m_input_kc[0, i] == kc)
                    {
                        Controls.m_input_kc[0, i] = KeyCode.None;
                    }
                    if (Controls.m_input_kc[1, i] == kc)
                    {
                        Controls.m_input_kc[1, i] = KeyCode.None;
                    }
                }
            }
            Controls.m_input_kc[(!alt) ? 0 : 1, idx] = kc;
        }

        internal static void AdjustMenuSelection()
        {
            UIManager.m_menu_selection = MenuManager.control_remap_index + ((!MenuManager.control_remap_alt) ? 0 : 1000);
        }

        internal static void ResetControlKB(int idx, int slot)
        {
            var _idx = UIManager.m_menu_selection % 1000;
            var _slot = UIManager.m_menu_selection < 1000 ? 0 : 1;
            Controls.ResetControlKB(_idx, _slot);
        }

        internal static void ResetControlJoy(int idx, int slot)
        {
            var _idx = UIManager.m_menu_selection % 1000;
            var _slot = UIManager.m_menu_selection < 1000 ? 0 : 1;
            Controls.ResetControlJoy(_idx, _slot);
        }
    }
}
