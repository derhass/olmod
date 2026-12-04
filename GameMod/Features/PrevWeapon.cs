using Overload;

namespace GameMod
{

    /// <summary>
    /// Author: Tobias/luponix (adaptation of luponix' identified fix)
    /// Created: 2019-08-21
    /// </summary>
    static class PrevWeaponSync
    {
        internal static void PrevWeaponUpdate(PlayerShip player)
        {
            player.c_player.CallCmdSetCurrentWeapon(player.c_player.m_weapon_type);
        }
    }
}
