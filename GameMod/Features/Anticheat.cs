using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod
{
    internal static class MPAnticheat
    {
        internal static void LimitRefireTime(PlayerShip __instance)
        {
            if (!GameplayManager.IsMultiplayer)
            {
                return;
            }

            if (!(__instance.c_player.JustPressed(CCInput.FIRE_WEAPON) && MPBoostFire.AllowsFire(__instance)))
            {
                return;
            }

            if (__instance.c_player.m_overdrive)
            {
                return;
            }

            if (__instance.c_player.m_weapon_type != WeaponType.CRUSHER && __instance.c_player.m_weapon_type != WeaponType.LANCER) {
                return;
            }

            if (__instance.m_refire_time > 0)
            {
                __instance.m_refire_time = Mathf.Max(__instance.m_refire_time, 1f / 20f);
            }
            return;
        }

        internal static void UnbindJoystick8Buttons()
        {
            for (var x = 0; x <= 1; x++)
            {
                for (var y = 14; y <= 15; y++)
                {
                    if (Controls.m_input_kc[x, y] == KeyCode.Joystick8Button10 || Controls.m_input_kc[x, y] == KeyCode.Joystick8Button11)
                    {
                        Controls.m_input_kc[x, y] = KeyCode.None;
                    }
                }
            }
        }
    }
}
