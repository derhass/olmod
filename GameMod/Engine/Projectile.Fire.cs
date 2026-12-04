using System;
using System.Collections.Generic;
using GameMod.Core;
using GameMod.Replay;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class ProjectileOverride
    {
        static readonly Func<Projectile, WeaponUnlock> getUpgrade = EngineAccess.Getter<Projectile, WeaponUnlock>("m_upgrade");
        static readonly Action<Projectile, WeaponUnlock> setUpgrade = EngineAccess.Setter<Projectile, WeaponUnlock>("m_upgrade");
        static readonly Func<Projectile, List<GameObject>> getPassthruList = EngineAccess.Getter<Projectile, List<GameObject>>("m_passthru_list");
        static readonly Func<Projectile, float> getLifetime = EngineAccess.Getter<Projectile, float>("m_lifetime");
        static readonly Action<Projectile, float> setLifetime = EngineAccess.Setter<Projectile, float>("m_lifetime");
        static readonly Func<Projectile, float> getInitSpeed = EngineAccess.Getter<Projectile, float>("m_init_speed");
        static readonly Action<Projectile, float> setInitSpeed = EngineAccess.Setter<Projectile, float>("m_init_speed");
        static readonly Func<Projectile, float> getDamage = EngineAccess.Getter<Projectile, float>("m_damage");
        static readonly Action<Projectile, float> setDamage = EngineAccess.Setter<Projectile, float>("m_damage");
        static readonly Func<Projectile, float> getPushForce = EngineAccess.Getter<Projectile, float>("m_push_force");
        static readonly Action<Projectile, float> setPushForce = EngineAccess.Setter<Projectile, float>("m_push_force");
        static readonly Func<Projectile, float> getPushTorque = EngineAccess.Getter<Projectile, float>("m_push_torque");
        static readonly Action<Projectile, float> setPushTorque = EngineAccess.Setter<Projectile, float>("m_push_torque");
        static readonly Func<Projectile, float> getStrength = EngineAccess.Getter<Projectile, float>("m_strength");
        static readonly Action<Projectile, float> setStrength = EngineAccess.Setter<Projectile, float>("m_strength");
        static readonly Func<Projectile, float> getVelInherit = EngineAccess.Getter<Projectile, float>("m_vel_inherit");
        static readonly Action<Projectile, float> setVelInherit = EngineAccess.Setter<Projectile, float>("m_vel_inherit");
        static readonly Func<Projectile, ParticleElement> getTrailEffectPe = EngineAccess.Getter<Projectile, ParticleElement>("m_trail_effect_pe");
        static readonly Action<Projectile, ParticleElement> setTrailEffectPe = EngineAccess.Setter<Projectile, ParticleElement>("m_trail_effect_pe");
        static readonly Action<Projectile, ParticleElement> setTrailRendererPe = EngineAccess.Setter<Projectile, ParticleElement>("m_trail_renderer_pe");
        static readonly Action<Projectile, FXWeaponExplosion> setDeathParticleOverride = EngineAccess.Setter<Projectile, FXWeaponExplosion>("m_death_particle_override");
        static readonly Func<Projectile, Transform> getCurTarget = EngineAccess.Getter<Projectile, Transform>("m_cur_target");
        static readonly Action<Projectile, Transform> setCurTarget = EngineAccess.Setter<Projectile, Transform>("m_cur_target");
        static readonly Action<Projectile, Robot> setCurTargetRobot = EngineAccess.Setter<Projectile, Robot>("m_cur_target_robot");
        static readonly Func<Projectile, Player> getCurTargetPlayer = EngineAccess.Getter<Projectile, Player>("m_cur_target_player");
        static readonly Action<Projectile, Player> setCurTargetPlayer = EngineAccess.Setter<Projectile, Player>("m_cur_target_player");
        static readonly Func<Projectile, float> getNoTargetSpin = EngineAccess.Getter<Projectile, float>("m_no_target_spin");
        static readonly Action<Projectile, float> setNoTargetSpin = EngineAccess.Setter<Projectile, float>("m_no_target_spin");
        static readonly Func<Projectile, float> getNoTargetStrength = EngineAccess.Getter<Projectile, float>("m_no_target_strength");
        static readonly Action<Projectile, float> setNoTargetStrength = EngineAccess.Setter<Projectile, float>("m_no_target_strength");
        static readonly Func<Projectile, float> getTargetTimer = EngineAccess.Getter<Projectile, float>("m_target_timer");
        static readonly Action<Projectile, float> setTargetTimer = EngineAccess.Setter<Projectile, float>("m_target_timer");
        static readonly Action<Projectile, int> setBounces = EngineAccess.Setter<Projectile, int>("m_bounces");
        static readonly Action<Projectile, bool> setBounceAllow = EngineAccess.Setter<Projectile, bool>("m_bounce_allow");
        static readonly Func<Projectile, float> getHomingCurStrength = EngineAccess.Getter<Projectile, float>("m_homing_cur_strength");
        static readonly Action<Projectile, float> setHomingCurStrength = EngineAccess.Setter<Projectile, float>("m_homing_cur_strength");
        static readonly Func<Projectile, ProjElement> getProjElement = EngineAccess.Getter<Projectile, ProjElement>("m_proj_element");
        static readonly Func<Projectile, bool> isOwnedByPlayer = EngineAccess.Method<Func<Projectile, bool>>(typeof(Projectile), "IsOwnedByPlayer");

        public static ParticleElement Fire(Projectile proj, Vector3 pos, Quaternion rot, GameObject owner, ProjTeam team, float strength, WeaponUnlock upgrade_lvl, bool save_pos, int slot)
        {
            proj.m_projectile_id = Projectile.m_projectile_id_next++;
            UpdateDynamicManager.AddProjectile(proj);
            proj.c_rigidbody.mass = proj.m_original_mass;
            proj.m_alive = true;
            getProjElement(proj).m_alive = true;
            setBounces(proj, 0);
            setBounceAllow(proj, true);
            setCurTarget(proj, null);
            setCurTargetRobot(proj, null);
            setCurTargetPlayer(proj, null);
            setHomingCurStrength(proj, 0f);
            setTargetTimer(proj, 0f);
            setNoTargetSpin(proj, (!MultiplayerProjectiles.MultiplayerBehaviour()) ? UnityEngine.Random.Range(0f, (float)Math.PI * 2f) : (pos.x + pos.y + pos.z));
            setNoTargetStrength(proj, 0f);
            getPassthruList(proj).Clear();
            setStrength(proj, strength);
            proj.m_owner = owner;
            proj.m_owner_player = ((!owner) ? null : owner.GetComponent<Player>());
            bool flag = false;
            proj.c_go.SetActive(true);
            proj.is_attached = false;
            proj.m_team = team;
            proj.InitData(team);
            setUpgrade(proj, upgrade_lvl);
            if ((bool)proj.c_light)
            {
                proj.c_light.enabled = MenuManager.gfx_fx_lighting == 1 || proj.m_type == ProjPrefab.proj_flare || proj.m_type == ProjPrefab.proj_flare_sticky;
            }
            proj.c_transform.localPosition = pos;
            proj.c_transform.localRotation = rot;
            Vector3 forward = proj.c_transform.forward;
            proj.c_rigidbody.angularVelocity = Vector3.zero;
            if (proj.m_homing_strength > 0f)
            {
                proj.m_lockon_sound = true;
                if (owner == GameManager.m_player_ship.c_go)
                {
                    RobotManager.m_force_update_robot_list = true;
                }
            }
            if (proj.m_has_flare && proj.c_proflare != null)
            {
                GameManager.m_viewer.AddFlare(proj.c_proflare);
            }
            if (proj.m_owner_player != null)
            {
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    proj.m_collider_to_ignore = proj.m_owner_player.c_player_ship.c_mesh_collider;
                    Physics.IgnoreCollision(proj.c_collider, proj.m_collider_to_ignore, true);
                    proj.c_go.layer = 13;
                    flag = proj.m_owner_player.isLocalPlayer;
                    proj.m_mp_team = proj.m_owner_player.m_mp_team;
                    if ((proj.m_mp_team == GameManager.m_local_player.m_mp_team && proj.m_mp_team != MpTeam.ANARCHY) || flag)
                    {
                        if ((bool)proj.m_robot_only_extra_mesh)
                        {
                            proj.m_robot_only_extra_mesh.SetActive(false);
                        }
                    }
                    else if ((bool)proj.m_robot_only_extra_mesh)
                    {
                        proj.m_robot_only_extra_mesh.SetActive(true);
                    }
                }
                else
                {
                    flag = true;
                    proj.c_go.layer = 12;
                    if ((bool)proj.m_robot_only_extra_mesh)
                    {
                        proj.m_robot_only_extra_mesh.SetActive(false);
                    }
                    if (Player.CheatPowerWeapons)
                    {
                        setDamage(proj, getDamage(proj) * 2.5f);
                        setPushForce(proj, getPushForce(proj) * 5f);
                        setPushTorque(proj, getPushTorque(proj) * 1.5f);
                        proj.m_stun_multiplier *= 2f;
                        setInitSpeed(proj, getInitSpeed(proj) * 1.5f);
                    }
                }
                if ((bool)proj.m_robot_only_swap_material)
                {
                    proj.m_robot_only_swap_material.sharedMaterial = proj.m_swap_material_player;
                }
                if ((bool)proj.m_owner_player && flag && !proj.m_owner_player.c_player_ship.IsCockpitVisible)
                {
                    proj.m_muzzle_flash_particle = FXWeaponEffect.none;
                }
            }
            else
            {
                proj.c_go.layer = 13;
                if ((bool)proj.m_robot_only_extra_mesh)
                {
                    proj.m_robot_only_extra_mesh.SetActive(true);
                }
                if ((bool)proj.m_robot_only_swap_material)
                {
                    proj.m_robot_only_swap_material.sharedMaterial = proj.m_swap_material_robot;
                }
                if (Player.CheatRoboSlowFire)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 0.7f);
                }
            }
            bool flag2 = false;
            switch (proj.m_type)
            {
            case ProjPrefab.missile_falcon:
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_default);
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.65f);
                        setDamage(proj, getDamage(proj) * 1.5f);
                    }
                    else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                    {
                        proj.m_homing_strength = 0.3f;
                    }
                }
                else
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                }
                break;
            case ProjPrefab.missile_alien_pod:
                if (getUpgrade(proj) <= WeaponUnlock.LEVEL_0)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 1.25f);
                    proj.m_homing_strength = 0f;
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    setLifetime(proj, UnityEngine.Random.Range(0.12f, 0.2f));
                    setHomingCurStrength(proj, 0f);
                    proj.m_death_sfx = SFXCue.none;
                    proj.m_firing_sfx = SFXCue.none;
                }
                break;
            case ProjPrefab.missile_pod:
                if (getUpgrade(proj) <= WeaponUnlock.LEVEL_0)
                {
                    proj.m_homing_strength = 0f;
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                    setDamage(proj, getDamage(proj) * 1.1f);
                }
                else
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_default);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_homing_strength *= 2f;
                }
                break;
            case ProjPrefab.missile_hunter:
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setDamage(proj, getDamage(proj) * 1.6f);
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                    {
                        proj.m_homing_strength *= 1.4f;
                        setInitSpeed(proj, getInitSpeed(proj) * 1.2f);
                    }
                }
                if (!isOwnedByPlayer(proj))
                {
                    proj.c_transform.localScale = Vector3.one * 1.5f;
                }
                else if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    proj.m_homing_strength *= 0.9f;
                }
                break;
            case ProjPrefab.missile_creeper:
            {
                Vector3 vector;
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    vector = Vector3.right * 10f;
                    proj.m_acceleration += 0.1f;
                    proj.m_homing_strength *= 1f;
                    setInitSpeed(proj, getInitSpeed(proj) * 1.2f);
                }
                else
                {
                    vector = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(15f, 25f);
                    proj.m_acceleration += UnityEngine.Random.Range(0f, 0.2f);
                    proj.m_homing_strength *= UnityEngine.Random.Range(0.9f, 1.1f);
                }
                proj.c_rigidbody.AddTorque(vector * proj.c_rigidbody.mass);
                proj.m_homing_max_dist = 15f;
                proj.c_rigidbody.drag = ((proj.m_team != ProjTeam.ENEMY) ? 0.8f : 0.6f);
                proj.m_homing_acquire_speed = 20f;
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setLifetime(proj, getLifetime(proj) * 1.4f);
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                    {
                        setDamage(proj, getDamage(proj) * 3f);
                    }
                    else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.1f);
                        proj.m_homing_acquire_speed = 50f;
                        proj.m_homing_strength *= 3f;
                        proj.c_rigidbody.drag = 0.85f;
                        proj.m_homing_max_dist = 20f;
                    }
                }
                break;
            }
            case ProjPrefab.missile_smart:
                proj.c_rigidbody.angularDrag = 0.01f;
                proj.c_rigidbody.AddRelativeTorque(0f, 0f, 1200f);
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    if (!MultiplayerProjectiles.MultiplayerBehaviour())
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.3f);
                    }
                    setDamage(proj, getDamage(proj) * 1.3f);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setLifetime(proj, UnityEngine.Random.Range(0.28f, 0.3f));
                    setVelInherit(proj, getVelInherit(proj) + 0.4f);
                }
                break;
            case ProjPrefab.missile_smart_mini:
                if (proj.m_team == ProjTeam.ENEMY)
                {
                    proj.m_lockon_sound = false;
                    proj.m_firing_sfx = SFXCue.weapon_reflex_lvl2B;
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_homing_strength *= 1.8f;
                    setInitSpeed(proj, getInitSpeed(proj) * 1.5f);
                    setDamage(proj, getDamage(proj) * 1.25f);
                }
                else if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                    {
                        setDamage(proj, getDamage(proj) * 1.25f);
                    }
                    proj.m_homing_strength *= 1.25f;
                    setInitSpeed(proj, getInitSpeed(proj) * 1.2f);
                }
                break;
            case ProjPrefab.missile_devastator:
                proj.c_collider.isTrigger = false;
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 0.85f);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setDamage(proj, getDamage(proj) * 2f);
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                    break;
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    proj.c_collider.isTrigger = true;
                    setInitSpeed(proj, getInitSpeed(proj) * 1.4f);
                    setDamage(proj, 300f);
                }
                setDeathParticleOverride(proj, proj.m_death_particle_default);
                break;
            case ProjPrefab.missile_devastator_mini:
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setLifetime(proj, getLifetime(proj) + UnityEngine.Random.Range(0f, 0.1f));
                    if (proj.m_team == ProjTeam.ENEMY)
                    {
                        proj.m_firing_sfx = SFXCue.mssile_pod;
                        proj.m_muzzle_flash_particle = FXWeaponEffect.muzzle_flash_missile_pod;
                        setInitSpeed(proj, getInitSpeed(proj) * 2.5f);
                        setLifetime(proj, getLifetime(proj) * 1.5f);
                    }
                    else
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.2f);
                        setDamage(proj, getDamage(proj) * 2f);
                    }
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A && proj.m_team == ProjTeam.ENEMY)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 1.1f);
                    setLifetime(proj, getLifetime(proj) * 1.5f);
                }
                break;
            case ProjPrefab.missile_timebomb:
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                    setDamage(proj, getDamage(proj) * 2f);
                    proj.m_homing_strength = 10f;
                    proj.m_homing_min_dot = -1f;
                    setLifetime(proj, getLifetime(proj) + 0.5f);
                    setInitSpeed(proj, getInitSpeed(proj) * 1.5f);
                    proj.m_homing_max_dist = 25f;
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                    setInitSpeed(proj, getInitSpeed(proj) * 1.4f);
                    setDamage(proj, getDamage(proj) * 2f);
                }
                else
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_default);
                }
                break;
            case ProjPrefab.missile_vortex:
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setDeathParticleOverride(proj, FXWeaponExplosion.missile_explosion_vortex_mp);
                    proj.m_death_sfx = SFXCue.exp_nova;
                    break;
                }
                if (proj.m_team == ProjTeam.ENEMY)
                {
                    setBounces(proj, 2);
                    setLifetime(proj, getLifetime(proj) * UnityEngine.Random.Range(1.2f, 1.4f));
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_damage);
                    proj.m_death_sfx = SFXCue.exp_vortex_long;
                }
                else
                {
                    setDeathParticleOverride(proj, proj.m_death_particle_default);
                }
                break;
            case ProjPrefab.proj_enemy_core:
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 1.25f);
                }
                break;
            case ProjPrefab.proj_enemy_blaster:
                proj.c_mesh_transform.Rotate(Vector3.up, UnityEngine.Random.Range(0f, 360f), Space.Self);
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 1.25f);
                }
                break;
            case ProjPrefab.proj_impulse:
                if (proj.m_team == ProjTeam.ENEMY)
                {
                    proj.m_trail_particle = FXWeaponEffect.trail_impulse2;
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_1 || getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    if (isOwnedByPlayer(proj))
                    {
                        proj.m_trail_particle = FXWeaponEffect.trail_impulse_strong;
                    }
                    flag2 = true;
                    setDamage(proj, getDamage(proj) * 1.2f);
                    setPushForce(proj, getPushForce(proj) * 1.2f);
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.4f);
                    }
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    proj.m_firing_sfx = SFXCue.weapon_impulse_lvl2a;
                }
                else
                {
                    proj.m_firing_sfx = SFXCue.weapon_impulse_lvl0;
                }
                break;
            case ProjPrefab.proj_reflex:
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setUpgrade(proj, WeaponUnlock.LEVEL_0);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_firing_sfx = SFXCue.weapon_reflex_lvl2B;
                    setLifetime(proj, getLifetime(proj) * 1.4f);
                    setBounces(proj, -1);
                }
                break;
            case ProjPrefab.proj_flak_cannon:
                if (isOwnedByPlayer(proj))
                {
                    proj.m_trail_particle = FXWeaponEffect.none;
                    proj.m_trail_renderer = FXTrailRenderer.none;
                    if (MultiplayerProjectiles.MultiplayerBehaviour())
                    {
                        setInitSpeed(proj, getInitSpeed(proj) * 1.15f);
                        proj.m_firing_sfx = SFXCue.weapon_flak_lvl2b;
                    }
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    setLifetime(proj, getLifetime(proj) * 1.5f);
                    setDamage(proj, getDamage(proj) * 1.2f);
                    proj.m_firing_sfx = SFXCue.weapon_flak_lvl2b;
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    flag2 = true;
                    proj.m_firing_sfx = SFXCue.weapon_flak_lvl2a;
                    setDamage(proj, getDamage(proj) * 1.6f);
                    setPushTorque(proj, getPushTorque(proj) * 1.2f);
                    proj.m_stun_multiplier *= 1.2f;
                }
                break;
            case ProjPrefab.proj_shotgun:
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    proj.m_trail_renderer = FXTrailRenderer.trail_renderer_crusher4;
                    flag2 = true;
                    proj.m_firing_sfx = SFXCue.weapon_shotgun_lvl2a;
                    setDamage(proj, getDamage(proj) * 1.3f);
                    setPushTorque(proj, getPushTorque(proj) * 1.1f);
                    setPushForce(proj, getPushForce(proj) * 1.1f);
                    break;
                }
                if (isOwnedByPlayer(proj))
                {
                    CrusherTrails.ModifyCrusherTrail(proj);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_firing_sfx = SFXCue.weapon_shotgun_lvl2b;
                }
                break;
            case ProjPrefab.proj_vortex:
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setLifetime(proj, 5f);
                    if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                    {
                        proj.m_firing_sfx = SFXCue.weapon_cyclone_lvl2B;
                        setInitSpeed(proj, getInitSpeed(proj) * 1.3f);
                    }
                    else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                    {
                        flag2 = true;
                        proj.m_firing_sfx = SFXCue.weapon_cyclone_lvl2A;
                    }
                }
                else if (proj.m_team == ProjTeam.ENEMY)
                {
                    setLifetime(proj, 0.5f);
                }
                break;
            case ProjPrefab.proj_driller:
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    flag2 = true;
                    proj.m_firing_sfx = SFXCue.weapon_driller_lvl2a;
                    setDamage(proj, getDamage(proj) * 1.4f);
                    setPushForce(proj, getPushForce(proj) * 1.8f);
                    setPushTorque(proj, getPushTorque(proj) * 1.25f);
                    proj.m_stun_multiplier += 0.2f;
                    proj.m_trail_renderer = FXTrailRenderer.trail_renderer_driller2;
                }
                break;
            case ProjPrefab.proj_enemy_vulcan:
                if (getUpgrade(proj) >= WeaponUnlock.LEVEL_1)
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 1.15f);
                }
                break;
            case ProjPrefab.proj_thunderbolt:
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    proj.c_transform.localScale = Vector3.one * (1.2f + getStrength(proj) * 0.3f);
                }
                else
                {
                    proj.c_transform.localScale = Vector3.one * (1.1f + getStrength(proj) * 0.6f);
                }
                setDamage(proj, getDamage(proj) * (1f + getStrength(proj) * ((!MultiplayerProjectiles.MultiplayerBehaviour()) ? 2.5f : 1.75f)));
                setPushForce(proj, getPushForce(proj) * (1f + getStrength(proj) * 0.5f));
                setPushTorque(proj, getPushTorque(proj) * (1f + getStrength(proj) * 0.25f));
                setInitSpeed(proj, getInitSpeed(proj) * (1f + getStrength(proj) * ((!MultiplayerProjectiles.MultiplayerBehaviour()) ? 0.3f : 0.1f)));
                proj.m_trail_post_lifetime = 1f + getStrength(proj) * 2f;
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2A)
                {
                    setInitSpeed(proj, getInitSpeed(proj) + 8f);
                    setDamage(proj, getDamage(proj) * 1.25f);
                }
                else if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_homing_acquire_speed = 20f;
                    proj.m_homing_strength = 0.2f;
                    proj.m_homing_max_dist = 50f;
                    proj.m_homing_min_dot = 0.75f;
                }
                if (!save_pos)
                {
                    SFXCueManager.PlayThunderboltFire(flag, getStrength(proj), pos);
                }
                break;
            case ProjPrefab.proj_beam:
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setInitSpeed(proj, getInitSpeed(proj) * 0.4f);
                }
                if (getUpgrade(proj) == WeaponUnlock.LEVEL_2B)
                {
                    proj.m_firing_sfx = SFXCue.weapon_lancer_lvl2b;
                }
                break;
            case ProjPrefab.proj_flare:
            case ProjPrefab.proj_flare_sticky:
                if (proj.m_type == ProjPrefab.proj_flare_sticky)
                {
                    proj.c_rigidbody.isKinematic = false;
                    Projectile.StickyFlareCount++;
                    if (Projectile.StickyFlareCount > 10)
                    {
                        ProjectileManager.KillOldestStickyFlare();
                    }
                }
                if (MultiplayerProjectiles.MultiplayerBehaviour())
                {
                    setInitSpeed(proj, getInitSpeed(proj) + 3f);
                }
                if ((bool)proj.m_owner_player && proj.m_owner_player.c_player_ship.m_boosting)
                {
                    setInitSpeed(proj, getInitSpeed(proj) + 10f);
                }
                break;
            }
            if (MultiplayerProjectiles.MultiplayerBehaviour())
            {
                proj.m_homing_strength *= 0.9f;
                proj.c_rigidbody.interpolation = ((proj.m_type != ProjPrefab.proj_shotgun) ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None);
                proj.m_team = ProjTeam.ENEMY;
                proj.c_rigidbody.velocity = forward * getInitSpeed(proj);
            }
            else
            {
                proj.c_rigidbody.interpolation = ((proj.m_type != ProjPrefab.missile_creeper) ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None);
                proj.c_rigidbody.velocity = forward * getInitSpeed(proj);
                if (getVelInherit(proj) > 0f)
                {
                    Rigidbody componentInChildren = owner.GetComponentInChildren<Rigidbody>();
                    Vector3 velocity = componentInChildren.velocity;
                    proj.c_rigidbody.AddForce(proj.c_rigidbody.mass * getVelInherit(proj) / RUtility.FRAMETIME_FIXED * velocity);
                }
            }
            if (!NetworkManager.IsHeadless() || NetworkManager.m_fake_headless)
            {
                if (proj.m_trail_particle != FXWeaponEffect.none)
                {
                    setTrailEffectPe(proj, ParticleManager.psm[2].StartParticle((int)proj.m_trail_particle, proj.c_transform.localPosition, proj.c_transform.localRotation, proj.c_transform));
                    if (getTrailEffectPe(proj) != null)
                    {
                        if (proj.m_type == ProjPrefab.proj_thunderbolt)
                        {
                            getTrailEffectPe(proj).SetParticleScaleAndERDistanceMultiplier(1f + strength * -0.25f, 1f + getStrength(proj) * 0.25f);
                        }
                        else if (proj.m_type == ProjPrefab.proj_alien_blaster)
                        {
                            getTrailEffectPe(proj).SetParticleScaleAndERDistanceMultiplier(0.75f, 0.75f);
                        }
                    }
                }
                if (proj.m_trail_renderer != FXTrailRenderer.none)
                {
                    setTrailRendererPe(proj, ParticleManager.psm[1].StartParticleTrailRenderer((int)proj.m_trail_renderer, proj.c_transform.localPosition, proj.c_transform.localRotation, proj.c_transform));
                }
            }
            ParticleElement particleElement = null;
            if (!NetworkManager.IsHeadless())
            {
                if (proj.m_muzzle_flash_particle != FXWeaponEffect.none && proj.m_owner != null)
                {
                    if (slot > -1)
                    {
                        particleElement = ParticleManager.psm[2].StartParticle((int)proj.m_muzzle_flash_particle, proj.c_transform.localPosition, proj.c_transform.localRotation, proj.m_owner.transform);
                        if (proj.m_type == ProjPrefab.proj_thunderbolt)
                        {
                            particleElement.SetParticleScaleAndSimSpeed(1f + strength * 0.45f, 1f / (1f + strength * 0.2f));
                        }
                        else if (flag2)
                        {
                            particleElement.SetParticleScaleAndSimSpeed(1.3f, 0.875f);
                        }
                    }
                    else
                    {
                        particleElement = ParticleManager.psm[2].StartParticle((int)proj.m_muzzle_flash_particle, proj.c_transform.localPosition, proj.c_transform.localRotation, proj.m_owner.transform);
                    }
                }
                if (proj.m_firing_sfx != SFXCue.none)
                {
                    if ((bool)proj.m_owner_player && proj.m_owner_player.isLocalPlayer)
                    {
                        if (!save_pos)
                        {
                            SFXCueManager.PlayCue2D(proj.m_firing_sfx, proj.m_owner_player.c_player_ship.FiringVolumeModifier, proj.m_owner_player.c_player_ship.FiringPitchModifier, 0f, true);
                        }
                    }
                    else
                    {
                        SFXCueManager.PlayCuePos(proj.m_firing_sfx, pos, 1f, 0f, save_pos);
                    }
                }
            }
            return particleElement;
        }
    }
}
