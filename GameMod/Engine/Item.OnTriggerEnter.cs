using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class ItemOverride
    {
        static readonly Func<Item, Collider, bool> ItemIsReachable_OnTriggerEnter = EngineAccess.Method<Func<Item, Collider, bool>>(typeof(Item), "ItemIsReachable");
        static readonly Action<Item, Player> TryFakePickup_OnTriggerEnter = EngineAccess.Method<Action<Item, Player>>(typeof(Item), "TryFakePickup");
        static readonly Action<Item, Player> PlayItemPickupFX_OnTriggerEnter = EngineAccess.Method<Action<Item, Player>>(typeof(Item), "PlayItemPickupFX");
        static readonly Func<Item, bool> getFakePickedUp_OnTriggerEnter = EngineAccess.Getter<Item, bool>("m_fake_picked_up");

        public static void OnTriggerEnter(Item item, Collider other)
        {
            if (other.attachedRigidbody == null)
            {
                return;
            }
            PlayerShip component = other.attachedRigidbody.GetComponent<PlayerShip>();
            if (component == null)
            {
                return;
            }
            Player c_player = component.c_player;
            if (!ItemIsReachable_OnTriggerEnter(item, other) || (bool)component.m_dying)
            {
                return;
            }
            bool flag = false;
            bool flag2 = false;
            if (GameplayManager.IsMultiplayerActive && !Overload.NetworkManager.IsServer())
            {
                if (c_player.isLocalPlayer && !getFakePickedUp_OnTriggerEnter(item))
                {
                    TryFakePickup_OnTriggerEnter(item, c_player);
                }
                return;
            }
            if (Robot.m_guidebot_powerup_goal == ItemType.NUM || item.m_type == Robot.m_guidebot_powerup_goal || (Robot.m_guidebot_powerup_goal == ItemType.POWERUP_ENERGY && item.m_type == ItemType.POWERUP_AMMO))
            {
                Robot.m_player_picked_up_guidebot_powerup = true;
            }
            switch (item.m_type)
            {
                case ItemType.POWERUP_SHIELD:
                    flag = c_player.AddArmor(GameplayManager.dl_powerup_shields[(int)GameplayManager.DifficultyLevel], false, false);
                    break;
                case ItemType.POWERUP_ENERGY:
                    flag = c_player.AddEnergy(GameplayManager.dl_powerup_energy[(int)GameplayManager.DifficultyLevel], false, false);
                    break;
                case ItemType.POWERUP_AMMO:
                    flag = ((!GameplayManager.IsMultiplayerActive) ? c_player.AddAmmo((!item.m_super) ? ((int)GameplayManager.dl_powerup_ammo[(int)GameplayManager.DifficultyLevel]) : 1000, false, item.m_super, false) : c_player.AddAmmo((!item.m_super) ? 50 : 1000, false, item.m_super, false));
                    break;
                case ItemType.POWERUP_ALIEN_ORB:
                    flag |= c_player.AddArmor(GameplayManager.dl_powerup_shields[(int)GameplayManager.DifficultyLevel] * 0.5f, true, false);
                    flag |= c_player.AddEnergy(GameplayManager.dl_powerup_energy[(int)GameplayManager.DifficultyLevel] * 0.25f, true, false);
                    flag |= c_player.AddAmmo((int)(GameplayManager.dl_powerup_ammo[(int)GameplayManager.DifficultyLevel] * 0.2f), true, false, false);
                    if (flag)
                    {
                        c_player.CallTargetAddHUDMessage(c_player.connectionToClient, Loc.LSN("ARMOR, ENERGY, AND AMMO INCREASED"), -1, false);
                    }
                    break;
                case ItemType.TEMP_INVULN:
                    c_player.AddXP(1);
                    c_player.m_spawn_invul_active = false;
                    flag = c_player.StartInvul((!c_player.m_unlock_item_duration) ? Player.TEMP_POWER_TIMER : 30f, false);
                    break;
                case ItemType.TEMP_CLOAK:
                    c_player.AddXP(1);
                    flag = c_player.StartCloak();
                    break;
                case ItemType.TEMP_RAPID:
                    c_player.AddXP(1);
                    flag = c_player.StartRapid();
                    break;
                case ItemType.MISSILE_FALCON:
                    c_player.UnlockMissile(MissileType.FALCON);
                    flag = c_player.AddMissileAmmo(item.m_amount, MissileType.FALCON, false, item.m_super);
                    break;
                case ItemType.MISSILE_HUNTER:
                    c_player.UnlockMissile(MissileType.HUNTER);
                    flag = c_player.AddMissileAmmo((!GameplayManager.IsMultiplayerActive) ? item.m_amount : 3, MissileType.HUNTER, false, item.m_super);
                    break;
                case ItemType.MISSILE_DEVASTATOR:
                    c_player.UnlockMissile(MissileType.DEVASTATOR);
                    flag = c_player.AddMissileAmmo(item.m_amount, MissileType.DEVASTATOR, false, item.m_super);
                    break;
                case ItemType.MISSILE_CREEPER:
                    c_player.UnlockMissile(MissileType.CREEPER);
                    flag = c_player.AddMissileAmmo(item.m_amount, MissileType.CREEPER, false, item.m_super);
                    break;
                case ItemType.MISSILE_POD:
                    c_player.UnlockMissile(MissileType.MISSILE_POD);
                    flag = c_player.AddMissileAmmo((!GameplayManager.IsMultiplayerActive) ? item.m_amount : 15, MissileType.MISSILE_POD, false, item.m_super);
                    break;
                case ItemType.MISSILE_SMART:
                    c_player.UnlockMissile(MissileType.NOVA);
                    flag = c_player.AddMissileAmmo(item.m_amount, MissileType.NOVA, false, item.m_super);
                    break;
                case ItemType.MISSILE_TIMEBOMB:
                    c_player.UnlockMissile(MissileType.TIMEBOMB);
                    flag = c_player.AddMissileAmmo(item.m_amount, MissileType.TIMEBOMB, false, item.m_super);
                    break;
                case ItemType.MISSILE_VORTEX:
                    c_player.UnlockMissile(MissileType.VORTEX);
                    flag = c_player.AddMissileAmmo((!GameplayManager.IsMultiplayerActive) ? item.m_amount : 2, MissileType.VORTEX, false, item.m_super);
                    break;
                case ItemType.WEAPON_DRILLER:
                case ItemType.WEAPON_FLAK:
                case ItemType.WEAPON_CYCLONE:
                case ItemType.WEAPON_THUNDERBOLT:
                case ItemType.WEAPON_REFLEX:
                case ItemType.WEAPON_IMPULSE:
                case ItemType.WEAPON_SHOTGUN:
                case ItemType.WEAPON_LANCER:
                    {
                        c_player.AddXP(1);
                        WeaponType weaponType = Item.ItemToWeaponType(item.m_type);
                        flag2 = c_player.m_weapon_level[(int)weaponType] != WeaponUnlock.LOCKED;
                        flag = c_player.UnlockWeapon(weaponType, false, true);
                        flag2 = MPClassic.flag2(c_player, flag, flag2, weaponType);
                        if (Overload.NetworkManager.IsServer() && flag && flag2)
                        {
                            NetworkMatch.AddWeaponSpawn(weaponType);
                        }
                        break;
                    }
                case ItemType.KEY_SECURITY:
                    c_player.AddXP(5);
                    flag = c_player.AddKey();
                    Robot.m_player_picked_up_security_key = true;
                    break;
                case ItemType.UPGRADE_L1:
                    c_player.AddXP(2);
                    c_player.AddUpgradePoint(false, false);
                    flag = true;
                    break;
                case ItemType.UPGRADE_L2:
                    c_player.AddXP(2);
                    c_player.AddUpgradePoint(true, false);
                    flag = true;
                    break;
                case ItemType.LOG_ENTRY:
                    c_player.AddXP(1);
                    GameplayManager.PickupLogEntry();
                    flag = true;
                    break;
            }
            GameplayManager.AddStatsPowerup(item.m_type, item.m_secret);
            if (flag)
            {
                if (item.m_secret)
                {
                    c_player.AddXP(2);
                }
                if (GameplayManager.IsMultiplayerActive)
                {
                    c_player.CallRpcPlayItemPickupFX(item.m_type, item.m_super);
                }
                else
                {
                    PlayItemPickupFX_OnTriggerEnter(item, c_player);
                }
                foreach (ScriptBase script in item.triggered_on_pickup)
                {
                    script.SendMessage("ActivateScriptLink", null, SendMessageOptions.DontRequireReceiver);
                }
                if (item.m_spawn_point > -1 && item.m_spawn_point < Item.HasLiveItem.Length)
                {
                    Item.HasLiveItem[item.m_spawn_point] = false;
                }
                RobotManager.RemoveItemFromList(item);
                MPNoDupes.SetItemTypeToNoneAndDestroy(item);
            }
            else
            {
                item.m_secret = false;
            }
        }
    }
}
