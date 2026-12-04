using GameMod.Perf;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.Logging;
using GameMod.Overrides;
using GameMod.Replay;
using HarmonyLib;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Player), "UpdateUpgrades")]
    class Player_UpdateUpgrades
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return EngineLogNoise.ReplaceUpgradeLogging(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), "Update")]
    class MPAlwaysCloaked_Update
    {
        private static void Postfix(Player __instance)
        {
            MPAlwaysCloaked.OnPlayerUpdate(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "CanUnlockWeapon")]
    class MPClassic_Player_CanUnlockWeapon
    {
        static bool Prefix(Player __instance, WeaponType wt, ref bool __result)
        {
            return MPClassic.OnCanUnlockWeapon(__instance, wt, ref __result);
        }
    }

    [HarmonyPatch(typeof(Player), "UnlockWeapon")]
    class MPClassic_Player_UnlockWeapon
    {
        static bool Prefix(ref bool __result, Player __instance, WeaponType wt, bool silent = false, bool picked_up = false)
        {
            return MPClassic.OnUnlockWeapon(ref __result, __instance, wt, silent, picked_up);
        }
    }

    [HarmonyPatch(typeof(Player), "UnlockWeaponClient")]
    class MPClassic_Player_UnlockWeaponClient
    {
        static bool Prefix(Player __instance, WeaponType wt, bool silent)
        {
            return MPClassic.OnUnlockWeaponClient(__instance, wt, silent);
        }
    }

    [HarmonyPatch(typeof(Player), "PrepareForMP")]
    static class MPPlayer_PrepareForMP_ColliderSwap
    {
        static bool Prefix(Player __instance)
        {
            return MPColliderSwap.OnPrepareForMP(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "LerpRemotePlayer")]
    static class MPPlayer_LerpRemotePlayer_ColliderSwap
    {
        static void Postfix(Player __instance)
        {
            MPColliderSwap.OnLerpRemotePlayer(__instance);
        }
    }

    // Entry point for client changing loadout selection in active match (pregame or after death)
    [HarmonyPatch(typeof(Player), "CallCmdToggleLoadout")]
    internal class MPLoadouts_Player_CallCmdToggleLoadout
    {
        static void Postfix(Player __instance)
        {
            MPLoadouts.SendCustomLoadoutToServer((MPLoadouts.mms_selected_loadout_idx + 1) % 4);
        }
    }

    [HarmonyPatch(typeof(Player), "GetMpModifierIcon")]
    class MPModifiers_Player_GetMpModifierIcon
    {
        static bool Prefix(int idx, bool mod1, ref int __result)
        {
            return MPModifiers.OnGetMpModifierIcon(idx, mod1, ref __result);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcAddKill")]
    class MPNegativeKills
    {
        private static void Prefix(Player __instance, int killer_connection_id, int killed_connection_id)
        {
            global::GameMod.MPNegativeKills.OnRpcAddKill(__instance, killer_connection_id, killed_connection_id);
        }
    }

    [HarmonyPatch(typeof(Player), "UnlockWeaponClient")]
    class MPNoNewWeaponSound
    {
        private static IEnumerable<CodeInstruction> Transpiler(ILGenerator ilGen, IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.MPNoNewWeaponSound.TranspileUnlockWeaponClient(ilGen, codes);
        }
    }

    [HarmonyPatch(typeof(Player), "CmdSendFullChat")]
    class MPObserverChat
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPObserver.TranspileCmdSendFullChat(codes);
        }
    }

    [HarmonyPatch(typeof(Overload.Player), "RestorePlayerShipDataAfterRespawn")]
    class MPOpponentCockpits_Disable2
    {
        static void Postfix(Player __instance)
        {
            MPOpponentCockpits.OnRestorePlayerShipDataAfterRespawn(__instance);
        }
    }

    // apply changed health after ship data setup
    [HarmonyPatch(typeof(Player), "RestorePlayerShipDataAfterRespawn")]
    class MPSpawnHealth_Player_RestorePlayerShipDataAfterRespawn
    {
        static void Postfix(Player __instance)
        {
            MPSpawnHealth.ApplyHealthOnServer(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RestorePlayerShipDataAfterRespawn")]
    class MPSpawnInitialization
    {
        static void Prefix(Player __instance)
        {
            global::GameMod.MPSpawnInitialization.OnRestorePlayerShipDataAfterRespawn(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateInvul")]
    internal class MPSpawnInvuln_Player_UpdateInvul
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSpawnInvuln.TranspileUpdateInvul(codes);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcShowWarningMessage")]
    class MPSuperAlert_Player_RpcShowWarningMessage
    {
        static void Postfix(int type)
        {
            MPSuperAlert.OnRpcShowWarningMessage(type);
        }
    }

    [HarmonyPatch(typeof(Player), "GetModifierMinXP")]
    class MPUnlockAllModifiers
    {
        static void Postfix(ref int __result)
        {
            MPUnlockAll.OnGetModifierMinXP(ref __result);
        }
    }

    [HarmonyPatch(typeof(Player), "NetworkPlayerAwake")]
    class MPMaxPlayerSnapshot
    {
        static void Prefix(Player __instance)
        {
            MPMaxPlayer.BeforeNetworkPlayerAwake(__instance);
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileNetworkPlayerAwake(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), "FindAssistPlayer")]
    class MPMaxPlayerFindAssistPlayer
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileFindAssistPlayer(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), MethodType.Constructor)]
    class MPMaxPlayerDamageRecordSizeIncrease
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspilePlayerConstructor(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), "AddRecentDamage")]
    class MPMaxPlayerAddRecentDamageDamageRecordSizeIncrease
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileAddRecentDamage(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateNetworkPlayer")]
    class MPMaxPlayerUpdateNetworkPlayerDamageRecordSizeIncrease
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileUpdateNetworkPlayer(instructions);
        }
    }

    [HarmonyPatch(typeof(Player), "Networkm_weapon_type", MethodType.Setter)]
    class MPSniperPacketsPlayerSynchronizeWeapon
    {
        static bool Prefix(Player __instance, WeaponType value)
        {
            return MPSniperPackets.BeforeSetNetworkWeaponType(__instance, value);
        }
    }

    [HarmonyPatch(typeof(Player), "Networkm_weapon_type_prev", MethodType.Setter)]
    class MPSniperPacketsPlayerSynchronizeWeaponPrev
    {
        static bool Prefix(Player __instance, WeaponType value)
        {
            return MPSniperPackets.BeforeSetNetworkWeaponTypePrev(__instance, value);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcSetEnergy")]
    class MPSniperPacketsDisableRpcSetEnergy
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeRpcSetEnergy(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcSetAmmo")]
    class MPSniperPacketsDisableRpcSetAmmo
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeRpcSetAmmo(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "AddEnergy")]
    class MPSniperPacketsAddEnergy
    {
        static void Postfix(bool __result, Player __instance, float energy)
        {
            MPSniperPackets.AfterAddEnergy(__result, __instance, energy);
        }
    }

    [HarmonyPatch(typeof(Player), "AddEnergyDefault")]
    class MPSniperPacketsAddEnergyDefault
    {
        static void Postfix(bool __result, Player __instance, float energy)
        {
            MPSniperPackets.AfterAddEnergyDefault(__result, __instance, energy);
        }
    }

    [HarmonyPatch(typeof(Player), "AddWeakEnergy")]
    class MPSniperPacketsAddWeakEnergy
    {
        static void Postfix(Player __instance, float energy, float max_energy)
        {
            MPSniperPackets.AfterAddWeakEnergy(__instance, energy, max_energy);
        }
    }

    [HarmonyPatch(typeof(Player), "TargetAddHUDMessageEnergyIncreased")]
    class MPSniperPacketsTargetAddHUDMessageEnergyIncreased
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeTargetAddHUDMessageEnergyIncreased(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "UseEnergy")]
    class MPSniperPacketsUseEnergy
    {
        static bool Prefix(Player __instance, float amount)
        {
            return MPSniperPackets.BeforeUseEnergy(__instance, amount);
        }
    }

    [HarmonyPatch(typeof(Player), "AddAmmo")]
    class MPSniperPacketsAddAmmo
    {
        static void Postfix(bool __result, Player __instance, int ammo)
        {
            MPSniperPackets.AfterAddAmmo(__result, __instance, ammo);
        }
    }

    [HarmonyPatch(typeof(Player), "TargetAddHUDMessageAmmoIncreased")]
    class MPSniperPacketsTargetAddHUDMessageAmmoIncreased
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeTargetAddHUDMessageAmmoIncreased(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "UseAmmo")]
    class MPSniperPacketsUseAmmo
    {
        static bool Prefix(Player __instance, int amount)
        {
            return MPSniperPackets.BeforeUseAmmo(__instance, amount);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToNextMissileWithAmmo")]
    class MPSniperPacketsSwitchToNextMissileWithAmmo
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeSwitchToNextMissileWithAmmo(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "Networkm_missile_type", MethodType.Setter)]
    class MPSniperPacketsPlayerSynchronizeMissile
    {
        static bool Prefix(Player __instance, MissileType value)
        {
            return MPSniperPackets.BeforeSetNetworkMissileType(__instance, value);
        }
    }

    [HarmonyPatch(typeof(Player), "Networkm_missile_type_prev", MethodType.Setter)]
    class MPSniperPacketsPlayerSynchronizeMissilePrev
    {
        static bool Prefix(Player __instance, MissileType value)
        {
            return MPSniperPackets.BeforeSetNetworkMissileTypePrev(__instance, value);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcSetMissileType")]
    class MPSniperPacketsRpcSetMissileType
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeRpcSetMissileType(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcSetMissileAmmo")]
    class MPSniperPacketsRpcSetMissileAmmo
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeRpcSetMissileAmmo(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "AddMissileAmmo")]
    class MPSniperPacketsAddMissileAmmo
    {
        static void Prefix(Player __instance, int amt, MissileType mt, bool silent = false, bool super = false)
        {
            MPSniperPackets.BeforeAddMissileAmmo(__instance, amt, mt, super);
        }
    }

    [HarmonyPatch(typeof(Player), "OnKilledByPlayer")]
    class CTFOnKilledByPlayer
    {
        private static void Prefix(Player __instance, DamageInfo di)
        {
            CTF.BeforeOnKilledByPlayer(__instance, di);
        }
    }

    [HarmonyPatch(typeof(Player), "OnKilledByPlayer")]
    class Player_OnKilledByPlayer_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(Player __instance, DamageInfo di)
        {
            PlayerOverride.OnKilledByPlayer(__instance, di);
            return false;
        }
    }

    [HarmonyPatch(typeof(Player), "IsPressed")]
    class Player_IsPressed
    {
        static void Postfix(CCInput cc_type, ref bool __result, Player __instance)
        {
            CTF.AfterPlayerIsPressed(cc_type, ref __result, __instance);
        }
    }

    [HarmonyPatch(typeof(Player), MethodType.Constructor)]
    internal class ControlsExt_Player_Constructor
    {
        static void Postfix(Player __instance)
        {
            ControlsExt.ResizeInputCount(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "AddEnergyDefault")]
    internal class MPSoundExt_Player_AddEnergyDefault
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSoundExt.TranspileEnergyCueTimer(codes);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcAddAssist")]
    class MPScoreboards_Player_RpcAddAssist
    {
        private static bool Prefix()
        {
            return MPScoreboards.ShouldTrackAssists();
        }
    }

    [HarmonyPatch(typeof(Player), "CmdSendFullChat")]
    class MPChatCommands_ProcessIngameMessage {
        private static bool Prefix(int sender_connection_id, string sender_name, MpTeam sender_team, string msg) {
            return MPChatCommand.ProcessIngameMessage(sender_connection_id, sender_name, sender_team, msg);
        }
    }

    [HarmonyPatch(typeof(Player), "ApplyFixedUpdateInputMessage")]
    public static class MPServerOptimization_ApplyFixedUpdateInputMessage
    {
        public static bool Prefix(Player __instance, PlayerEncodedInput input)
        {
            return MPServerOptimization.DecodeButtonsOnly(__instance, input);
        }

        public static void Postfix(Player __instance, PlayerEncodedInput input)
        {
            MPServerOptimization.RecordCurrentPhysics(__instance, input);
        }
    }

    [HarmonyPatch(typeof(Player), "RewindStateToMessage")]
    public static class MPServerOptimization_RewindStateToMessage
    {
        public static void Postfix(PlayerShip ___c_player_ship, PlayerStateToClientMessage msg)
        {
            MPServerOptimization.RestoreUnsyncedShipState(___c_player_ship, msg);
        }
    }

    [HarmonyPatch(typeof(Player), "UnlockWeaponClient")]
    class WeaponPickup
    {
        public static void Postfix(WeaponType wt, bool silent, Player __instance)
        {
            MPAutoSelection.WeaponPickup.WeaponPickupPostfix(wt, silent, __instance);
        }
    }

    [HarmonyPatch(typeof(Player), "UnlockWeaponClient")]
    class MPLoadouts_Player_UnlockWeaponClient
    {
        public static void Postfix(WeaponType wt, bool silent, Player __instance)
        {
            MPLoadouts.OnUnlockWeaponClient(wt, silent, __instance);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToAmmoWeapon")]
    class OutOfAmmo
    {
        private static bool Prefix(Player __instance)
        {
            return MPAutoSelection.OutOfAmmoPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToAmmoWeapon")]
    class MPSniperPacketsSwitchToAmmoWeapon
    {
        static bool Prefix(Player __instance, ref bool __result)
        {
            return MPSniperPackets.BeforeSwitchToAmmoWeapon(__instance, ref __result);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToEnergyWeapon")]
    class OutOfEnergy
    {
        private static bool Prefix(Player __instance)
        {
            return MPAutoSelection.OutOfEnergyPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToEnergyWeapon")]
    class MPSniperPacketsSwitchToEnergyWeapon
    {
        static bool Prefix(Player __instance)
        {
            return MPSniperPackets.BeforeSwitchToEnergyWeapon(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "MaybeSwitchToNextMissile")]
    class NextLastMissileBasedOnPriority
    {
        public static bool Prefix(Player __instance)
        {
            return MPAutoSelection.NextLastMissileBasedOnPriorityPrefix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "AddMissileAmmo")]
    class MPAutoSelection_Player_AddMissileAmmo
    {
        public static void Postfix(int amt, MissileType mt, Player __instance)
        {
            MPAutoSelection.PlayerAddMissileAmmoPostfix(amt, mt, __instance);
        }
    }

    [HarmonyPatch(typeof(Player), "NextWeapon")]
    class MPWeaponCycling_Player_NextWeapon
    {
        [HarmonyPriority(Priority.Last)]
        public static bool Prefix(Player __instance, bool prev = false)
        {
            return MPWeaponCycling.PlayerNextWeaponPrefix(__instance, prev);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToNextMissileWithAmmo")]
    class MPWeaponCycling_Player_SwitchToNextMissileWithAmmo
    {
        [HarmonyPriority(Priority.Last)]
        public static bool Prefix(Player __instance, bool prev = false)
        {
            return MPWeaponCycling.PlayerSwitchToNextMissileWithAmmoPrefix(__instance, prev);
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToEnergyWeapon")]
    class MPWeaponCycling_Player_SwitchToEnergyWeapon
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            MPWeaponCycling.PlayerSwitchToEnergyWeaponPrefix();
        }

        public static void Postfix()
        {
            MPWeaponCycling.PlayerSwitchToEnergyWeaponPostfix();
        }
    }

    [HarmonyPatch(typeof(Player), "SwitchToAmmoWeapon")]
    class MPWeaponCycling_Player_SwitchToAmmoWeapon
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            MPWeaponCycling.PlayerSwitchToAmmoWeaponPrefix();
        }

        public static void Postfix()
        {
            MPWeaponCycling.PlayerSwitchToAmmoWeaponPostfix();
        }
    }

    [HarmonyPatch(typeof(Player), "OnStartLocalPlayer")]
    class MPInstareap_Player_OnStartLocalPlayer
    {
        static void Postfix()
        {
            MPInstareap.PlayerOnStartLocalPlayerPostfix();
        }
    }

    [HarmonyPatch(typeof(Player), "UpdateCurrentWeaponName")]
    class MPInstareap_PlayerShip_UpdateCurrentWeaponName
    {
        static void Postfix(Player __instance)
        {
            MPInstareap.PlayerShipUpdateCurrentWeaponNamePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcAddKill")]
    class Recorder_RpcAddKill
    {
        static void Postfix(string killer_name, string killed_name, int kill_type)
        {
            Recorder.RpcAddKillPostfix(killer_name, killed_name, kill_type);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcAddDeath")]
    class Recorder_RpcAddDeath
    {
        static void Postfix(Player __instance)
        {
            Recorder.RpcAddDeathPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcAddAssist")]
    class Recorder_RpcAddAssist
    {
        static void Postfix(Player __instance)
        {
            Recorder.RpcAddAssistPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RestorePlayerShipDataAfterRespawn")]
    class Recorder_RestorePlayerShipDataAfterRespawn
    {
        static void Postfix(Player __instance)
        {
            Recorder.RestorePlayerShipDataAfterRespawnPostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcShowWarningMessage")]
    class Recorder_RpcShowWarningMessage
    {
        static void Postfix(int type)
        {
            Recorder.RpcShowWarningMessagePostfix(type);
        }
    }

    [HarmonyPatch(typeof(Player), "RpcPlayItemPickupFX")]
    class Recorder_RpcPlayItemPickupFX
    {
        static void Postfix(Player __instance, ItemType type)
        {
            Recorder.RpcPlayItemPickupFXPostfix(__instance, type);
        }
    }

    [HarmonyPatch(typeof(Player), "RestorePlayerShipDataAfterRespawn")]
    class Player_RestorePlayerShipDataAfterRespawn
    {
        static void Postfix(Player __instance)
        {
            ShipMeshCombine.Respawned(__instance.c_player_ship);
        }
    }
}
