using System;
using HarmonyLib;
using Overload;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Networking;

namespace GameMod
{

    static class MPClassic
    {
        public static bool mms_classic_spawns { get; set; }

        public static string GetMMSClassicSpawns()
        {
            return MenuManager.GetToggleSetting(Convert.ToInt32(mms_classic_spawns));
        }

        public static bool matchEnabled { get; set; } = false;

        internal static bool OnCanUnlockWeapon(Player __instance, WeaponType wt, ref bool __result)
        {
            if (!GameplayManager.IsMultiplayer || !MPClassic.matchEnabled)
                return true;

            if (__instance.m_weapon_level[(int)wt] == WeaponUnlock.LOCKED || (wt == WeaponType.IMPULSE && __instance.m_weapon_level[(int)wt] == WeaponUnlock.LEVEL_1))
            {
                __result = true;
            }
            else
            {
                __result = false;
            }

            return false;
        }

        /// <summary>
        /// Replace Player::UnlockWeapon() function
        /// </summary>
        internal static bool OnUnlockWeapon(ref bool __result, Player __instance, WeaponType wt, bool silent = false, bool picked_up = false)
        {
            if (!GameplayManager.IsMultiplayer || !MPClassic.matchEnabled)
                return true;

            if (!NetworkServer.active)
            {
                Debug.LogWarning("[Server] function 'System.Boolean Overload.Player::UnlockWeapon(Overload.WeaponType,System.Boolean,System.Boolean)' called on client");
                __result = false;
                return false;
            }
            if (__instance.m_weapon_level[(int)wt] == WeaponUnlock.LOCKED || (wt == WeaponType.IMPULSE && __instance.m_weapon_level[(int)wt] == WeaponUnlock.LEVEL_1))
            {
                __instance.m_weapon_picked_up[(int)wt] = picked_up;
                if (__instance.WeaponUsesAmmo(wt))
                {
                    __instance.AddAmmo(200, true, false, true);
                }
                else
                {
                    __instance.AddEnergy(10f, true, false);
                }

                if (wt == WeaponType.IMPULSE)
                {
                    __instance.m_weapon_level[(int)wt] = WeaponUnlock.LEVEL_2A;
                    __instance.m_weapon_picked_up[(int)wt] = true;
                    MPAutoSelection.WeaponPickup.UnlockWeaponEvent(WeaponType.IMPULSE, __instance);
                }
                else
                {
                    __instance.m_weapon_level[(int)wt] = ((!GameplayManager.IsChallengeMode && !GameplayManager.IsMultiplayer) ? WeaponUnlock.LEVEL_0 : WeaponUnlock.LEVEL_1);
                }
                __instance.CallRpcUnlockWeaponClient(wt, silent);
                __result = true;
            }
            else
            {
                __result = false;
            }

            return false;
        }

        /// <summary>
        /// Replace Player::UnlockWeaponClient() function
        /// </summary>
        internal static bool OnUnlockWeaponClient(Player __instance, WeaponType wt, bool silent)
        {
            if (!GameplayManager.IsMultiplayer || !MPClassic.matchEnabled)
                return true;

            if (wt != WeaponType.IMPULSE)
                return true;

            if (!silent && __instance.isLocalPlayer)
            {
                GameplayManager.AddHUDMessage(Loc.LS("IMPULSE+ UPGRADED TO IMPULSE++ Q"), -1, true);
                SFXCueManager.PlayRawSoundEffect2D(SoundEffect.hud_notify_message1, 1f, 0.15f, 0.1f, false);
                __instance.m_weapon_level[(int)wt] = WeaponUnlock.LEVEL_2A;
            }

            if (__instance.isLocalPlayer)
            {
                __instance.MaybeShow3rdWeaponTip();
                __instance.UpdateCurrentWeaponName();
            }

            return false;
        }

        internal static bool MatchEnabledHelper()
        {
            return GameplayManager.IsMultiplayer && !MPClassic.matchEnabled;
        }

        /// <summary>
        /// Force loadouts to Imp/Falc
        /// </summary>
        internal static void OnBuildPrivateMatchData(PrivateMatchDataMessage __result)
        {
            if (!MPClassic.mms_classic_spawns)
                return;

            __result.m_force_loadout = 1;
            __result.m_force_w1 = WeaponType.IMPULSE;
            __result.m_force_w2 = WeaponType.NUM;
            __result.m_force_m1 = MissileType.FALCON;
            __result.m_force_m2 = MissileType.NUM;
        }

        internal static bool flag2(Player player, bool flag, bool flag2, WeaponType wt)
        {
            if (!GameplayManager.IsMultiplayer || !MPClassic.matchEnabled)
                return true;

            if (wt == WeaponType.IMPULSE && player.m_weapon_level[(int)wt] == WeaponUnlock.LEVEL_1)
            {
                return true;
            }
            else
            {
                return true;
            }
        }

        /// <summary>
        /// Despawn spewed primaries after 30 seconds.
        /// </summary>
        internal static bool OnMaybeDespawnPowerup(Item __instance, ref float __result)
        {
            if (MPClassic.matchEnabled && GameplayManager.IsMultiplayerActive && Server.IsActive() && __instance.m_spawn_point == -1 &&
                (bool)AccessTools.Field(typeof(Item), "m_spewed").GetValue(__instance)
            )
            {
                switch (__instance.m_type)
                {
                    case ItemType.WEAPON_IMPULSE:
                    case ItemType.WEAPON_CYCLONE:
                    case ItemType.WEAPON_REFLEX:
                    case ItemType.WEAPON_DRILLER:
                    case ItemType.WEAPON_SHOTGUN:
                    case ItemType.WEAPON_FLAK:
                    case ItemType.WEAPON_THUNDERBOLT:
                    case ItemType.WEAPON_LANCER:
                        __result = 0.25f;
                        return false;
                    default:
                        return true;
                }
            }

            return true;
        }
    }
}
