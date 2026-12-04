using HarmonyLib;
using Overload;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace GameMod
{
    public class MPWeaponBehavior
    {

        /// <summary>
        /// Thunderbolt Tweaks
        /// </summary>
        internal static class Thunderbolt
        {
            private static int m_charge_loop_index = -1;
            private static float m_tb_overchargedamage_multiplier = 4f; // 4.0dps self-damage instead of stock 1.0dps)
            private static float m_muzzle_adjust = 0.2f; // Projectile exit point offsets

            internal static void StopThunderboltSelfDamageLoop()
            {
                if (m_charge_loop_index != -1)
                {
                    GameManager.m_audio.StopSound(m_charge_loop_index);
                    m_charge_loop_index = -1;
                }
            }

            private static float GetThunderboltSelfDamageMultiplier()
            {
                return GameplayManager.IsMultiplayer ? m_tb_overchargedamage_multiplier : 1f;
            }

            // Self damage and charge time
            internal static void BeforeThunderCharge(PlayerShip __instance)
            {
                if (__instance.m_refire_time <= 0f && __instance.m_thunder_power == 0f)
                    StopThunderboltSelfDamageLoop();
            }

            // Audio cue once charged
            internal static void AfterThunderCharge(PlayerShip __instance)
            {
                if (__instance.isLocalPlayer && __instance.m_thunder_power >= 2f && m_charge_loop_index == -1)
                {
                    m_charge_loop_index = GameManager.m_audio.PlayCue2DLoop((int)SoundEffect.cine_sfx_warning_loop, 1f, 0f, 0f, true);
                }
            }

            // Override self-damage ramping
            internal static float GetSelfChargeDamage(float num, PlayerShip playerShip)
            {
                return GetThunderboltSelfDamageMultiplier() * num;
            }

            internal static Vector3 AdjustLeftPos(Vector3 muzzle_pos, Vector3 c_right)
            {
                return GameplayManager.IsMultiplayerActive ? muzzle_pos + c_right * m_muzzle_adjust : muzzle_pos;
            }

            internal static Vector3 AdjustRightPos(Vector3 muzzle_pos, Vector3 c_right)
            {
                return GameplayManager.IsMultiplayerActive ? muzzle_pos + c_right * -m_muzzle_adjust : muzzle_pos;
            }

            internal static void OnPlayerShipDestroy()
            {
                StopThunderboltSelfDamageLoop();
            }

            internal static void OnPlayerShipDisable()
            {
                StopThunderboltSelfDamageLoop();
            }

            internal static void OnPlayerShipUpdate(PlayerShip __instance)
            {
                bool boostStopsFire = __instance.m_boosting && !MPBoostFire.Enabled;
                if ((boostStopsFire || __instance.m_dead || __instance.m_dying) && GameplayManager.IsMultiplayerActive && __instance.isLocalPlayer)
                {
                    StopThunderboltSelfDamageLoop();
                }
            }
        }
    }

    /// <summary>
    /// Cyclone Tweaks
    /// </summary>
    internal static class Cyclone
    {
        private static FieldInfo _PlayerShip_flak_fire_count_Field = typeof(PlayerShip).GetField("flak_fire_count", BindingFlags.NonPublic | BindingFlags.Instance);
        public static int CycloneSpinupStartingStep = 0;

        /// <summary>
        /// Simply adjust flak_fire_count input which would normally start at 0 in existing formula:
        /// 1f - Mathf.Min((float)flak_fire_count * 0.05f, (c_player.m_weapon_level[(int)c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.4f : 0.25f)
        /// </summary>
        /// <param name="player_ship"></param>
        /// <returns></returns>
        internal static float GetCycloneSpinupAdjustment(PlayerShip player_ship)
        {
            int flak_fire_count = (int)_PlayerShip_flak_fire_count_Field.GetValue(player_ship);

            if (CycloneSpinupStartingStep != 0)
            {
                if (flak_fire_count == 0)
                {
                    _PlayerShip_flak_fire_count_Field.SetValue(player_ship, CycloneSpinupStartingStep);
                    flak_fire_count = CycloneSpinupStartingStep;
                }
            }

            return 1f - Mathf.Min(flak_fire_count * 0.05f, (player_ship.c_player.m_weapon_level[(int)player_ship.c_player.m_weapon_type] != WeaponUnlock.LEVEL_2B) ? 0.4f : 0.25f);
        }
    }
}