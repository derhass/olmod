using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        delegate void ScaleMoveDirMethod(PlayerShip ps, ref Vector3 move_dir);
        delegate float AutoLevelRollMethod(PlayerShip ps, float angle, float limit, float speed, out float diff);

        static readonly Func<PlayerShip, Vector3> getCRight = EngineAccess.Getter<PlayerShip, Vector3>("c_right");
        static readonly Func<PlayerShip, Vector3> getCUp = EngineAccess.Getter<PlayerShip, Vector3>("c_up");
        static readonly Func<PlayerShip, float[]> getMouseSmoothing = EngineAccess.Getter<PlayerShip, float[]>("m_mouse_smoothing");
        static readonly Func<PlayerShip, float[]> getMouseRolling = EngineAccess.Getter<PlayerShip, float[]>("m_mouse_rolling");
        static readonly Func<PlayerShip, float> getBoostSlide = EngineAccess.Getter<PlayerShip, float>("m_boost_slide");
        static readonly Func<float> getForwardBoost = EngineAccess.StaticGetter<float>(typeof(PlayerShip), "m_forward_boost");
        static readonly Func<float[]> getTcFalloffStart = EngineAccess.StaticGetter<float[]>(typeof(PlayerShip), "tc_falloff_start");
        static readonly Func<float[]> getTcFalloffSpd = EngineAccess.StaticGetter<float[]>(typeof(PlayerShip), "tc_falloff_spd");
        static readonly Func<float[]> getTcAntiBoost = EngineAccess.StaticGetter<float[]>(typeof(PlayerShip), "tc_anti_boost");
        static readonly Func<PlayerShip, float> getNoBonusSpd = EngineAccess.Getter<PlayerShip, float>("no_bonus_spd");
        static readonly Func<PlayerShip, float> getBonusSpdMultiplier = EngineAccess.Getter<PlayerShip, float>("bonus_spd_multiplier");
        static readonly Func<PlayerShip, int> getShowDebugSpeed = EngineAccess.Getter<PlayerShip, int>("m_show_debug_speed");
        static readonly Func<PlayerShip, float[]> getSlideForceMp = EngineAccess.Getter<PlayerShip, float[]>("m_slide_force_mp");
        static readonly Func<float[]> getSlideForce = EngineAccess.StaticGetter<float[]>(typeof(PlayerShip), "m_slide_force");
        static readonly Func<PlayerShip, float[]> getSlideForceVr = EngineAccess.Getter<PlayerShip, float[]>("m_slide_force_vr");
        static readonly Func<PlayerShip, float> getBobbing = EngineAccess.Getter<PlayerShip, float>("m_bobbing");
        static readonly Action<PlayerShip, float> setBobbing = EngineAccess.Setter<PlayerShip, float>("m_bobbing");
        static readonly Func<PlayerShip, Vector3> getRandomBob = EngineAccess.Getter<PlayerShip, Vector3>("m_random_bob");
        static readonly Action<PlayerShip, Vector3> setRandomBob = EngineAccess.Setter<PlayerShip, Vector3>("m_random_bob");
        static readonly Func<PlayerShip, float[]> getTurnSpeedMultiplier = EngineAccess.Getter<PlayerShip, float[]>("m_turn_speed_multiplier");
        static readonly Func<PlayerShip, float> getMovingOrAiming = EngineAccess.Getter<PlayerShip, float>("m_moving_or_aiming");
        static readonly Action<PlayerShip, float> setMovingOrAiming = EngineAccess.Setter<PlayerShip, float>("m_moving_or_aiming");
        static readonly Func<PlayerShip, float> getAimAssistFade = EngineAccess.Getter<PlayerShip, float>("m_aim_assist_fade");
        static readonly Action<PlayerShip, float> setAimAssistFade = EngineAccess.Setter<PlayerShip, float>("m_aim_assist_fade");
        static readonly Func<PlayerShip, float> getRoll90Force = EngineAccess.Getter<PlayerShip, float>("m_roll90_force");
        static readonly Func<PlayerShip, float[]> getAutolevelRollSpeeds = EngineAccess.Getter<PlayerShip, float[]>("m_autolevel_roll_speeds");
        static readonly Func<PlayerShip, float> getAutolevelFadeIn = EngineAccess.Getter<PlayerShip, float>("m_autolevel_fade_in");
        static readonly Action<PlayerShip, float> setAutolevelFadeIn = EngineAccess.Setter<PlayerShip, float>("m_autolevel_fade_in");
        static readonly Func<PlayerShip, Quaternion> getAxisQuat = EngineAccess.Getter<PlayerShip, Quaternion>("AXIS_QUAT");
        static readonly Func<PlayerShip, int> getPlayerPositionQueueLength = EngineAccess.Getter<PlayerShip, int>("m_player_position_queue_length");
        static readonly Func<PlayerShip, int> getPlayerPositionQueueIndex = EngineAccess.Getter<PlayerShip, int>("m_player_position_queue_index");
        static readonly Action<PlayerShip, int> setPlayerPositionQueueIndex = EngineAccess.Setter<PlayerShip, int>("m_player_position_queue_index");
        static readonly Func<PlayerShip, Vector3[]> getPlayerPositionQueue = EngineAccess.Getter<PlayerShip, Vector3[]>("m_player_position_queue");
        static readonly Func<PlayerShip, int> getMovementVectorFrameCount = EngineAccess.Getter<PlayerShip, int>("m_movement_vector_frame_count");
        static readonly Action<PlayerShip, int> setMovementVectorFrameCount = EngineAccess.Setter<PlayerShip, int>("m_movement_vector_frame_count");
        static readonly ScaleMoveDirMethod scaleMoveDir = EngineAccess.Method<ScaleMoveDirMethod>(typeof(PlayerShip), "ScaleMoveDir");
        static readonly Func<PlayerShip, Vector2, Vector2> limitMouseXY = EngineAccess.Method<Func<PlayerShip, Vector2, Vector2>>(typeof(PlayerShip), "LimitMouseXY");
        static readonly Action<PlayerShip, float> doAutoAim = EngineAccess.Method<Action<PlayerShip, float>>(typeof(PlayerShip), "DoAutoAim");
        static readonly AutoLevelRollMethod autoLevelRoll = EngineAccess.Method<AutoLevelRollMethod>(typeof(PlayerShip), "AutoLevelRoll");

        public static void FixedUpdateProcessControlsInternal(PlayerShip ps)
        {
            float num;
            if (GameplayManager.IsMultiplayerActive)
            {
                num = ((!ps.c_player.m_unlock_boost_speed) ? 1.65f : 1.85f);
            }
            else
            {
                num = ((!ps.c_player.m_unlock_boost_speed) ? 1.6f : 1.75f);
                if (Player.CheatSmashy)
                {
                    num += 0.7f;
                }
            }
            float num2 = 0f;
            float num3 = ps.c_player.cc_move_vec.y;
            float num4 = ps.c_player.cc_move_vec.x;
            float num5 = ps.c_player.cc_move_vec.z;
            Vector3 zero = Vector3.zero;
            if (ps.c_player.m_player_control_options.opt_use_mouse > 0)
            {
                if ((ps.c_player.m_player_control_options.opt_mouse_x == MouseMovement.TURN_LR && ps.c_player.IsPressed(CCInput.SLIDE_MODIFIER)) || ps.c_player.m_player_control_options.opt_mouse_x == MouseMovement.SLIDE_LR)
                {
                    zero.x = ps.c_player.cc_mouse_raw.x;
                }
                if ((ps.c_player.m_player_control_options.opt_mouse_y == MouseMovement.TURN_UD && ps.c_player.IsPressed(CCInput.SLIDE_MODIFIER)) || ps.c_player.m_player_control_options.opt_mouse_y == MouseMovement.SLIDE_UD)
                {
                    zero.y = ps.c_player.cc_mouse_raw.y * ((ps.c_player.m_player_control_options.opt_invert_mouse <= 0) ? (-1f) : 1f);
                    if (ps.c_player.m_player_control_options.opt_mouse_y != MouseMovement.SLIDE_UD && ps.c_player.m_player_control_options.opt_invert_slide_modifier)
                    {
                        zero.y *= -1f;
                    }
                }
                else if (ps.c_player.m_player_control_options.opt_mouse_y == MouseMovement.MOVE_FB)
                {
                    zero.z = ps.c_player.cc_mouse_raw.y * -1f;
                }
                ps.m_prev_mouse_move = ps.m_prev_mouse_move * getMouseSmoothing(ps)[ps.c_player.m_player_control_options.opt_mouse_smooth] + zero * (1f - getMouseSmoothing(ps)[ps.c_player.m_player_control_options.opt_mouse_smooth]);
                zero = ps.m_prev_mouse_move;
                zero.x *= (float)ps.c_player.m_player_control_options.opt_mouse_sens_x * 0.01f;
                zero.y *= (float)ps.c_player.m_player_control_options.opt_mouse_sens_y * 0.01f;
                zero.z *= (float)ps.c_player.m_player_control_options.opt_mouse_sens_y * 0.01f;
                float f = zero.x * zero.x + zero.y * zero.y + zero.z * zero.z;
                f = Mathf.Sqrt(f);
                if (f > 0.01f)
                {
                    zero.x /= f * 0.5f;
                    zero.y /= f * 0.5f;
                    zero.z /= f * 0.5f;
                }
                num4 = Mathf.Clamp(num4 + zero.x, -1f, 1f);
                num3 = Mathf.Clamp(num3 + zero.y, -1f, 1f);
                num5 = Mathf.Clamp(num5 + zero.z, -1f, 1f);
            }
            if (ps.c_player.JustPressed(CCInput.ROLL_LEFT_90))
            {
                ps.m_roll90_remaining += 10f;
            }
            else if (ps.c_player.JustPressed(CCInput.ROLL_RIGHT_90))
            {
                ps.m_roll90_remaining -= 10f;
            }
            if (ps.m_vrsim_active && ps.isLocalPlayer)
            {
                Vector3 zero2 = Vector3.zero;
                zero2 += ps.c_camera_transform.right * num4 * RUtility.FRAMETIME_FIXED * 0.5f;
                zero2 += ps.c_camera_transform.up * num3 * RUtility.FRAMETIME_FIXED * 0.5f;
                zero2 += ps.c_camera_transform.forward * num5 * RUtility.FRAMETIME_FIXED * 0.5f;
                ps.c_camera_transform.localPosition += zero2;
            }
            else
            {
                if (ps.c_player.cc_max_move)
                {
                    num5 = Mathf.Clamp(num5 * 1.2f, -1f, 1f);
                    num4 = Mathf.Clamp(num4 * 1.2f, -1f, 1f);
                }
                if (ps.c_player.m_unlock_boost && (ps.c_player.IsPressed(CCInput.USE_BOOST) || ps.m_charge_timer > 0f) && ps.m_boost_overheat_timer <= 0f)
                {
                    num4 *= ((!(ps.m_charge_timer > 0f)) ? getBoostSlide(ps) : 0.25f);
                    num3 *= ((!(ps.m_charge_timer > 0f)) ? getBoostSlide(ps) : 0.25f);
                    num5 = num;
                    num2 = 0f;
                    if (ps.c_player.m_overdrive)
                    {
                        ps.m_boost_heat = 0f;
                    }
                    else
                    {
                        if (GameplayManager.IsMultiplayerActive || !Player.CheatTurboThrusters)
                        {
                            ps.m_boost_heat += RUtility.FRAMETIME_FIXED;
                        }
                        if (ps.m_boost_heat >= ((!ps.c_player.m_unlock_boost_heatsink) ? 5f : 10f))
                        {
                            if (ps.isLocalPlayer && !NetworkSim.m_resimulating)
                            {
                                SFXCueManager.PlayRawSoundEffect2D(SoundEffect.hud_notify_ab_overheat, 0.35f);
                            }
                            ps.m_boost_overheat_timer = ((!ps.c_player.m_unlock_boost_heatsink) ? 5f : 5f);
                        }
                    }
                    if (!NetworkSim.m_resimulating)
                    {
                        if (!ps.m_boosting && ps.isLocalPlayer)
                        {
                            ps.c_player.PlayCameraShake(CameraShakeType.START_BOOST, 1f, 1f);
                            ps.UpdateBoostLoop();
                        }
                        if (MPSniperPackets.AlwaysUseEnergy() && !ps.c_player.m_unlock_accessory_free)
                        {
                            ps.c_player.UseEnergy(RUtility.FRAMETIME_FIXED * 0.5f);
                        }
                    }
                    ps.m_boosting = true;
                }
                else
                {
                    if (ps.c_player.IsPressed(CCInput.USE_BOOST))
                    {
                        num5 = 1f;
                    }
                    if (ps.m_boost_overheat_timer > 0f)
                    {
                        bool flag = ps.m_boost_overheat_timer > 0f;
                        if (GameplayManager.IsMultiplayerActive)
                        {
                            ps.m_boost_overheat_timer -= RUtility.FRAMETIME_FIXED;
                        }
                        else
                        {
                            ps.m_boost_overheat_timer -= RUtility.FRAMETIME_FIXED * ((!((float)ps.c_player.m_energy > 0f)) ? 0.5f : 1f);
                        }
                        if (flag && ps.m_boost_overheat_timer <= 0f && ps.isLocalPlayer && !NetworkSim.m_resimulating)
                        {
                            SFXCueManager.PlayRawSoundEffect2D(SoundEffect.hud_notify_ab_ready, 0.35f);
                        }
                        if (ps.c_player.m_unlock_boost_heatsink)
                        {
                            ps.m_boost_heat = ps.m_boost_overheat_timer * 2f;
                        }
                        else
                        {
                            ps.m_boost_heat = ps.m_boost_overheat_timer * 1f;
                        }
                    }
                    else
                    {
                        ps.m_boost_heat = Mathf.Max(0f, ps.m_boost_heat - RUtility.FRAMETIME_FIXED * ((!ps.c_player.m_unlock_boost_heatsink) ? 0.8f : 1.6f));
                    }
                    num2 = Mathf.Abs(num5) + Mathf.Abs(num4) + Mathf.Abs(num3);
                    if (!NetworkSim.m_resimulating && ps.m_boosting)
                    {
                        ps.BoostStopped();
                    }
                    ps.m_boosting = false;
                }
                if (!ps.m_boosting && num5 > 0f)
                {
                    num5 *= getForwardBoost();
                }
                if (!ps.m_boosting && ps.c_player.m_player_control_options.opt_trichord == 3 && num3 * num3 + num4 * num4 + num5 * num5 < getForwardBoost() * getForwardBoost())
                {
                    num3 *= getForwardBoost();
                    num4 *= getForwardBoost();
                }
                Vector3 move_dir = default(Vector3);
                move_dir.x = num4 * getCRight(ps).x + num5 * ps.c_forward.x + num3 * getCUp(ps).x;
                move_dir.y = num4 * getCRight(ps).y + num5 * ps.c_forward.y + num3 * getCUp(ps).y;
                move_dir.z = num4 * getCRight(ps).z + num5 * ps.c_forward.z + num3 * getCUp(ps).z;
                float num6 = ((!ps.m_boosting) ? getTcFalloffStart()[ps.c_player.m_player_control_options.opt_trichord] : num);
                float magnitude = move_dir.magnitude;
                if (magnitude > num6)
                {
                    float f2 = magnitude - num6;
                    f2 = Mathf.Pow(f2, 0.86f) * getTcFalloffSpd()[ps.c_player.m_player_control_options.opt_trichord];
                    f2 += num6;
                    move_dir = RUtility.Vec3Normalized(move_dir) * f2;
                }
                if (!ps.m_boosting)
                {
                    move_dir.x *= getTcAntiBoost()[ps.c_player.m_player_control_options.opt_trichord];
                    move_dir.y *= getTcAntiBoost()[ps.c_player.m_player_control_options.opt_trichord];
                    move_dir.z *= getTcAntiBoost()[ps.c_player.m_player_control_options.opt_trichord];
                    if (ps.c_player.m_unlock_fast_forward && num5 > 0f)
                    {
                        float num7 = num5 * 0.1f;
                        move_dir.x += num7 * ps.c_forward.x;
                        move_dir.y += num7 * ps.c_forward.y;
                        move_dir.z += num7 * ps.c_forward.z;
                    }
                }
                if (Player.CheatThrottled)
                {
                    float num8 = 1f;
                    move_dir.x += num8 * ps.c_forward.x;
                    move_dir.y += num8 * ps.c_forward.y;
                    move_dir.z += num8 * ps.c_forward.z;
                }
                float magnitude2 = ps.c_rigidbody.velocity.magnitude;
                Vector3 lhs = RUtility.Vec3Normalized(move_dir);
                float num9 = Vector3.Dot(lhs, RUtility.Vec3Normalized(ps.c_rigidbody.velocity));
                float num10 = num9 * magnitude2;
                if (num10 < getNoBonusSpd(ps))
                {
                    float num11 = Mathf.Clamp((getNoBonusSpd(ps) - num10) / getNoBonusSpd(ps), 0f, 1f);
                    if (move_dir.sqrMagnitude > 1f)
                    {
                        float num12 = num11 * getBonusSpdMultiplier(ps);
                        move_dir.x += num12 * lhs.x;
                        move_dir.y += num12 * lhs.y;
                        move_dir.z += num12 * lhs.z;
                    }
                    else
                    {
                        float num13 = 1f + num11 * getBonusSpdMultiplier(ps);
                        move_dir.x *= num13;
                        move_dir.y *= num13;
                        move_dir.z *= num13;
                    }
                }
                if (ps.c_player.m_overdrive)
                {
                    if (ps.m_boosting)
                    {
                        move_dir.x *= 1.15f;
                        move_dir.y *= 1.15f;
                        move_dir.z *= 1.15f;
                    }
                    else
                    {
                        move_dir.x *= 1.25f;
                        move_dir.y *= 1.25f;
                        move_dir.z *= 1.25f;
                    }
                }
                if (ps.m_stun_amt > 0f)
                {
                    float num14 = Mathf.Clamp(1f - ps.m_stun_amt * 2f, 0.2f, 1f);
                    move_dir.x *= num14;
                    move_dir.y *= num14;
                    move_dir.z *= num14;
                }
                if (ps.isLocalPlayer && getShowDebugSpeed(ps) == 1 && magnitude2 > 0.1f)
                {
                    GameManager.DebugOut("Accel Speed: " + RUtility.ConvertFloatTo2Dec(move_dir.magnitude) + " actual speed: " + RUtility.ConvertFloatTo2Dec(magnitude2));
                }
                float num15 = 0f;
                if (GameplayManager.IsMultiplayerActive)
                {
                    num15 = getSlideForceMp(ps)[ps.c_player.m_upgrade_level[3]];
                }
                else
                {
                    num15 = ((!GameplayManager.VRActive) ? getSlideForce()[ps.c_player.m_upgrade_level[3]] : getSlideForceVr(ps)[ps.c_player.m_upgrade_level[3]]);
                    if (Player.CheatTurboThrusters)
                    {
                        num15 *= 1.5f;
                    }
                }
                num15 *= ps.c_rigidbody.mass;
                if (ps.c_player.m_spectator)
                {
                    num15 *= 2f;
                }
                move_dir.x *= num15;
                move_dir.y *= num15;
                move_dir.z *= num15;
                if (!GameplayManager.IsMultiplayerActive)
                {
                    setBobbing(ps, (getBobbing(ps) + RUtility.FRAMETIME_FIXED * 1f) % ((float)Math.PI * 2f));
                    Vector3 insideUnitSphere = UnityEngine.Random.insideUnitSphere;
                    Vector3 randomBob = getRandomBob(ps);
                    randomBob.x = randomBob.x * 0.98f + insideUnitSphere.x * 0.02f;
                    randomBob.y = randomBob.y * 0.98f + insideUnitSphere.y * 0.02f;
                    randomBob.z = randomBob.z * 0.98f + insideUnitSphere.z * 0.02f;
                    randomBob.z *= 0.2f;
                    setRandomBob(ps, randomBob);
                    float num16 = 1.5f * ps.c_rigidbody.mass;
                    move_dir.x += randomBob.x * num16;
                    move_dir.y += randomBob.y * num16 + ps.c_rigidbody.mass * 0.15f * Mathf.Sin(getBobbing(ps));
                    move_dir.z += randomBob.z * num16;
                }
                if (!GameplayManager.IsMultiplayerActive)
                {
                    scaleMoveDir(ps, ref move_dir);
                }
                MPServerOptimization.force = move_dir;
                ps.c_rigidbody.AddForce(move_dir);
            }
            float num17 = 0f;
            float num18 = 0f;
            Vector2 zero3 = Vector2.zero;
            if (ps.c_player.m_player_control_options.opt_use_mouse > 0)
            {
                if (ps.c_player.m_player_control_options.opt_mouse_x == MouseMovement.TURN_LR && !ps.c_player.IsPressed(CCInput.SLIDE_MODIFIER))
                {
                    zero3.x = ps.c_player.cc_mouse_raw.x;
                }
                if (ps.c_player.m_player_control_options.opt_mouse_y == MouseMovement.TURN_UD && !ps.c_player.IsPressed(CCInput.SLIDE_MODIFIER))
                {
                    zero3.y = ps.c_player.cc_mouse_raw.y;
                }
            }
            bool flag2 = false;
            ps.m_prev_mouse_aim = ps.m_prev_mouse_aim * getMouseSmoothing(ps)[ps.c_player.m_player_control_options.opt_mouse_smooth] + zero3 * (1f - getMouseSmoothing(ps)[ps.c_player.m_player_control_options.opt_mouse_smooth]);
            zero3 = ps.m_prev_mouse_aim;
            if (zero3 != Vector2.zero)
            {
                flag2 = true;
                zero3.x *= (float)ps.c_player.m_player_control_options.opt_mouse_sens_x / 10f;
                zero3.y *= (float)ps.c_player.m_player_control_options.opt_mouse_sens_y / 10f;
                float num19 = 0.0083333f / RUtility.FRAMETIME_FIXED;
                if (GameplayManager.IsMultiplayerActive)
                {
                    zero3.x *= num19;
                    zero3.y *= num19;
                }
                zero3 = limitMouseXY(ps, zero3);
                if (!GameplayManager.IsMultiplayerActive && RUtility.FRAMETIME_FIXED > 0.085f)
                {
                    zero3.x /= num19;
                    zero3.x /= num19;
                }
                num17 = zero3.x;
                num18 = zero3.y * ((ps.c_player.m_player_control_options.opt_invert_mouse <= 0) ? 1f : (-1f));
            }
            else
            {
                num17 = ps.c_player.cc_turn_vec.y;
                num18 = ps.c_player.cc_turn_vec.x;
                float num20 = Mathf.Abs(num17 - ps.m_prev_turn_vec.y) / RUtility.FRAMETIME_FIXED;
                float num21 = Mathf.Abs(num18 - ps.m_prev_turn_vec.x) / RUtility.FRAMETIME_FIXED;
                ps.m_turn_slope.x = num21 * 0.4f + ps.m_turn_slope.x * 0.6f;
                ps.m_turn_slope.y = num20 * 0.4f + ps.m_turn_slope.y * 0.6f;
                if (Mathf.Abs(ps.m_turn_slope.x) < 0.0001f)
                {
                    ps.m_turn_slope.x = 0f;
                }
                if (Mathf.Abs(ps.m_turn_slope.y) < 0.0001f)
                {
                    ps.m_turn_slope.y = 0f;
                }
                if (ps.c_player.cc_max_turn)
                {
                    num17 = Mathf.Clamp(num17 * 1.2f, -1f, 1f);
                    num18 = Mathf.Clamp(num18 * 1.2f, -1f, 1f);
                    if (num21 > 0.1f || num20 > 0.1f)
                    {
                        ps.m_ramp_turn = Mathf.Max(ps.m_turn_slope.x * 0.25f, ps.m_turn_slope.y * 0.25f, ps.m_ramp_turn);
                        if (Mathf.Abs(ps.m_ramp_turn) < 0.0001f)
                        {
                            ps.m_ramp_turn = 0f;
                        }
                    }
                }
                ps.m_prev_turn_vec = ps.c_player.cc_turn_vec;
            }
            Vector2 vector = new Vector2(num17, num18);
            if (!flag2)
            {
                float magnitude3 = vector.magnitude;
                if (magnitude3 < 0.99f)
                {
                    num17 = Mathf.Pow(Mathf.Abs(vector.x), 1.5f) * ((!(num17 < 0f)) ? 1f : (-1f));
                    num18 = Mathf.Pow(Mathf.Abs(vector.y), 1.5f) * ((!(num18 < 0f)) ? 1f : (-1f));
                    ps.m_ramp_turn = 1f;
                }
                else
                {
                    if (magnitude3 > 1.1f)
                    {
                        vector.x /= magnitude3;
                        vector.y /= magnitude3;
                        num17 = 1.1f * vector.x;
                        num18 = 1.1f * vector.y;
                    }
                    ps.m_ramp_turn = Mathf.Min(PlayerShip.m_ramp_max[ps.c_player.m_player_control_options.opt_joy_ramp], ps.m_ramp_turn + RUtility.FRAMETIME_FIXED * PlayerShip.m_ramp_speed[ps.c_player.m_player_control_options.opt_joy_ramp]);
                    num17 *= ps.m_ramp_turn;
                    num18 *= ps.m_ramp_turn;
                }
                num17 = JoystickRotationFix.MaybeResetToInput(num17, ps.c_player.cc_turn_vec.y) * getTurnSpeedMultiplier(ps)[ps.c_player.m_player_control_options.opt_joy_speed] * JoystickRotationFix.MaybeScaleUpRotation();
                num18 = JoystickRotationFix.MaybeResetToInput(num18, ps.c_player.cc_turn_vec.x) * getTurnSpeedMultiplier(ps)[ps.c_player.m_player_control_options.opt_joy_speed] * JoystickRotationFix.MaybeScaleUpRotation();
            }
            num17 *= ((!(ps.m_charge_timer > 0f)) ? 1f : 0.1f);
            num18 *= ((!(ps.m_charge_timer > 0f)) ? 1f : 0.1f);
            int num22 = ps.c_player.m_player_control_options.opt_turn_speed_limit;
            if (GameplayManager.IsMultiplayerActive)
            {
                num22 = Mathf.Min(ps.m_turn_speed_mp, num22);
            }
            float num23 = PlayerShip.m_turn_speed_limit_acc[num22];
            if (ps.m_turn_overage_yaw != 0f)
            {
                if (Mathf.Abs(num17) > 0.5f)
                {
                    num17 += ps.m_turn_overage_yaw * 0.4f;
                }
                ps.m_turn_overage_yaw = 0f;
            }
            if (num17 < -num23)
            {
                ps.m_turn_overage_yaw += Mathf.Max(num17 + num23, -num23 / RUtility.FRAMETIME_FIXED * 0.15f);
                num17 = -num23;
            }
            else if (num17 > num23)
            {
                ps.m_turn_overage_yaw += Mathf.Min(num17 - num23, num23 / RUtility.FRAMETIME_FIXED * 0.15f);
                num17 = num23;
            }
            if (ps.m_turn_overage_pitch != 0f)
            {
                if (Mathf.Abs(num18) > 0.5f)
                {
                    num18 += ps.m_turn_overage_pitch * 0.4f;
                }
                ps.m_turn_overage_pitch = 0f;
            }
            num23 *= 0.75f;
            if (num18 < -num23)
            {
                ps.m_turn_overage_pitch += Mathf.Max(num18 + num23, -num23 / RUtility.FRAMETIME_FIXED * 0.15f);
                num18 = -num23;
            }
            else if (num18 > num23)
            {
                ps.m_turn_overage_pitch += Mathf.Min(num18 - num23, num23 / RUtility.FRAMETIME_FIXED * 0.15f);
                num18 = num23;
            }
            if (getShowDebugSpeed(ps) == 2 && ps.isLocalPlayer && Mathf.Abs(num17) > 0.1f)
            {
                GameManager.DebugOut(string.Concat("Turn speed: ", num17.ToString("f2"), " Turn velocity: ", ps.c_rigidbody.angularVelocity, " Mouse input: ", zero3.x.ToString("f2")));
            }
            num2 += Mathf.Abs(num18) + Mathf.Abs(num17);
            float num25 = -ps.c_player.cc_turn_vec.z;
            num25 *= getTurnSpeedMultiplier(ps)[MPServerOptimization.RollFixCheck(ps.c_player.m_player_control_options.opt_joy_speed_roll, flag2)];
            if (ps.c_player.m_player_control_options.opt_use_mouse > 0 && ps.c_player.m_player_control_options.opt_mouse_x == MouseMovement.ROLL_LR && !ps.c_player.IsPressed(CCInput.SLIDE_MODIFIER))
            {
                num25 += ps.c_player.cc_mouse_raw.x * (float)ps.c_player.m_player_control_options.opt_mouse_sens_x * -0.1f;
            }
            if (ps.m_vrsim_active && ps.isLocalPlayer)
            {
                if (ps.c_player.IsPressed(CCInput.ROLL_LEFT_90))
                {
                    num25 += 1f;
                }
                else if (ps.c_player.IsPressed(CCInput.ROLL_RIGHT_90))
                {
                    num25 -= 1f;
                }
                ps.c_camera_transform.Rotate(Vector3.forward, num25 * RUtility.FRAMETIME_FIXED * 50f);
                ps.c_camera_transform.Rotate(Vector3.right, num18 * RUtility.FRAMETIME_FIXED * 50f);
                ps.c_camera_transform.Rotate(Vector3.up, num17 * RUtility.FRAMETIME_FIXED * 50f);
            }
            else
            {
                if (ps.m_stun_amt > 0f)
                {
                    float num26 = Mathf.Clamp(1f - ps.m_stun_amt * 2f, 0.4f, 1f);
                    num17 *= num26;
                    num18 *= num26;
                    num25 *= num26;
                }
                float num27 = num17 * -25f;
                num27 = ((!flag2) ? (num27 / Mathf.Max(1f, getTurnSpeedMultiplier(ps)[ps.c_player.m_player_control_options.opt_joy_speed])) : (num27 * getMouseRolling(ps)[ps.c_player.m_player_control_options.opt_mouse_roll]));
                num27 = Mathf.Clamp(num27, -30f, 30f);
                ps.m_turning_bank = ps.m_turning_bank * 0.98f + num27 * 0.02f;
                if (Mathf.Abs(ps.m_turning_bank) < 0.0001f)
                {
                    ps.m_turning_bank = 0f;
                }
                ps.c_trans_ship.rotation = ps.c_transform_rotation;
                ps.c_trans_ship.Rotate(Vector3.forward, ps.m_turning_bank);
                float num28 = 5.8f * ((!MPServerOptimization.OverdriveCheck(ps.c_player)) ? 1f : 1.05f) * ((!GameplayManager.IsMultiplayerActive) ? 1f : 1.2f);
                num28 *= ps.c_rigidbody.mass;
                float num29 = num28 * num17;
                float num30 = num28 * num18 * 0.6f;
                float num31 = num28 * num25 * 1.2f;
                Vector3 torque = default(Vector3);
                torque.x = getCUp(ps).x * num29 + getCRight(ps).x * num30 + ps.c_forward.x * num31;
                torque.y = getCUp(ps).y * num29 + getCRight(ps).y * num30 + ps.c_forward.y * num31;
                torque.z = getCUp(ps).z * num29 + getCRight(ps).z * num30 + ps.c_forward.z * num31;
                MPServerOptimization.AccumulateTorque(torque);
                ps.c_rigidbody.AddTorque(torque);
                if (ps.c_player.m_player_control_options.opt_aim_assist > 0)
                {
                    num2 = Mathf.Min(1f, num2);
                    setMovingOrAiming(ps, 0.9f * getMovingOrAiming(ps) + num2 * 0.1f);
                    if (getAimAssistTransform(ps) != null && getMovingOrAiming(ps) > 0.001f)
                    {
                        setAimAssistFade(ps, Mathf.Min(1f, getAimAssistFade(ps) + 0.05f));
                        doAutoAim(ps, 0.5f + getMovingOrAiming(ps) * 0.5f);
                    }
                    else
                    {
                        setAimAssistFade(ps, Mathf.Max(0f, getAimAssistFade(ps) - 0.2f));
                    }
                }
                bool isMultiplayerActive = GameplayManager.IsMultiplayerActive;
                float roll90_remaining;
                if (ps.m_roll90_remaining < 0f)
                {
                    roll90_remaining = ps.m_roll90_remaining;
                    ps.m_roll90_remaining = Mathf.Min(ps.m_roll90_remaining - 0.08f * ps.m_roll90_remaining, 0f);
                    if (isMultiplayerActive)
                    {
                        ps.m_roll90_remaining = Mathf.Min(ps.m_roll90_remaining - 0.08f * ps.m_roll90_remaining, 0f);
                    }
                }
                else
                {
                    roll90_remaining = ps.m_roll90_remaining;
                    ps.m_roll90_remaining = Mathf.Max(ps.m_roll90_remaining - 0.08f * ps.m_roll90_remaining, 0f);
                    if (isMultiplayerActive)
                    {
                        ps.m_roll90_remaining = Mathf.Max(ps.m_roll90_remaining - 0.08f * ps.m_roll90_remaining, 0f);
                    }
                }
                if (Mathf.Abs(ps.m_roll90_remaining) < 1E-05f)
                {
                    ps.m_roll90_remaining = 0f;
                }
                if (Mathf.Abs(roll90_remaining) > 0.05f)
                {
                    Vector3 torque2 = ps.c_forward * (ps.c_rigidbody.mass * getRoll90Force(ps) * ((!GameplayManager.IsMultiplayerActive) ? 1f : 1.2f) * roll90_remaining);
                    MPServerOptimization.AccumulateTorque(torque2);
                    ps.c_rigidbody.AddTorque(torque2);
                }
                if (ps.c_player.m_player_control_options.opt_auto_leveling > 0)
                {
                    bool flag3 = true;
                    if (Mathf.Abs(roll90_remaining) > 0.1f || Mathf.Abs(num25) > 0.1f)
                    {
                        flag3 = false;
                    }
                    Vector3 eulerAngles = ps.c_transform_rotation.eulerAngles;
                    float num32 = 0f;
                    if (flag3)
                    {
                        float z = eulerAngles.z;
                        float num33 = getAutolevelRollSpeeds(ps)[ps.c_player.m_player_control_options.opt_auto_leveling];
                        float diff;
                        if (eulerAngles.x < 40f || eulerAngles.x > 320f)
                        {
                            setAutolevelFadeIn(ps, Mathf.Min(getAutolevelFadeIn(ps) + 0.01f, 1f));
                            z = autoLevelRoll(ps, eulerAngles.z, 52.5f, 4f, out diff);
                            num32 = (z - eulerAngles.z) * num33 * diff;
                            Vector3 torque4 = ps.c_forward * (ps.c_rigidbody.mass * num32 * getAutolevelFadeIn(ps));
                            MPServerOptimization.AccumulateTorque(torque4);
                            ps.c_rigidbody.AddTorque(torque4);
                        }
                        else if (eulerAngles.x > 55f)
                        {
                            setAutolevelFadeIn(ps, Mathf.Min(getAutolevelFadeIn(ps) + 0.01f, 1f));
                            Quaternion quaternion = ps.c_transform_rotation;
                            Vector3 eulerAngles2 = (getAxisQuat(ps) * quaternion).eulerAngles;
                            z = autoLevelRoll(ps, eulerAngles2.z, 45f, 4f, out diff);
                            num32 = (z - eulerAngles2.z) * num33 * diff;
                            Vector3 torque3 = ps.c_forward * (ps.c_rigidbody.mass * num32 * getAutolevelFadeIn(ps) * 0.6f);
                            MPServerOptimization.AccumulateTorque(torque3);
                            ps.c_rigidbody.AddTorque(torque3);
                        }
                        else
                        {
                            setAutolevelFadeIn(ps, 0f);
                        }
                    }
                }
            }
            if (getPlayerPositionQueueLength(ps) != 0)
            {
                setMovementVectorFrameCount(ps, getMovementVectorFrameCount(ps) + 1);
                ps.m_movement_vector_valid = getMovementVectorFrameCount(ps) >= getPlayerPositionQueueLength(ps);
                setPlayerPositionQueueIndex(ps, (getPlayerPositionQueueIndex(ps) + 1) % getPlayerPositionQueueLength(ps));
                getPlayerPositionQueue(ps)[getPlayerPositionQueueIndex(ps)] = ps.c_transform.localPosition;
                if (ps.m_movement_vector_valid)
                {
                    ps.m_player_movement_vector = getPlayerPositionQueue(ps)[getPlayerPositionQueueIndex(ps)] - getPlayerPositionQueue(ps)[(getPlayerPositionQueueIndex(ps) + 1) % getPlayerPositionQueueLength(ps)];
                }
            }
            if (GameplayManager.IsMultiplayerActive && ps.c_mesh_collider_trans != null && ps.c_transform != null)
            {
                ps.c_mesh_collider_trans.localPosition = ps.c_transform.localPosition;
            }
        }
    }
}
