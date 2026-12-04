using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class PlayerShipOverride
    {
        static readonly Func<PlayerShip, float> getThunderSoundTimer = EngineAccess.Getter<PlayerShip, float>("m_thunder_sound_timer");
        static readonly Action<PlayerShip, float> setThunderSoundTimer = EngineAccess.Setter<PlayerShip, float>("m_thunder_sound_timer");

        public static void ThunderCharge(PlayerShip ps)
        {
            if (!(ps.m_refire_time <= 0f))
            {
                return;
            }
            float num = ((!GameplayManager.IsMultiplayerActive) ? RUtility.FRAMETIME_GAME : RUtility.FRAMETIME_FIXED);
            if (num == 0f)
            {
                return;
            }
            if (ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] == WeaponUnlock.LEVEL_2A)
            {
                ps.m_thunder_power += num / 1.75f * ((!ps.c_player.m_overdrive) ? 1f : 2f);
            }
            else
            {
                ps.m_thunder_power += num / 2f * ((!ps.c_player.m_overdrive) ? 1f : 2f);
            }
            float num2 = Mathf.Min((ps.c_player.m_weapon_level[(int)ps.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2A) ? 1f : 1.15f, ps.m_thunder_power);
            if (ps.m_thunder_power > 2f && NetworkManager.IsServer())
            {
                DamageInfo di = new DamageInfo
                {
                    type = DamageType.ENERGY,
                    owner = ps.c_go,
                    push_dir = Vector3.zero,
                    pos = ps.c_transform_position,
                    damage = ((!(ps.m_thunder_power > 3f)) ? (ps.m_thunder_power - 2f) : 1f) * num
                };
                di.damage = MPWeaponBehavior.Thunderbolt.GetSelfChargeDamage(num, ps);
                di.stun_multiplier = 0f;
                if (!ps.c_player.m_invulnerable)
                {
                    ps.ApplyDamage(di);
                }
            }
            if (!ps.m_light_tb_enabled)
            {
                ps.m_light_tb_enabled = true;
                ps.c_lights[4].enabled = ps.m_light_tb_enabled;
            }
            ps.c_lights[4].intensity = Mathf.Min(ps.m_thunder_power, 1.25f) * UnityEngine.Random.Range(1.5f, 1.8f);
            ps.c_player.PlayCameraShake(CameraShakeType.CHARGE_THUNDER, 0.1f + 0.5f * num2 * num * 100f, 0.8f);
            if (!GameplayManager.IsMultiplayer)
            {
                ps.c_rigidbody.AddTorque(UnityEngine.Random.onUnitSphere * (1f * num2 / 0.0166667f));
            }
            setThunderSoundTimer(ps, getThunderSoundTimer(ps) - num);
            if (getThunderSoundTimer(ps) <= 0f)
            {
                if (ps.isLocalPlayer)
                {
                    GameManager.m_audio.PlayCue2D(381, 0.35f + num2 * UnityEngine.Random.Range(0.4f, 0.5f), -0.25f + num2 * 0.3f, 0f, true);
                }
                else
                {
                    GameManager.m_audio.PlayCuePos(381, ps.c_transform_position, 0.35f + num2 * UnityEngine.Random.Range(0.4f, 0.5f), -0.25f + num2 * 0.3f);
                }
                setThunderSoundTimer(ps, 0.22f - num2 * 0.08f);
            }
        }
    }
}
