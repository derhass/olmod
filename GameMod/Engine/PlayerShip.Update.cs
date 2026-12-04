using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        static readonly Func<PlayerShip, float> getRefireChargeTime = EngineAccess.Getter<PlayerShip, float>("m_refire_charge_time");
        static readonly Action<PlayerShip, float> setRefireChargeTime = EngineAccess.Setter<PlayerShip, float>("m_refire_charge_time");
        static readonly Func<PlayerShip, float> getLavaDmg = EngineAccess.Getter<PlayerShip, float>("m_lava_dmg");
        static readonly Action<PlayerShip, float> setLavaDmg = EngineAccess.Setter<PlayerShip, float>("m_lava_dmg");
        static readonly Func<PlayerShip, float> getBoostLoopVolume = EngineAccess.Getter<PlayerShip, float>("m_boost_loop_volume");
        static readonly Action<PlayerShip, float> setBoostLoopVolume = EngineAccess.Setter<PlayerShip, float>("m_boost_loop_volume");
        static readonly Func<PlayerShip, float> getBoostLoopBaseVol = EngineAccess.Getter<PlayerShip, float>("m_boost_loop_base_vol");
        static readonly Func<PlayerShip, int> getBoostLoopIndex = EngineAccess.Getter<PlayerShip, int>("m_boost_loop_index");
        static readonly Func<PlayerShip, float> getBoostShake = EngineAccess.Getter<PlayerShip, float>("m_boost_shake");
        static readonly Action<PlayerShip, float> setBoostShake = EngineAccess.Setter<PlayerShip, float>("m_boost_shake");
        static readonly Func<PlayerShip, float> getBoostZoom = EngineAccess.Getter<PlayerShip, float>("m_boost_zoom");
        static readonly Action<PlayerShip, float> setBoostZoom = EngineAccess.Setter<PlayerShip, float>("m_boost_zoom");
        static readonly Func<PlayerShip, Color> getColorBoostOff = EngineAccess.Getter<PlayerShip, Color>("m_color_boost_off");
        static readonly Func<PlayerShip, Color> getColorBoostOn = EngineAccess.Getter<PlayerShip, Color>("m_color_boost_on");
        static readonly Func<PlayerShip, float> getLockonTimer = EngineAccess.Getter<PlayerShip, float>("m_lockon_timer");
        static readonly Action<PlayerShip, float> setLockonTimer = EngineAccess.Setter<PlayerShip, float>("m_lockon_timer");
        static readonly Func<PlayerShip, Quaternion> getHeadlight1Rot = EngineAccess.Getter<PlayerShip, Quaternion>("_headlight1Rot");
        static readonly Func<PlayerShip, Quaternion> getHeadlight2Rot = EngineAccess.Getter<PlayerShip, Quaternion>("_headlight2Rot");
        static readonly Func<PlayerShip, Quaternion> getHeadlightFarRot = EngineAccess.Getter<PlayerShip, Quaternion>("_headlightFarRot");
        static readonly Func<PlayerShip, float> getZoomAmt = EngineAccess.Getter<PlayerShip, float>("m_zoom_amt");
        static readonly Func<PlayerShip, bool> getFlakRangeActive = EngineAccess.Getter<PlayerShip, bool>("m_flak_range_active");
        static readonly Action<PlayerShip, bool> setFlakRangeActive = EngineAccess.Setter<PlayerShip, bool>("m_flak_range_active");
        static readonly Func<PlayerShip, bool> getCloakEffectOn = EngineAccess.Getter<PlayerShip, bool>("m_cloak_effect_on");
        static readonly Func<PlayerShip, float> getRandomTimer = EngineAccess.Getter<PlayerShip, float>("m_random_timer");
        static readonly Action<PlayerShip, float> setRandomTimer = EngineAccess.Setter<PlayerShip, float>("m_random_timer");
        static readonly Func<bool> getRearViewActive = EngineAccess.StaticGetter<bool>(typeof(PlayerShip), "m_rear_view_active");
        static readonly Func<Quaternion> getRearViewRotation = EngineAccess.StaticGetter<Quaternion>(typeof(PlayerShip), "m_rear_view_rotation");
        static readonly Action<PlayerShip> updateDamagePoints = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "UpdateDamagePoints");
        static readonly Action<PlayerShip> deadUpdate = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "DeadUpdate");
        static readonly Action<PlayerShip> dyingUpdate = EngineAccess.Method<Action<PlayerShip>>(typeof(PlayerShip), "DyingUpdate");
        static readonly Func<PlayerShip, Quaternion, float, Quaternion> angleSpreadX = EngineAccess.Method<Func<PlayerShip, Quaternion, float, Quaternion>>(typeof(PlayerShip), "AngleSpreadX");
        static readonly Func<PlayerShip, Quaternion, float, Quaternion> angleSpreadY = EngineAccess.Method<Func<PlayerShip, Quaternion, float, Quaternion>>(typeof(PlayerShip), "AngleSpreadY");
        static readonly Func<PlayerShip, Quaternion, float, Quaternion> angleSpreadZ = EngineAccess.Method<Func<PlayerShip, Quaternion, float, Quaternion>>(typeof(PlayerShip), "AngleSpreadZ");
        static readonly Func<PlayerShip, Quaternion, float, Quaternion> angleRandomize = EngineAccess.Method<Func<PlayerShip, Quaternion, float, Quaternion>>(typeof(PlayerShip), "AngleRandomize");

        public static void Update(PlayerShip ps)
        {
            if ((GameplayManager.m_gameplay_state != GameplayState.PLAYING || ps.c_player.m_pregame) && ps.isLocalPlayer)
            {
                PlayerShip.m_hud_fade_in = Mathf.Max(1f, PlayerShip.m_hud_fade_in + RUtility.FRAMETIME_GAME);
                UIElement.HUD_ALPHA = Mathf.Min(PlayerShip.m_hud_fade_in, UIElement.HUD_ALPHA);
            }
            if (!GameManager.m_initialized || GameplayManager.GamePaused)
            {
                return;
            }
            ps.c_player.DoFrame();
            setRefireChargeTime(ps, getRefireChargeTime(ps) - RUtility.FRAMETIME_GAME * ((!ps.c_player.m_overdrive) ? 1f : 2f));
            setRefireChargeTime(ps, Mathf.Clamp(getRefireChargeTime(ps), 0f, float.PositiveInfinity));
            ps.m_refire_time -= RUtility.FRAMETIME_GAME * ((!ps.c_player.m_overdrive) ? 1f : 1.5f);
            ps.m_refire_time = Mathf.Clamp(ps.m_refire_time, 0f, float.PositiveInfinity);
            ps.m_refire_missile_time -= RUtility.FRAMETIME_GAME;
            ps.m_refire_missile_time = Mathf.Clamp(ps.m_refire_missile_time, 0f, float.PositiveInfinity);
            ps.m_refire_flare_time -= RUtility.FRAMETIME_GAME;
            ps.c_lights[4].intensity = ps.c_lights[4].intensity * 0.95f;
            if (Server.IsActive() && ps.c_player.m_unlock_headlight && ps.m_headlights_on && !ps.c_player.m_unlock_accessory_free)
            {
                ps.c_player.UseEnergy(0.3f * RUtility.FRAMETIME_GAME);
            }
            ps.m_damage_flash_ui = Mathf.Max(0f, ps.m_damage_flash_ui - RUtility.FRAMETIME_GAME * 0.5f);
            ps.m_damage_flash_slow = Mathf.Max(0f, ps.m_damage_flash_slow - RUtility.FRAMETIME_GAME * 1f);
            ps.m_damage_flash_fast = Mathf.Clamp(ps.m_damage_flash_fast - RUtility.FRAMETIME_GAME * 3f, 0f, 1.5f);
            ps.m_pickup_flash = Mathf.Clamp(ps.m_pickup_flash - RUtility.FRAMETIME_GAME * 2f, 0f, 1f);
            ps.m_energy_flash = Mathf.Clamp(ps.m_energy_flash - RUtility.FRAMETIME_GAME * 1.5f, 0f, 1f);
            setLavaDmg(ps, Mathf.Min(1f, getLavaDmg(ps) + RUtility.FRAMETIME_GAME * 3f));
            ps.m_stun_amt = Mathf.Max(0f, ps.m_stun_amt - RUtility.FRAMETIME_GAME);
            if (ps.isLocalPlayer)
            {
                UIElement.HUD_ALPHA = Mathf.Min(1f, UIElement.HUD_ALPHA + Mathf.Min(RUtility.FRAMETIME_GAME, 0.02f));
            }
            updateDamagePoints(ps);
            ps.UpdateMaterial(false);
            Vector3 camera_shake;
            Vector3 player_shake;
            GameManager.m_shake_manager.CalculateShakes(out camera_shake, out player_shake);
            if (GameplayManager.VRActive)
            {
                camera_shake *= 0.5f;
                player_shake *= 0.5f;
            }
            switch (MenuManager.opt_hud_shake)
            {
                case 0:
                    camera_shake *= 0f;
                    break;
                case 1:
                    camera_shake *= 0.5f;
                    break;
            }
            if (player_shake != Vector3.zero && ps.isLocalPlayer && !GameplayManager.IsMultiplayer)
            {
                ps.c_rigidbody.AddTorque(ps.c_transform_rotation * (player_shake * (ps.c_rigidbody.mass * 20f)));
            }
            if (((bool)ps.m_dead || (bool)ps.m_dying) && GameplayManager.IsMultiplayerActive && ps.isLocalPlayer)
            {
                if (!PlayerShip.m_typing_in_chat)
                {
                    if (Controls.JustPressed(CCInput.FIRE_MISSILE) && NetworkMatch.m_force_loadout == 0 && (float)ps.m_dying_timer < 2.5f)
                    {
                        ps.c_player.CallCmdToggleLoadout();
                        MenuManager.PlayCycleSound(1f, 1f);
                    }
                    if (Controls.JustPressed(CCInput.FIRE_FLARE))
                    {
                        UIElement.ReadyToRespawn = !UIElement.ReadyToRespawn;
                        if (ps.m_dead_timer > 0f)
                        {
                            MenuManager.PlayCycleSound(1f, 1f);
                        }
                    }
                    if (Controls.JustPressed(CCInput.PAUSE) && !PlayerShip.DeathPaused && UIElement.RespawnTimer > 1f && (ps.m_dead_timer > 0.5f || !UIElement.ReadyToRespawn) && NetworkMatch.GetMatchState() == MatchState.PLAYING)
                    {
                        UIElement.ReadyToRespawn = false;
                        if (ps.vr_parent == null)
                        {
                            ps.vr_parent = new GameObject("VR_death_cam_parent");
                        }
                        ps.vr_parent.transform.position = ps.c_camera_transform.position;
                        ps.vr_parent.transform.rotation = ps.c_camera_transform.rotation;
                        ps.c_camera_transform.parent = ps.vr_parent.transform;
                        ps.c_camera_transform.localPosition = Vector3.zero;
                        ps.c_camera_transform.localRotation = Quaternion.identity;
                        ps.c_viewer.c_ui_mesh_transform.parent = ps.vr_parent.transform;
                        ps.c_viewer.c_ui_mesh_transform.localPosition = Vector3.zero;
                        ps.c_viewer.c_ui_mesh_transform.localRotation = Quaternion.identity;
                        UIManager.ClearOverlayElement(1);
                        UIManager.ShowCinematicBars(false, false);
                        UIManager.SetOverlayAntiAlias(false);
                        GameplayManager.SwitchToMenu(MenuState.PAUSE_MENU);
                        PlayerShip.DeathPaused = true;
                    }
                }
                GameplayManager.ShowMpScoreboard = Controls.IsPressed(CCInput.VIEW_MAP);
                MPLoadouts.LoadoutSelect(ps);
            }
            if (ps.m_boosting && !ps.m_dead && !ps.m_dying)
            {
                setBoostLoopVolume(ps, Mathf.Min(1f, getBoostLoopVolume(ps) + getBoostLoopBaseVol(ps) * 0.8f * RUtility.FRAMETIME_GAME));
                if (ps.isLocalPlayer)
                {
                    setBoostShake(ps, Mathf.Min(1f, getBoostShake(ps) + RUtility.FRAMETIME_GAME * 1.5f));
                    setBoostZoom(ps, Mathf.Min(1f, getBoostZoom(ps) + RUtility.FRAMETIME_GAME * 1f));
                    ps.m_boost_ui_fade = Mathf.Min(1f, ps.m_boost_ui_fade + RUtility.FRAMETIME_UI * 4f);
                    GameManager.m_audio.SetSoundVolume(getBoostLoopIndex(ps), getBoostLoopVolume(ps));
                }
                else if ((bool)ps.m_boost_transform)
                {
                    ps.m_boost_transform.position = ps.c_transform_position;
                    GameManager.m_audio.SetSoundVolume(getBoostLoopIndex(ps), getBoostLoopVolume(ps) * 0.5f);
                }
                ps.c_lights[3].color = Color.Lerp(getColorBoostOff(ps), getColorBoostOn(ps), getBoostShake(ps));
                ps.c_lights[3].intensity = Mathf.Max((!ps.m_headlights_on) ? 0.2f : 0.8f, getBoostShake(ps) * UnityEngine.Random.Range(1.8f, 2.2f));
            }
            else
            {
                if (ps.isLocalPlayer)
                {
                    setBoostShake(ps, Mathf.Max(0f, getBoostShake(ps) - RUtility.FRAMETIME_GAME * 2f));
                    setBoostZoom(ps, Mathf.Max(0f, getBoostZoom(ps) - RUtility.FRAMETIME_GAME * 3f));
                    ps.m_boost_ui_fade = Mathf.Max(0f, ps.m_boost_ui_fade - RUtility.FRAMETIME_UI * 4f);
                }
                else if ((bool)ps.m_boost_transform)
                {
                    ps.m_boost_transform.position = ps.c_transform_position;
                }
                ps.c_lights[3].intensity = Mathf.Max((!ps.m_headlights_on) ? 0.1f : 0.6f, ps.c_lights[3].intensity - RUtility.FRAMETIME_UI * 10f);
                ps.c_lights[3].color = Color.Lerp(getColorBoostOff(ps), getColorBoostOn(ps), getBoostShake(ps));
                if (getBoostLoopIndex(ps) > -1)
                {
                    setBoostLoopVolume(ps, Mathf.Max(0f, getBoostLoopVolume(ps) - getBoostLoopBaseVol(ps) * 2f * RUtility.FRAMETIME_GAME));
                    GameManager.m_audio.SetSoundVolume(getBoostLoopIndex(ps), getBoostLoopVolume(ps) * ((!ps.isLocalPlayer) ? 0.5f : 1f));
                    if (getBoostLoopVolume(ps) <= 0f)
                    {
                        ps.StopBoostLoop();
                    }
                }
            }
            if ((bool)ps.m_dead)
            {
                if (NetworkManager.IsMultiplayerSceneLoaded())
                {
                    NetworkSpawnPlayer.DeadUpdate(ps);
                }
                else
                {
                    deadUpdate(ps);
                }
                return;
            }
            if ((bool)ps.m_dying)
            {
                GameplayManager.WheelSelectActive = false;
                dyingUpdate(ps);
                return;
            }
            ps.m_lock_flash = Mathf.Max(0f, ps.m_lock_flash - RUtility.FRAMETIME_GAME * 4f);
            if (Projectile.PlayerLockOnMinDistanceSq < 9998f)
            {
                float num = (float)Math.Sqrt(Projectile.PlayerLockOnMinDistanceSq);
                setLockonTimer(ps, getLockonTimer(ps) + Mathf.Min(10f * RUtility.FRAMETIME_GAME, RUtility.FRAMETIME_GAME + 0.4f / num));
                if (getLockonTimer(ps) > 1f)
                {
                    if (Projectile.PlayerLockOnCreeper)
                    {
                        MPDirectionalWarning.PlayCueWarning(SFXCue.hud_notify_creeper_lock, 0.8f - num * 0.01f, 0.05f - num * 0.003f, 0f, false);
                    }
                    else
                    {
                        MPDirectionalWarning.PlayCueWarning(SFXCue.hud_notify_homing_lock, 0.8f - num * 0.01f, 0.05f - num * 0.003f, 0f, false);
                    }
                    setLockonTimer(ps, getLockonTimer(ps) - 1f);
                    ps.m_lock_flash = 1f;
                }
                Projectile.PlayerLockOnMinDistanceSq = 9999f;
            }
            Vector2 lastPos = Vector2.zero;
            if (!GameplayManager.IsMultiplayer && MenuManager.opt_use_tobii_headlights && UIManager.GetEyeTrackingActivePos(ref lastPos, true))
            {
                Vector3 direction = ps.c_camera.ScreenPointToRay(lastPos).direction;
                ps.c_lights[2].transform.forward = direction;
            }
            else
            {
                ps.c_lights[0].transform.localRotation = getHeadlight1Rot(ps);
                ps.c_lights[1].transform.localRotation = getHeadlight2Rot(ps);
                ps.c_lights[2].transform.localRotation = getHeadlightFarRot(ps);
            }
            Quaternion quaternion = ps.c_trans_ship.rotation;
            if (!GameplayManager.VRActive && ps.isLocalPlayer)
            {
                quaternion = angleSpreadX(ps, quaternion, camera_shake.x);
                quaternion = angleSpreadY(ps, quaternion, camera_shake.y);
                quaternion = angleSpreadZ(ps, quaternion, camera_shake.z);
                quaternion = angleRandomize(ps, quaternion, getBoostShake(ps) * 0.25f);
            }
            ps.c_cam_controller.transform.rotation = quaternion;
            if (!GameplayManager.VRActive)
            {
                GameManager.GOAL_FOV = Viewer.SCREEN_FOV * getZoomAmt(ps) + getBoostZoom(ps) * 5f;
            }
            if (ps.isLocalPlayer)
            {
                if (!getFlakRangeActive(ps))
                {
                    ps.FlakInRange = false;
                    if (ps.c_player.m_weapon_type == WeaponType.FLAK)
                    {
                        ps.UpdateFlakRangeFinder();
                        setFlakRangeActive(ps, true);
                        TriggerFlakRange.FlakTarget = false;
                        ps.c_flak_range_go.SetActive(true);
                    }
                }
                else if (ps.c_player.m_weapon_type != WeaponType.FLAK)
                {
                    ps.c_flak_range_go.SetActive(false);
                    setFlakRangeActive(ps, false);
                    ps.FlakInRange = false;
                }
                else
                {
                    ps.FlakInRange = TriggerFlakRange.FlakTarget;
                }
                if (Player.CheatHeal)
                {
                    PlayerShip.m_heal_timer -= RUtility.FRAMETIME_GAME;
                    if (PlayerShip.m_heal_timer < 0f)
                    {
                        PlayerShip.m_heal_timer = 0.5f + ps.c_rigidbody.velocity.magnitude * 0.05f;
                        if ((float)ps.c_player.m_hitpoints < 99.99f)
                        {
                            ps.c_player.AddArmor(1f, true, false);
                        }
                    }
                }
            }
            if (GameManager.c_trackIR != null && GameplayManager.m_gameplay_state != GameplayState.EXIT && GameManager.c_trackIR.m_poseChanged)
            {
                ps.c_camera_transform.localPosition = ps.c_viewer.m_cockpit_offset + GameManager.c_trackIR.m_posePosition;
                ps.c_camera_transform.rotation = ps.c_cam_controller.rotation;
                ps.c_camera_transform.localRotation = ((!getRearViewActive()) ? Quaternion.identity : getRearViewRotation()) * GameManager.c_trackIR.m_poseOrientation;
            }
            if (ps.m_spawn_effect_on)
            {
                ps.DrawSpawnMesh();
            }
            if (getCloakEffectOn(ps))
            {
                ps.DrawEffectMesh((MenuManager.gfx_shaders_simpler != 1) ? UIManager.gm.m_cloak_material : UIManager.gm.m_simple_cloak[1], -1f, true);
            }
            if (ps.c_player.m_overdrive)
            {
                ps.m_pull_effect_amt = Mathf.Max(UnityEngine.Random.Range(0.6f, 0.9f), ps.m_pull_effect_amt);
            }
            if (ps.m_pull_effect_amt > 0f)
            {
                if (ps.IsCockpitVisible || !ps.isLocalPlayer)
                {
                    ps.DrawEffectMesh(UIManager.gm.m_pull_material, ps.m_pull_effect_amt * ps.m_pull_effect_amt, false);
                }
                ps.m_pull_effect_amt -= RUtility.FRAMETIME_GAME * 3f;
            }
            if (ps.m_thunder_power > 0f && (ps.IsCockpitVisible || !ps.isLocalPlayer))
            {
                ps.DrawEffectMeshWeapon(UIManager.gm.m_pull_material, ps.m_thunder_power * ps.m_thunder_power * 3f);
            }
            if (ps.c_player.m_invulnerable)
            {
                if (ps.isLocalPlayer)
                {
                    ps.m_energy_flash = Mathf.Max(UnityEngine.Random.Range(0.4f, 0.45f), ps.m_energy_flash);
                }
                else
                {
                    ps.m_energy_flash = Mathf.Max(UnityEngine.Random.Range(0.9f, 1f), ps.m_energy_flash);
                }
            }
            if (ps.m_damage_flash_fast > 0f && !ps.isLocalPlayer)
            {
                ps.DrawEffectMesh(MPTeams.LoadDamageMaterial(ps), ps.m_damage_flash_fast * 0.75f, false);
            }
            if (ps.m_energy_flash > 0f && (ps.IsCockpitVisible || !ps.isLocalPlayer))
            {
                ps.DrawEffectMesh(UIManager.gm.m_energy_material, ps.m_energy_flash, false);
            }
            if (ps.isLocalPlayer && ps.c_player.m_cloaked)
            {
                UIElement.HUD_ALPHA = Mathf.Max(0.6f, UIElement.HUD_ALPHA - RUtility.FRAMETIME_GAME * 3f);
            }
            if (ps.c_player.m_remote_player && !ps.c_player.m_pregame)
            {
                ps.UpdateThrusters();
            }
            setRandomTimer(ps, getRandomTimer(ps) - RUtility.FRAMETIME_GAME);
            if (getRandomTimer(ps) < 0f)
            {
                int num2 = (int)(UnityEngine.Random.value * 1024f);
                if ((num2 & 1) != 0)
                {
                    ps.m_dying.RandomizeCryptoKey();
                }
                if ((num2 & 2) != 0)
                {
                    ps.m_dying_timer.RandomizeCryptoKey();
                }
                if ((num2 & 4) != 0)
                {
                    ps.m_dead.RandomizeCryptoKey();
                }
                setRandomTimer(ps, UnityEngine.Random.Range(0.2f, 0.9f));
            }
        }
    }
}
