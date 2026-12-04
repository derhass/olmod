using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        static readonly Action<PlayerShip, Vector2> setMoveDirBasic = EngineAccess.Setter<PlayerShip, Vector2>("m_move_dir_basic");
        static readonly Func<PlayerShip, float> getWheelGuidebotTimer = EngineAccess.Getter<PlayerShip, float>("m_wheel_guidebot_timer");
        static readonly Action<PlayerShip, float> setWheelGuidebotTimer = EngineAccess.Setter<PlayerShip, float>("m_wheel_guidebot_timer");
        static readonly Func<PlayerShip, float> getWheelWeaponTimer = EngineAccess.Getter<PlayerShip, float>("m_wheel_weapon_timer");
        static readonly Action<PlayerShip, float> setWheelWeaponTimer = EngineAccess.Setter<PlayerShip, float>("m_wheel_weapon_timer");
        static readonly Func<PlayerShip, float> getWheelMissileTimer = EngineAccess.Getter<PlayerShip, float>("m_wheel_missile_timer");
        static readonly Action<PlayerShip, float> setWheelMissileTimer = EngineAccess.Setter<PlayerShip, float>("m_wheel_missile_timer");
        static readonly Func<PlayerShip, bool> getWheelWasUp = EngineAccess.Getter<PlayerShip, bool>("m_wheel_was_up");
        static readonly Action<PlayerShip, bool> setWheelWasUp = EngineAccess.Setter<PlayerShip, bool>("m_wheel_was_up");
        static readonly Func<PlayerShip, WeaponType> getWheelWeapon = EngineAccess.Getter<PlayerShip, WeaponType>("m_wheel_weapon");
        static readonly Action<PlayerShip, WeaponType> setWheelWeapon = EngineAccess.Setter<PlayerShip, WeaponType>("m_wheel_weapon");
        static readonly Func<PlayerShip, MissileType> getWheelMissile = EngineAccess.Getter<PlayerShip, MissileType>("m_wheel_missile");
        static readonly Action<PlayerShip, MissileType> setWheelMissile = EngineAccess.Setter<PlayerShip, MissileType>("m_wheel_missile");
        static readonly Action<PlayerShip, bool> setSelectWeaponByMoveDirection = EngineAccess.Setter<PlayerShip, bool>("m_select_weapon_by_move_direction");
        static readonly Func<PlayerShip, float> getNoHologuideNextTimeToSay = EngineAccess.Getter<PlayerShip, float>("m_no_hologuide_next_time_to_say");
        static readonly Action<PlayerShip, float> setNoHologuideNextTimeToSay = EngineAccess.Setter<PlayerShip, float>("m_no_hologuide_next_time_to_say");
        static readonly Func<PlayerShip, float> getDashRefireTime = EngineAccess.Getter<PlayerShip, float>("m_dash_refire_time");
        static readonly Action<PlayerShip, float> setDashRefireTime = EngineAccess.Setter<PlayerShip, float>("m_dash_refire_time");
        static readonly Action<PlayerShip, float> setZoomAmt = EngineAccess.Setter<PlayerShip, float>("m_zoom_amt");
        static readonly Func<PlayerShip, float> getAimAssistTimer = EngineAccess.Getter<PlayerShip, float>("m_aim_assist_timer");
        static readonly Action<PlayerShip, float> setAimAssistTimer = EngineAccess.Setter<PlayerShip, float>("m_aim_assist_timer");
        static readonly Func<PlayerShip, Transform> getAimAssistTransform = EngineAccess.Getter<PlayerShip, Transform>("m_aim_assist_transform");
        static readonly Action<PlayerShip> selectQuickChatByMoveDirection = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "SelectQuickChatByMoveDirection");
        static readonly Func<PlayerShip, bool> maybeCreateGuideBot = EngineAccess.Method<Func<PlayerShip, bool>>(typeof(PlayerShip), "MaybeCreateGuideBot");
        static readonly Action<PlayerShip> selectGuidebotCommandByMoveDirection = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "SelectGuidebotCommandByMoveDirection");
        static readonly Action<PlayerShip> selectMissileByMoveDirection = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "SelectMissileByMoveDirection");
        static readonly Action<PlayerShip> tryChargeAttackStart = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "TryChargeAttackStart");
        static readonly Action<PlayerShip> findBestAATarget = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "FindBestAATarget");
        static readonly Action<PlayerShip, int> selectWeapon = EngineAccess.Method<Action<PlayerShip, int>>(typeof(PlayerShip), "SelectWeapon");
        static readonly Action<PlayerShip, int> selectMissile = EngineAccess.Method<Action<PlayerShip, int>>(typeof(PlayerShip), "SelectMissile");
        static readonly Action<PlayerShip, int, bool> doPrimaryHotkey = EngineAccess.Method<Action<PlayerShip, int, bool>>(typeof(PlayerShip), "DoPrimaryHotkey");
        static readonly Action<PlayerShip, int, bool> doSecondaryHotkey = EngineAccess.Method<Action<PlayerShip, int, bool>>(typeof(PlayerShip), "DoSecondaryHotkey");
        static readonly Func<PlayerShip, bool> issueGuidebotCommandFromWheel = EngineAccess.Method<Func<PlayerShip, bool>>(typeof(PlayerShip), "IssueGuidebotCommandFromWheel");

        public static void UpdateReadImmediateControls(PlayerShip ps)
        {
            if (GameplayManager.IsMultiplayer)
            {
                if (ps.c_player.m_pregame)
                {
                    if (Controls.JustPressed(CCInput.PAUSE))
                    {
                        GameplayManager.m_gm.OpenPauseMenu();
                    }
                    if (Controls.JustPressed(CCInput.MENU_PGUP) || Controls.JustPressed(CCInput.MENU_PGDN))
                    {
                        ps.c_player.ChooseRandomMpCamera();
                        MenuManager.PlayCycleSound(1f, 0f);
                    }
                    if (!PlayerShip.m_typing_in_chat && Controls.JustPressed(CCInput.FIRE_MISSILE) && NetworkMatch.m_force_loadout == 0)
                    {
                        ps.c_player.CallCmdToggleLoadout();
                        MenuManager.PlayCycleSound(1f, 1f);
                    }
                }
                if (PlayerShip.m_typing_in_chat)
                {
                    return;
                }
            }
            if (ps.m_wheel_select_state != WheelSelectState.NONE)
            {
                float num = Controls.AnalogValue(CCInput.WHEEL_RIGHT, CCInput.WHEEL_LEFT, false);
                float num2 = Controls.AnalogValue(CCInput.WHEEL_DOWN, CCInput.WHEEL_UP, false);
                setMoveDirBasic(ps, Vector2.right * num + Vector2.up * num2);
            }
            else
            {
                setMoveDirBasic(ps, Vector2.zero);
            }
            if (Controls.JustPressed(CCInput.PAUSE) && (!GameplayManager.IsMultiplayerActive || NetworkMatch.GetMatchState() != MatchState.POSTGAME) && !ps.m_dying && !ps.m_dead)
            {
                GameplayManager.m_gm.OpenPauseMenu();
            }
            GameplayManager.WheelSelectActive = false;
            if (GameplayManager.IsMultiplayer)
            {
                if (MenuManager.opt_mp_text_chat != 3)
                {
                    if (Controls.IsPressed(CCInput.HOLOGUIDE))
                    {
                        setWheelGuidebotTimer(ps, getWheelGuidebotTimer(ps) + RUtility.FRAMETIME_GAME);
                        if (getWheelGuidebotTimer(ps) > 0.1f)
                        {
                            ps.m_wheel_select_state = WheelSelectState.QUICK_CHAT;
                            if (!getWheelWasUp(ps))
                            {
                                SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_appear, 0.6f, 0.2f);
                                setWheelWasUp(ps, true);
                            }
                            GameplayManager.WheelSelectActive = true;
                            selectQuickChatByMoveDirection(ps);
                        }
                    }
                    else if (getWheelGuidebotTimer(ps) > 0f)
                    {
                        MenuManager.SendQuickChatMessage();
                        setWheelGuidebotTimer(ps, 0f);
                    }
                }
                GameplayManager.ShowMpScoreboard = Controls.IsPressed(CCInput.VIEW_MAP);
                if ((bool)ps.m_dying || ps.c_player.m_pregame)
                {
                    if (getWheelWeaponTimer(ps) == 0f && getWheelMissileTimer(ps) == 0f && getWheelGuidebotTimer(ps) == 0f)
                    {
                        ps.m_wheel_select_state = WheelSelectState.NONE;
                        setWheelWasUp(ps, false);
                    }
                    return;
                }
            }
            else if (GameplayManager.IsChallengeMode)
            {
                if ((bool)ps.m_dying)
                {
                    return;
                }
                if (Controls.JustPressed(CCInput.HOLOGUIDE))
                {
                    ChallengeManager.MaybeChangeWeaponUpgrade(ps.c_player);
                    ChallengeManager.MaybeChangeMissileUpgrade(ps.c_player);
                }
            }
            else if (!GameplayManager.NewGamePlus || Player.CheatHoloPlus)
            {
                if ((bool)ps.m_dying)
                {
                    return;
                }
                if (Controls.IsPressed(CCInput.HOLOGUIDE))
                {
                    setWheelGuidebotTimer(ps, getWheelGuidebotTimer(ps) + RUtility.FRAMETIME_GAME);
                    maybeCreateGuideBot(ps);
                    if (Robot.GuidebotAlive && getWheelGuidebotTimer(ps) > 0.25f)
                    {
                        ps.m_wheel_select_state = WheelSelectState.GUIDEBOT;
                        if (!getWheelWasUp(ps))
                        {
                            SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_appear, 0.6f, 0.2f);
                            setWheelWasUp(ps, true);
                        }
                        GameplayManager.WheelSelectActive = true;
                        if (GameplayManager.SLOW_MO_TIMER <= 0f)
                        {
                            GameplayManager.SLOW_MO_TIMER = -1f;
                        }
                        selectGuidebotCommandByMoveDirection(ps);
                    }
                }
                else
                {
                    if (Robot.GuidebotAlive && getWheelGuidebotTimer(ps) > 0f)
                    {
                        if (ps.m_wheel_select_state == WheelSelectState.GUIDEBOT)
                        {
                            ps.m_refire_time = Mathf.Max(ps.m_refire_time, 0.25f);
                            ps.m_refire_missile_time = Mathf.Max(ps.m_refire_missile_time, 0.25f);
                        }
                        else
                        {
                            int num3 = Robot.FindNextGuidebotObjective(true);
                            if (num3 != -1)
                            {
                                Robot.m_guidebot_goal = (AIGuidebotSubmodeType)num3;
                            }
                        }
                    }
                    setWheelGuidebotTimer(ps, 0f);
                }
            }
            else if (Controls.IsPressed(CCInput.HOLOGUIDE) && ((float)GameplayManager.m_game_time > getNoHologuideNextTimeToSay(ps) || (float)GameplayManager.m_game_time < getNoHologuideNextTimeToSay(ps) - 5f))
            {
                GameplayManager.AddHUDMessage(Loc.LS("HOLOGUIDE UNAVAILABLE IN NEW GAME+"));
                setNoHologuideNextTimeToSay(ps, (float)GameplayManager.m_game_time + 4f);
            }
            if (Controls.IsPressed(CCInput.SWITCH_WEAPON))
            {
                setWheelWeaponTimer(ps, getWheelWeaponTimer(ps) + RUtility.FRAMETIME_GAME);
                if (getWheelWeaponTimer(ps) > 0.25f)
                {
                    ps.m_wheel_select_state = WheelSelectState.WEAPON;
                    if (!getWheelWasUp(ps))
                    {
                        SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_appear, 0.6f, 0.2f);
                        setWheelWasUp(ps, true);
                    }
                    GameplayManager.WheelSelectActive = true;
                    if (GameplayManager.SLOW_MO_TIMER <= 0f)
                    {
                        GameplayManager.SLOW_MO_TIMER = -1f;
                    }
                    setSelectWeaponByMoveDirection(ps, true);
                }
                else
                {
                    setWheelWeapon(ps, ps.c_player.m_weapon_type);
                }
            }
            else
            {
                if (getWheelWeaponTimer(ps) > 0f)
                {
                    if (ps.m_wheel_select_state == WheelSelectState.WEAPON)
                    {
                        SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_close, 0.6f, 0.2f);
                        if (ps.c_player.m_weapon_type != getWheelWeapon(ps))
                        {
                            ps.WeaponSelectFX();
                            ps.c_player.Networkm_weapon_type_prev = ps.c_player.GetNextWeaponType(ps.c_player.m_weapon_type);
                            ps.m_refire_time = Mathf.Max(ps.m_refire_time, 0.5f);
                        }
                        else
                        {
                            ps.m_refire_time = Mathf.Max(ps.m_refire_time, 0.5f);
                            ps.m_refire_missile_time = Mathf.Max(ps.m_refire_missile_time, 0.5f);
                        }
                    }
                    else
                    {
                        ps.c_player.NextWeapon(false);
                        ps.c_player.CallCmdSetCurrentWeapon(ps.c_player.m_weapon_type);
                    }
                    if (ps.c_player.m_weapon_type_prev == ps.c_player.m_weapon_type)
                    {
                        ps.c_player.Networkm_weapon_type_prev = WeaponType.NUM;
                    }
                }
                setWheelWeaponTimer(ps, 0f);
            }
            if (Controls.JustPressed(CCInput.PREV_WEAPON))
            {
                ps.c_player.NextWeapon(true);
                PrevWeaponSync.PrevWeaponUpdate(ps);
            }
            if (Controls.IsPressed(CCInput.SWITCH_MISSILE))
            {
                setWheelMissileTimer(ps, getWheelMissileTimer(ps) + RUtility.FRAMETIME_GAME);
                if (getWheelMissileTimer(ps) > 0.25f)
                {
                    if (!getWheelWasUp(ps))
                    {
                        SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_appear, 0.6f, 0.2f);
                        setWheelWasUp(ps, true);
                    }
                    ps.m_wheel_select_state = WheelSelectState.MISSILE;
                    GameplayManager.WheelSelectActive = true;
                    if (GameplayManager.SLOW_MO_TIMER <= 0f)
                    {
                        GameplayManager.SLOW_MO_TIMER = -1f;
                    }
                    selectMissileByMoveDirection(ps);
                }
                else
                {
                    setWheelMissile(ps, ps.c_player.m_missile_type);
                }
            }
            else
            {
                if (getWheelMissileTimer(ps) > 0f)
                {
                    if (ps.m_wheel_select_state == WheelSelectState.MISSILE)
                    {
                        SFXCueManager.PlayCue2D(SFXCue.hud_weapon_cycle_close, 0.6f, 0.2f);
                        if (ps.c_player.m_missile_type != getWheelMissile(ps))
                        {
                            ps.MissileSelectFX();
                            ps.c_player.Networkm_missile_type_prev = ps.c_player.GetNextMissileWithAmmo(ps.c_player.m_missile_type);
                            ps.m_refire_missile_time = Mathf.Max(ps.m_refire_missile_time, 0.5f);
                        }
                        else
                        {
                            ps.m_refire_time = Mathf.Max(ps.m_refire_time, 0.5f);
                            ps.m_refire_missile_time = Mathf.Max(ps.m_refire_missile_time, 0.5f);
                        }
                    }
                    else
                    {
                        ps.c_player.m_old_missile_type = ps.c_player.m_missile_type;
                        ps.c_player.SwitchToNextMissileWithAmmo(false);
                        ps.c_player.CallCmdSetCurrentMissile(ps.c_player.m_missile_type);
                    }
                    if (ps.c_player.m_missile_type_prev == ps.c_player.m_missile_type)
                    {
                        ps.c_player.Networkm_missile_type_prev = MissileType.NUM;
                    }
                }
                setWheelMissileTimer(ps, 0f);
            }
            if (Controls.JustPressed(CCInput.PREV_MISSILE))
            {
                ps.c_player.m_old_missile_type = ps.c_player.m_missile_type;
                ps.c_player.SwitchToNextMissileWithAmmo(true);
                ps.c_player.CallCmdSetCurrentMissile(ps.c_player.m_missile_type);
            }
            if (getWheelWeaponTimer(ps) == 0f && getWheelMissileTimer(ps) == 0f && getWheelGuidebotTimer(ps) == 0f)
            {
                ps.m_wheel_select_state = WheelSelectState.NONE;
                setWheelWasUp(ps, false);
            }
            if (Controls.JustPressed(CCInput.SMASH_ATTACK) && ps.m_wheel_select_state == WheelSelectState.NONE && ps.m_charge_timer <= 0f && ps.m_boost_overheat_timer <= 0f)
            {
                tryChargeAttackStart(ps);
            }
            if (ps.m_light_tb_enabled)
            {
                ps.c_lights[4].intensity = ps.c_lights[4].intensity * 0.95f;
                if (ps.c_lights[4].intensity < 0.01f)
                {
                    ps.m_light_tb_enabled = false;
                    ps.c_lights[4].enabled = ps.m_light_tb_enabled;
                }
            }
            if (!GameplayManager.IsMultiplayerActive)
            {
                if (Controls.JustPressed(CCInput.USE_BOOST) && Controls.IsPressed(CCInput.FIRE_WEAPON) && (MenuManager.opt_smash_combo == 2 || MenuManager.opt_smash_combo == 3))
                {
                    if (ps.m_charge_timer <= 0f)
                    {
                        tryChargeAttackStart(ps);
                    }
                }
                else if (Controls.JustPressed(CCInput.FIRE_WEAPON) && ps.m_boosting && ps.m_charge_timer <= 0f && (MenuManager.opt_smash_combo == 1 || MenuManager.opt_smash_combo == 3) && ps.m_wheel_select_state == WheelSelectState.NONE)
                {
                    tryChargeAttackStart(ps);
                }
                else
                {
                    ps.c_player.PushCachedButtons();
                    Array.Copy(Controls.m_input_count, ps.c_player.m_input_count, ControlsExt.MAX_ARRAY_SIZE);
                    ps.ProcessFiringControls();
                    ps.c_player.PopCachedButtons();
                }
            }
            setDashRefireTime(ps, getDashRefireTime(ps) - Time.deltaTime);
            setZoomAmt(ps, Mathf.Min(1f, getZoomAmt(ps) + Time.deltaTime * 4f));
            setAimAssistTimer(ps, getAimAssistTimer(ps) - Time.deltaTime);
            if (getAimAssistTimer(ps) <= 0f)
            {
                findBestAATarget(ps);
                setAimAssistTimer(ps, 0.05f);
            }
            if (getAimAssistTransform(ps) != null)
            {
            }
            if (ps.m_wheel_select_state == WheelSelectState.NONE && !GameplayManager.IsMultiplayerActive && Controls.JustPressed(CCInput.VIEW_MAP) && GameplayManager.m_gameplay_state != GameplayState.AUTOMAP)
            {
                GameplayManager.OpenAutomap();
            }
            if (ps.m_wheel_select_state == WheelSelectState.NONE)
            {
                if (Controls.JustPressed(CCInput.WEAPON_1x2))
                {
                    if (Controls.BothAssigned(CCInput.WEAPON_1x2))
                    {
                        if (Controls.PressedSlot(CCInput.WEAPON_1x2, 0))
                        {
                            selectWeapon(ps, 0);
                        }
                        else
                        {
                            selectWeapon(ps, 1);
                        }
                    }
                    else
                    {
                        doPrimaryHotkey(ps, 0, Controls.PressedSlot(CCInput.WEAPON_1x2, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.WEAPON_3x4))
                {
                    if (Controls.BothAssigned(CCInput.WEAPON_3x4))
                    {
                        if (Controls.PressedSlot(CCInput.WEAPON_3x4, 0))
                        {
                            selectWeapon(ps, 2);
                        }
                        else
                        {
                            selectWeapon(ps, 3);
                        }
                    }
                    else
                    {
                        doPrimaryHotkey(ps, 1, Controls.PressedSlot(CCInput.WEAPON_3x4, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.WEAPON_5x6))
                {
                    if (Controls.BothAssigned(CCInput.WEAPON_5x6))
                    {
                        if (Controls.PressedSlot(CCInput.WEAPON_5x6, 0))
                        {
                            selectWeapon(ps, 4);
                        }
                        else
                        {
                            selectWeapon(ps, 5);
                        }
                    }
                    else
                    {
                        doPrimaryHotkey(ps, 2, Controls.PressedSlot(CCInput.WEAPON_5x6, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.WEAPON_7x8))
                {
                    if (Controls.BothAssigned(CCInput.WEAPON_7x8))
                    {
                        if (Controls.PressedSlot(CCInput.WEAPON_7x8, 0))
                        {
                            selectWeapon(ps, 6);
                        }
                        else
                        {
                            selectWeapon(ps, 7);
                        }
                    }
                    else
                    {
                        doPrimaryHotkey(ps, 3, Controls.PressedSlot(CCInput.WEAPON_7x8, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.MISSILE_1x2))
                {
                    if (Controls.BothAssigned(CCInput.MISSILE_1x2))
                    {
                        if (Controls.PressedSlot(CCInput.MISSILE_1x2, 0))
                        {
                            selectMissile(ps, 0);
                        }
                        else
                        {
                            selectMissile(ps, 1);
                        }
                    }
                    else
                    {
                        doSecondaryHotkey(ps, 0, Controls.PressedSlot(CCInput.MISSILE_1x2, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.MISSILE_3x4))
                {
                    if (Controls.BothAssigned(CCInput.MISSILE_3x4))
                    {
                        if (Controls.PressedSlot(CCInput.MISSILE_3x4, 0))
                        {
                            selectMissile(ps, 2);
                        }
                        else
                        {
                            selectMissile(ps, 3);
                        }
                    }
                    else
                    {
                        doSecondaryHotkey(ps, 1, Controls.PressedSlot(CCInput.MISSILE_3x4, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.MISSILE_5x6))
                {
                    if (Controls.BothAssigned(CCInput.MISSILE_5x6))
                    {
                        if (Controls.PressedSlot(CCInput.MISSILE_5x6, 0))
                        {
                            selectMissile(ps, 4);
                        }
                        else
                        {
                            selectMissile(ps, 5);
                        }
                    }
                    else
                    {
                        doSecondaryHotkey(ps, 2, Controls.PressedSlot(CCInput.MISSILE_5x6, 0));
                    }
                }
                if (Controls.JustPressed(CCInput.MISSILE_7x8))
                {
                    if (Controls.BothAssigned(CCInput.MISSILE_7x8))
                    {
                        if (Controls.PressedSlot(CCInput.MISSILE_7x8, 0))
                        {
                            selectMissile(ps, 6);
                        }
                        else
                        {
                            selectMissile(ps, 7);
                        }
                    }
                    else
                    {
                        doSecondaryHotkey(ps, 3, Controls.PressedSlot(CCInput.MISSILE_7x8, 0));
                    }
                }
            }
            MPAutomap.MaybeOpenAutomap(ps);
            issueGuidebotCommandFromWheel(ps);
            if (ps.m_wheel_select_state != WheelSelectState.NONE)
            {
                return;
            }
            if (Controls.JustPressed(CCInput.TOGGLE_COCKPIT))
            {
                ps.ToggleCockpitVisible();
                if (ps.c_player.m_cloaked)
                {
                    ps.CloakUpdateCockpit();
                }
            }
            if (Controls.JustPressed(CCInput.TOGGLE_HUD))
            {
                ps.ToggleHUD();
            }
            if (GameplayManager.m_special_invert_y && Controls.JustPressed(CCInput.SWITCH_WEAPON))
            {
                Controls.InvertAllY();
                MenuManager.SetInvertMouse(1 - MenuManager.opt_invert_mouse);
                GameplayManager.AddHUDMessage(Loc.LS("Y-AXIS INVERTED FOR ALL PITCH INPUTS"));
            }
            if (Controls.JustPressed(CCInput.QUICKSAVE) && !GameplayManager.IsMultiplayerActive)
            {
                if (GameplayManager.IsChallengeMode)
                {
                    if (GameplayManager.Level.IsSecret)
                    {
                        GameplayManager.AddHUDMessage(Loc.LS("CANNOT SAVE IN A SECRET LEVEL"));
                    }
                    else
                    {
                        GameplayManager.AddHUDMessage(Loc.LS("CANNOT SAVE IN CHALLENGE MODE"));
                    }
                }
                else if (GameplayManager.LockdownBoss)
                {
                    GameplayManager.AddHUDMessage(Loc.LS("CANNOT SAVE AFTER BOSS LOCKDOWN"));
                }
                else
                {
                    GameplayManager.m_gm.QuickSave();
                }
            }
            if (!GameplayManager.VRActive && Controls.IsPressed(CCInput.REAR_VIEW))
            {
                if (!getRearViewActive())
                {
                    PlayerShip.StartRearview();
                }
            }
            else if (getRearViewActive())
            {
                PlayerShip.EndRearview();
            }
        }
    }
}
