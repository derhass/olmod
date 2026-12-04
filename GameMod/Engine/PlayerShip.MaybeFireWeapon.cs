using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        static readonly Func<PlayerShip, Vector3> getRight = EngineAccess.Getter<PlayerShip, Vector3>("c_right");
        static readonly Func<PlayerShip, Vector3> getUp = EngineAccess.Getter<PlayerShip, Vector3>("c_up");
        static readonly Func<PlayerShip, int> getFlakFireCount = EngineAccess.Getter<PlayerShip, int>("flak_fire_count");
        static readonly Action<PlayerShip, int> setFlakFireCount = EngineAccess.Setter<PlayerShip, int>("flak_fire_count");

        public static void MaybeFireWeapon(PlayerShip ps)
        {
            if (!(ps.m_refire_time <= 0f) || ps.c_player.m_spectator)
            {
                return;
            }
            bool flag = false;
            if (!ps.c_player.CanFireWeaponAmmo())
            {
                if ((float)ps.c_player.m_energy <= 0f)
                {
                    if ((int)ps.c_player.m_ammo <= 0)
                    {
                        if (ps.c_player.WeaponUsesAmmo(ps.c_player.m_weapon_type))
                        {
                            ps.c_player.SwitchToEnergyWeapon();
                        }
                        flag = true;
                    }
                    else if (!ps.c_player.SwitchToAmmoWeapon())
                    {
                        flag = true;
                    }
                }
                else
                {
                    ps.c_player.SwitchToEnergyWeapon();
                }
                if (!flag)
                {
                    ps.m_refire_time = 0.5f;
                    return;
                }
            }
            if (GameplayManager.IsMultiplayerActive && ps.c_player.m_spawn_invul_active)
            {
                Player player = ps.c_player;
                player.m_timer_invuln = (float)player.m_timer_invuln - (float)NetworkMatch.m_respawn_shield_seconds;
            }
            ps.m_alternating_fire = !ps.m_alternating_fire;
            Vector3 vector = ps.c_forward;
            Vector3 vector2 = getRight(ps);
            Vector3 vector3 = getUp(ps);
            float num = ((!flag) ? 1f : 3f);
            ps.FiringVolumeModifier = 1f;
            ps.FiringPitchModifier = 0f;
            switch (ps.c_player.m_weapon_type)
            {
                case WeaponType.IMPULSE:
                    {
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_impulse;
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2A || MPClassic.MatchEnabledHelper())
                        {
                            Quaternion localRotation = ps.c_transform.localRotation;
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, WeaponUnlock.LEVEL_2A, true, 0, -1);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position + vector2 * 0.25f + vector3 * -0.15f + vector * -0.3f, localRotation, 0f, WeaponUnlock.LEVEL_2A, true, 1, -1);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, WeaponUnlock.LEVEL_2A, true, 2, -1);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position + vector2 * -0.25f + vector3 * -0.15f + vector * -0.3f, localRotation, 0f, WeaponUnlock.LEVEL_2A, false, 3, -1);
                            ps.m_refire_time += 0.28f * num;
                            if (MPSniperPackets.AlwaysUseEnergy())
                            {
                                ps.c_player.UseEnergy(0.666667f);
                            }
                            ps.c_player.PlayCameraShake(CameraShakeType.FIRE_IMPULSE, 1.3f, 1.2f);
                        }
                        else
                        {
                            Quaternion localRotation = ps.c_transform.localRotation;
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 2, -1);
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.25f : 0.2f) * num;
                            if (MPSniperPackets.AlwaysUseEnergy())
                            {
                                ps.c_player.UseEnergy((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.4f : 0.33333f);
                            }
                            ps.c_player.PlayCameraShake(CameraShakeType.FIRE_IMPULSE, 1f, 1f);
                        }
                        break;
                    }
                case WeaponType.REFLEX:
                    {
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_reflex;
                        if (ps.m_alternating_fire)
                        {
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, ps.c_transform.localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 0, -1);
                        }
                        else
                        {
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, ps.c_transform.localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                        }
                        ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.1f : 0.08f) * num;
                        if (MPSniperPackets.AlwaysUseEnergy())
                        {
                            ps.c_player.UseEnergy(0.3f);
                        }
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_REFLEX, 1f, 1f);
                        break;
                    }
                case WeaponType.LANCER:
                    {
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_beam;
                        Quaternion localRotation = angleRandomize(ps, ps.c_transform.localRotation, (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0f : 0.2f);
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2B)
                        {
                            if (ps.m_alternating_fire)
                            {
                                MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 0, -1);
                            }
                            else
                            {
                                MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                            }
                            ps.m_alternating_fire = !ps.m_alternating_fire;
                            ps.m_refire_time += 0.133333f * num;
                            if (MPSniperPackets.AlwaysUseEnergy())
                            {
                                ps.c_player.UseEnergy(1f);
                            }
                            ps.c_player.PlayCameraShake(CameraShakeType.FIRE_LANCER, 1f, 1f);
                            break;
                        }
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                        if (GameplayManager.IsMultiplayerActive)
                        {
                            if (ps.c_player.m_overdrive)
                            {
                                ps.m_refire_time += 0.29f;
                            }
                            else
                            {
                                ps.m_refire_time += 0.23f * num;
                            }
                        }
                        else if (ps.c_player.m_overdrive)
                        {
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.28f : 0.2f);
                        }
                        else
                        {
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.2f : 0.1f) * num;
                        }
                        if (MPSniperPackets.AlwaysUseEnergy())
                        {
                            if (GameplayManager.IsMultiplayerActive)
                            {
                                ps.c_player.UseEnergy(1f);
                            }
                            else
                            {
                                ps.c_player.UseEnergy((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 2f : 1.5f);
                            }
                        }
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_LANCER, 1.3f, 1.5f);
                        break;
                    }
                case WeaponType.CRUSHER:
                    {
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_shotgun;
                        Vector3 position = ps.m_muzzle_left.position;
                        Vector3 position2 = ps.m_muzzle_right.position;
                        float num2 = 0.15f;
                        Quaternion localRotation2 = ps.c_transform.localRotation;
                        Vector2 vector5 = default(Vector2);
                        Vector3 pos = default(Vector3);
                        float angle;
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2B)
                        {
                            angle = 0.5f;
                            for (int i = 0; i < 7; i++)
                            {
                                if (ps.m_alternating_fire)
                                {
                                    vector5.x = UnityEngine.Random.Range(-num2, num2);
                                    vector5.y = UnityEngine.Random.Range(-num2, num2);
                                    pos.x = position.x + vector5.x * vector2.x + vector5.y * vector3.x;
                                    pos.y = position.y + vector5.x * vector2.y + vector5.y * vector3.y;
                                    pos.z = position.z + vector5.x * vector2.z + vector5.y * vector3.z;
                                    Quaternion localRotation = angleSpreadY(ps, localRotation2, 2f * vector5.x / num2);
                                    localRotation = angleSpreadX(ps, localRotation, 2f * vector5.y / num2);
                                    localRotation = angleRandomize(ps, localRotation, angle);
                                    MPSniperPackets.MaybePlayerFire(ps.c_player, type, pos, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], i < 6, 0, -1);
                                }
                                else
                                {
                                    vector5.x = UnityEngine.Random.Range(-num2, num2);
                                    vector5.y = UnityEngine.Random.Range(-num2, num2);
                                    pos.x = position2.x + vector5.x * vector2.x + vector5.y * vector3.x;
                                    pos.y = position2.y + vector5.x * vector2.y + vector5.y * vector3.y;
                                    pos.z = position2.z + vector5.x * vector2.z + vector5.y * vector3.z;
                                    Quaternion localRotation = angleSpreadY(ps, localRotation2, 2f * vector5.x / num2);
                                    localRotation = angleSpreadX(ps, localRotation, 2f * vector5.y / num2);
                                    localRotation = angleRandomize(ps, localRotation, angle);
                                    MPSniperPackets.MaybePlayerFire(ps.c_player, type, pos, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], i < 6, 1, -1);
                                }
                            }
                            if (ps.IsCockpitVisible)
                            {
                                if (ps.m_alternating_fire)
                                {
                                    ParticleManager.psm[2].StartParticle(6, position2, localRotation2, ps.c_transform);
                                }
                                else
                                {
                                    ParticleManager.psm[2].StartParticle(6, position, localRotation2, ps.c_transform);
                                }
                            }
                            ps.m_refire_time += 0.2f;
                            ps.c_player.UseAmmo(3);
                            if (!GameplayManager.IsMultiplayer)
                            {
                                ps.c_rigidbody.AddForce(vector * (UnityEngine.Random.Range(-100f, -150f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                                ps.c_rigidbody.AddTorque(getRight(ps) * (UnityEngine.Random.Range(-300f, -200f) * RUtility.FIXED_FT_INVERTED));
                            }
                            ps.c_player.PlayCameraShake(CameraShakeType.FIRE_CRUSHER, 1f, 0.8f);
                            break;
                        }
                        angle = ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.75f : 0.5f);
                        for (int j = 0; j < 7; j++)
                        {
                            vector5.x = UnityEngine.Random.Range(-num2, num2);
                            vector5.y = UnityEngine.Random.Range(-num2, num2);
                            pos.x = position2.x + vector5.x * vector2.x + vector5.y * vector3.x;
                            pos.y = position2.y + vector5.x * vector2.y + vector5.y * vector3.y;
                            pos.z = position2.z + vector5.x * vector2.z + vector5.y * vector3.z;
                            Quaternion localRotation = angleSpreadY(ps, localRotation2, 2.25f * vector5.x / num2);
                            localRotation = angleSpreadX(ps, localRotation, 2.25f * vector5.y / num2);
                            localRotation = angleRandomize(ps, localRotation, angle);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, pos, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                            vector5.x = UnityEngine.Random.Range(-num2, num2);
                            vector5.y = UnityEngine.Random.Range(-num2, num2);
                            pos.x = position.x + vector5.x * vector2.x + vector5.y * vector3.x;
                            pos.y = position.y + vector5.x * vector2.y + vector5.y * vector3.y;
                            pos.z = position.z + vector5.x * vector2.z + vector5.y * vector3.z;
                            localRotation = angleSpreadY(ps, localRotation2, 2.25f * vector5.x / num2);
                            localRotation = angleSpreadX(ps, localRotation, 2.25f * vector5.y / num2);
                            localRotation = angleRandomize(ps, localRotation, angle);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, pos, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], j < 6, 1, -1);
                        }
                        if (ps.IsCockpitVisible)
                        {
                            ParticleManager.psm[2].StartParticle(6, position2, localRotation2, ps.c_transform);
                            ParticleManager.psm[2].StartParticle(6, position, localRotation2, ps.c_transform);
                        }
                        if (ps.c_player.m_overdrive)
                        {
                            if (GameplayManager.IsMultiplayerActive)
                            {
                                ps.m_refire_time += 0.55f;
                            }
                            else
                            {
                                ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] < WeaponUnlock.LEVEL_1) ? 0.5f : 0.35f);
                            }
                        }
                        else if (GameplayManager.IsMultiplayerActive)
                        {
                            ps.m_refire_time += 0.45f;
                        }
                        else
                        {
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] < WeaponUnlock.LEVEL_1) ? 0.5f : 0.3f);
                        }
                        ps.c_player.UseAmmo(6);
                        if (!GameplayManager.IsMultiplayer)
                        {
                            ps.c_rigidbody.AddForce(vector * (UnityEngine.Random.Range(-150f, -200f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                            ps.c_rigidbody.AddTorque(getRight(ps) * (UnityEngine.Random.Range(-500f, -400f) * RUtility.FIXED_FT_INVERTED));
                        }
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_CRUSHER, 2f, 1f);
                        break;
                    }
                case WeaponType.FLAK:
                    {
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_flak_cannon;
                        Quaternion localRotation;
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2B)
                        {
                            if (getFlakFireCount(ps) == 0)
                            {
                                GameManager.m_audio.PlayCue2D(337, 0.7f, 0.5f, 0f, true);
                                GameManager.m_audio.PlayCue2D(338, 0.7f, 0.5f, 0f, true);
                                setFlakFireCount(ps, getFlakFireCount(ps) + 1);
                                ps.m_refire_time = 0.15f;
                                break;
                            }
                            float angle = 5f + (float)Mathf.Min(7, getFlakFireCount(ps)) * 0.2f;
                            localRotation = angleRandomize(ps, ps.c_transform_rotation, angle);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                            localRotation = angleRandomize(ps, ps.c_transform_rotation, angle);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                            ps.m_refire_time += 0.08f + (float)Mathf.Max(0, 4 - getFlakFireCount(ps)) * 0.01f;
                            if (!GameplayManager.IsMultiplayer)
                            {
                                ps.c_rigidbody.AddForce(UnityEngine.Random.onUnitSphere * (UnityEngine.Random.Range(20f, 30f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                                ps.c_rigidbody.AddTorque(UnityEngine.Random.onUnitSphere * (UnityEngine.Random.Range(2f, 3f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                            }
                            ps.c_player.PlayCameraShake(CameraShakeType.FIRE_FLAK, 0.9f, 1.1f);
                            setFlakFireCount(ps, getFlakFireCount(ps) + 1);
                            ps.c_player.UseAmmo(1);
                            break;
                        }
                        float angle2 = ((!GameplayManager.IsMultiplayerActive) ? 8f : 6f);
                        if (ps.m_alternating_fire)
                        {
                            localRotation = angleRandomize(ps, ps.c_transform.localRotation, angle2);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_right.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] < WeaponUnlock.LEVEL_1) ? 0.095f : 0.075f);
                            break;
                        }
                        localRotation = angleRandomize(ps, ps.c_transform.localRotation, angle2);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_left.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                        ps.m_refire_time += 0.03f;
                        if (!GameplayManager.IsMultiplayer)
                        {
                            ps.c_rigidbody.AddForce(UnityEngine.Random.onUnitSphere * (UnityEngine.Random.Range(10f, 20f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                            ps.c_rigidbody.AddTorque(UnityEngine.Random.onUnitSphere * (UnityEngine.Random.Range(1f, 2f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                        }
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_FLAK, 0.6f, 1f);
                        ps.c_player.UseAmmo(1);
                        break;
                    }
                case WeaponType.DRILLER:
                    ps.FiringVolumeModifier = 0.75f;
                    if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2B)
                    {
                        ProjPrefab type = ProjPrefab.proj_driller_mini;
                        Quaternion localRotation = angleRandomize(ps, ps.c_transform.localRotation, 0.6f);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 0, -1);
                        ps.m_refire_time += 0.11f;
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_DRILLER, 0.7f, 0.7f);
                        ps.c_player.UseAmmo(1);
                    }
                    else
                    {
                        ProjPrefab type = ProjPrefab.proj_driller;
                        Quaternion localRotation = (!GameplayManager.IsMultiplayerActive) ? angleRandomize(ps, ps.c_transform.localRotation, 0.1f) : ps.c_transform.localRotation;
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 0, -1);
                        ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] < WeaponUnlock.LEVEL_1) ? 0.26f : 0.22f);
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_DRILLER, 1f, 1f);
                        ps.c_player.UseAmmo(2);
                    }
                    break;
                case WeaponType.CYCLONE:
                    {
                        float num3 = 1f - Mathf.Min((float)getFlakFireCount(ps) * 0.05f, (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.4f : 0.25f);
                        num3 = Cyclone.GetCycloneSpinupAdjustment(ps);
                        ps.FiringPitchModifier = ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? (0.6f - num3) : (0.75f - num3)) * 0.25f;
                        ps.FiringVolumeModifier = 0.75f;
                        ProjPrefab type = ProjPrefab.proj_vortex;
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_CYCLONE, 1f, 1f);
                        float fire_angle = ps.m_fire_angle;
                        Quaternion localRotation2 = ps.c_transform.localRotation;
                        float angle = ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 2.25f : 1.5f);
                        Quaternion localRotation;
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2A)
                        {
                            angle = 2.75f;
                            localRotation = angleRandomize(ps, localRotation2, 0.5f);
                            MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, -1, -1);
                        }
                        if (ps.IsCockpitVisible)
                        {
                            ParticleManager.psm[2].StartParticle(8, ps.m_muzzle_center.position, localRotation2, ps.c_transform);
                        }
                        Vector3 vector6 = getRight(ps) * 0.1f;
                        Vector3 vector7 = Quaternion.AngleAxis(fire_angle, ps.c_forward) * vector6;
                        localRotation = angleSpreadX(ps, localRotation2, angle);
                        localRotation = angleSpreadZ(ps, localRotation, fire_angle);
                        localRotation = angleRandomize(ps, localRotation, 0.25f);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position + vector7, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, -1, -1);
                        vector7 = Quaternion.AngleAxis(fire_angle + 120f, ps.c_forward) * vector6;
                        localRotation = angleSpreadX(ps, localRotation2, angle);
                        localRotation = angleSpreadZ(ps, localRotation, fire_angle + 120f);
                        localRotation = angleRandomize(ps, localRotation, 0.25f);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position + vector7, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, -1, -1);
                        vector7 = Quaternion.AngleAxis(fire_angle + 240f, ps.c_forward) * vector6;
                        localRotation = angleSpreadX(ps, localRotation2, angle);
                        localRotation = angleSpreadZ(ps, localRotation, fire_angle + 240f);
                        localRotation = angleRandomize(ps, localRotation, 0.25f);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, ps.m_muzzle_center.position + vector7, localRotation, 0f, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, -1, -1);
                        if (MPSniperPackets.AlwaysUseEnergy())
                        {
                            ps.c_player.UseEnergy((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] < WeaponUnlock.LEVEL_1) ? 0.4f : ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.3f : 0.3333f));
                        }
                        if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2B)
                        {
                            ps.m_fire_angle = (ps.m_fire_angle + 350f) % 360f;
                        }
                        else
                        {
                            ps.m_fire_angle = (ps.m_fire_angle + 345f) % 360f;
                        }
                        ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.2f : 0.16f) * num3 * num;
                        setFlakFireCount(ps, getFlakFireCount(ps) + 1);
                        if (!GameplayManager.IsMultiplayer)
                        {
                            float num4 = num3 / 1f * RUtility.FIXED_FT_INVERTED;
                            ps.c_rigidbody.AddForce(vector * (UnityEngine.Random.Range(-40f, -50f) * ps.c_rigidbody.mass * num4));
                            ps.c_rigidbody.AddTorque(getRight(ps) * (UnityEngine.Random.Range(-150f, -100f) * num4));
                        }
                        break;
                    }
                case WeaponType.THUNDERBOLT:
                    {
                        ProjPrefab type = ProjPrefab.proj_thunderbolt;
                        Quaternion localRotation = ps.c_transform.localRotation;
                        ps.m_thunder_power = Mathf.Min((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 1f : 1.15f, ps.m_thunder_power);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, MPWeaponBehavior.Thunderbolt.AdjustRightPos(ps.m_muzzle_right.position, vector2), localRotation, ps.m_thunder_power, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], true, 0, -1);
                        MPSniperPackets.MaybePlayerFire(ps.c_player, type, MPWeaponBehavior.Thunderbolt.AdjustLeftPos(ps.m_muzzle_left.position, vector2), localRotation, ps.m_thunder_power, ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type], false, 1, -1);
                        if (GameplayManager.IsMultiplayerActive)
                        {
                            ps.m_refire_time += 0.5f * num;
                        }
                        else
                        {
                            ps.m_refire_time += ((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 0.45f : 0.5f) * num;
                        }
                        if (!GameplayManager.IsMultiplayer)
                        {
                            ps.c_rigidbody.AddForce(vector * (UnityEngine.Random.Range(-300f, -350f) * (0.5f + ps.m_thunder_power * 1.2f) * ps.c_rigidbody.mass * RUtility.FIXED_FT_INVERTED));
                            Vector3 vector4 = RUtility.RandomUnitVector();
                            ps.c_rigidbody.AddTorque((vector4 + UnityEngine.Random.onUnitSphere * 0.2f) * (UnityEngine.Random.Range(1000f, 1500f) * (0.5f + ps.m_thunder_power * 1.2f) * RUtility.FIXED_FT_INVERTED));
                        }
                        ps.c_player.PlayCameraShake(CameraShakeType.FIRE_THUNDER, 1f + ps.m_thunder_power * 2f, 1f + ps.m_thunder_power);
                        if (MPSniperPackets.AlwaysUseEnergy())
                        {
                            ps.c_player.UseEnergy(2f + ps.m_thunder_power * 3f);
                        }
                        ps.m_thunder_power = 0f;
                        setThunderSoundTimer(ps, 0f);
                        MPWeaponBehavior.Thunderbolt.StopThunderboltSelfDamageLoop();
                        break;
                    }
            }
            if (ps.m_refire_time < 0.01f)
            {
                ps.m_refire_time = 0.01f;
            }
        }
    }
}
