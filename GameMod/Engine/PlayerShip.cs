using GameMod.Perf;
using System.Collections.Generic;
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
    [HarmonyPatch(typeof(PlayerShip), "UpdateChatMessage")]
    class PlayerShip_UpdateChatMessage
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return EngineLogNoise.ReplaceChatReturnLogging(instructions);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "EnablePlayerLevelCollision")]
    class PlayerShip_EnablePlayerLevelCollision
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return EngineLogNoise.ReplaceCollisionLogging(instructions);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "CanFire")]
    class PlayerShip_CanFire
    {
        static bool Prefix(PlayerShip __instance, ref bool __result)
        {
            if (!MPBoostFire.Enabled)
                return true;
            __result = MPBoostFire.AllowsFire(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DrawEffectMesh")]
    class MPCloak_PlayerShip_DrawEffectMesh
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPCloak.TranspileDrawEffectMesh(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Start")]
    static class MPColliderSwap_PlayerShip_Start
    {
        static void Postfix(PlayerShip __instance)
        {
            MPColliderSwap.OnPlayerShipStart(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    static class MPPlayerShip_FixedUpdateProcessControlsInternal_ColliderSwap
    {
        static void Postfix(PlayerShip __instance)
        {
            MPColliderSwap.OnFixedUpdateProcessControlsInternal(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "StartDying")]
    class MPDeathExplosion_PlayerShip_StartDying
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPDeathExplosion.TranspileStartDying(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ApplyDamage")]
    class MPDeathReview_PlayerShip_ApplyDamage
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPDeathReview.TranspileApplyDamage(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateReadChatControls")]
    class MPDeathReview_PlayerShip_UpdateReadChatControls
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPDeathReview_PatchShowMpScoreboard.Transpiler(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "AllowedToUseFullChat")]
    class LobbyBotsPage_PlayerShip_AllowedToUseFullChat
    {
        static bool Prefix(ref bool __result)
        {
            if (!Bots.LobbyBotsPage.IsOpen)
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateReadImmediateControls")]
    internal class MPLoadouts_PlayerShip_UpdateReadImmediateControls
    {
        public static void Prefix(PlayerShip __instance)
        {
            MPLoadouts.OnUpdateReadImmediateControls(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SwitchVisibleWeapon")]
    class MPLoadouts_PlayerShip_SwitchVisibleWeapon
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(PlayerShip __instance, bool force_visible = false, WeaponType wt = WeaponType.NUM)
        {
            return MPLoadouts.OnSwitchVisibleWeapon(__instance, force_visible, wt);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SpewItemsOnDeath")]
    class MPLoadouts_PlayerShip_SpewItemsOnDeath
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPLoadouts.TranspileSpewItemsOnDeath(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip))]
    [HarmonyPatch("FrameUpdateReadKeysFromInput")]
    class MPObserverReadKeys
    {
        static void Prefix()
        {
            MPObserver.OnFrameUpdateReadKeysFromInput();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DrawEffectMesh")]
    class MPObserverDisableEffectMeshForObservedPlayer
    {
        static bool Prefix(PlayerShip __instance)
        {
            return MPObserver.OnDrawEffectMesh(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RpcApplyDamage")]
    class MPObserverSetDamageEffects
    {
        static void Postfix(PlayerShip __instance, float hitpoints, float damage, float damage_scaled, float damage_min)
        {
            MPObserver.SetObservedDamageEffects(__instance, hitpoints, damage, damage_scaled, damage_min);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RpcApplyDamage")]
    class MPObserver_PlayerShip_RpcApplyDamage
    {
        static void Postfix(PlayerShip __instance, float hitpoints, float damage, float damage_scaled, float damage_min)
        {
            MPObserver.RecordObservedDamage(__instance, hitpoints, damage, damage_scaled, damage_min);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "MaybeFireMissile")]
    class MPObserver_PlayerShip_MaybeFireMissile
    {
        static bool Prefix(PlayerShip __instance)
        {
            return MPObserver.OnMaybeFireMissile(__instance);
        }
    }

    [HarmonyPatch(typeof(Overload.PlayerShip), "SetCockpitVisibility")]
    class MPOpponentCockpits_Disable1
    {
        static void Postfix(PlayerShip __instance)
        {
            MPOpponentCockpits.OnSetCockpitVisibility(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "TryChargeAttackStart")]
    class MPSmash_TryChargeAttackStart
    {
        private static bool Prefix(PlayerShip __instance)
        {
            return MPSmash.OnTryChargeAttackStart(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ProcessCollision")]
    class MPSmash_ProcessCollision
    {
        private static void Prefix(PlayerShip __instance, Collision collision)
        {
            MPSmash.OnProcessCollision(__instance, collision);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "MaybeDoChargeAttackFinish")]
    class MPSmash_MaybeDoChargeAttackFinish
    {
        private static bool Prefix()
        {
            return MPSmash.OnMaybeDoChargeAttackFinish();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ThunderCharge")]
    internal class MPSpawnInvuln_PlayerShip_ThunderCharge
    {
        static void Postfix(Player ___c_player)
        {
            MPSpawnInvuln.OnThunderCharge(___c_player);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SpewItemsOnDeath")]
    class MPSpew_PlayerShip_SpewItemsOnDeath
    {
        static void Prefix(PlayerShip __instance)
        {
            MPSpew.OnSpewItemsOnDeath(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ThunderCharge")]
    class MPWeaponBehavior_Thunderbolt_PlayerShip_ThunderCharge
    {
        static void Prefix(PlayerShip __instance)
        {
            MPWeaponBehavior.Thunderbolt.BeforeThunderCharge(__instance);
        }

        static void Postfix(PlayerShip __instance)
        {
            MPWeaponBehavior.Thunderbolt.AfterThunderCharge(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "OnDestroy")]
    class MPWeaponBehavior_Thunderbolt_PlayerShip_OnDestroy
    {
        static void Postfix()
        {
            MPWeaponBehavior.Thunderbolt.OnPlayerShipDestroy();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "OnDisable")]
    class MPWeaponBehavior_Thunderbolt_PlayerShip_OnDisable
    {
        static void Postfix()
        {
            MPWeaponBehavior.Thunderbolt.OnPlayerShipDisable();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateAll")]
    class MPClientExtrapolation_FixedUpdateAll
    {
        private static void Postfix()
        {
            MPClientExtrapolation.AfterFixedUpdateAll();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "MaybeFireMissile")]
    class CreeperSyncRunOutSync
    {
        static void Postfix(float ___m_refire_missile_time, Player ___c_player)
        {
            MPCreeperSync.AfterMaybeFireMissile(___m_refire_missile_time, ___c_player);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdatePreDying")]
    class MPDeathRollSync_PlayerShip_FixedUpdatePreDying
    {
        static void Prefix(PlayerShip __instance)
        {
            MPDeathRollSync.BeforeFixedUpdatePreDying(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "TargetCreateDisconnectFlash")]
    class MPJoinInProgress_PlayerShip_TargetCreateDisconnectFlash
    {
        static void Postfix(PlayerShip __instance)
        {
            MPJoinInProgress.AfterTargetCreateDisconnectFlash(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ProcessFiringControls")]
    class MPSniperPacketsProcessFiringControls
    {
        static void Postfix(PlayerShip __instance)
        {
            MPSniperPackets.AfterProcessFiringControls(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FireFlare")]
    class MPSniperPacketsFireFlare
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSniperPackets.TranspileFireFlare(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "CallRpcFireFlare")]
    class MPSniperPacketsCallRpcFireFlare
    {
        private static bool Prefix(PlayerShip __instance)
        {
            return MPSniperPackets.BeforeCallRpcFireFlare(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ProcessFlareAndHeadlightControls")]
    class MPSniperPacketsProcessFlareAndHeadlightControls
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSniperPackets.TranspileProcessFlareAndHeadlightControls(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "MaybeFireMissile")]
    class MPSniperPacketsMaybeFireMissile
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPSniperPackets.TranspileMaybeFireMissile(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DetonatorInFlight")]
    class MPSniperPacketsDetonatorInFlight
    {
        static bool Prefix(PlayerShip __instance)
        {
            return MPSniperPackets.BeforeDetonatorInFlight(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateShipColors")]
    class MPTeamsShipColors
    {
        static void Prefix(ref MpTeam team, ref int glow_color, ref int decal_color)
        {
            MPTeams.BeforeUpdateShipColors(ref team, ref glow_color, ref decal_color);
        }
    }

    // Rim color is Team0/Team1/Anarchy dependent
    [HarmonyPatch(typeof(PlayerShip), "UpdateRimColor")]
    class MPTeams_PlayerShip_UpdateRimColor
    {
        static bool Prefix(PlayerShip __instance, bool mp)
        {
            return MPTeams.BeforeUpdateRimColor(__instance, mp);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SpewItemsOnDeath")]
    class CTFSpewItemsOnDeath
    {
        private static void Postfix(PlayerShip __instance)
        {
            CTF.AfterSpewItemsOnDeath(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class CTFCarrierGlow
    {
        private static void Postfix(PlayerShip __instance)
        {
            CTF.AfterPlayerShipUpdate(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "StartDying")]
    class MatchModeRace_PlayerShip_StartDying
    {
        static void Postfix(Vector3 dir, PlayerShip __instance)
        {
            Race.AfterStartDying(dir, __instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "StartDying")]
    class MPSniperPacketsStartDying
    {
        static void Postfix(PlayerShip __instance)
        {
            MPSniperPackets.AfterStartDying(__instance);
        }
    }

    [HarmonyPatch(typeof(Overload.PlayerShip), "get_IsCockpitVisible")]
    public class PlayerShip_IsCockpitVisible_DuringExit
    {
        static bool Prefix(ref bool __result)
        {
            return ExitCutscene.ForceCockpitVisible(ref __result);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    internal class JoystickRotationFix_FixedUpdateProcessControlsInternal
    {
        static void Prefix(PlayerShip __instance)
        {
            JoystickRotationFix.RememberShip(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    class MPObserverFixedUpdateProcess
    {
        static bool Prefix(PlayerShip __instance)
        {
            return MPObserver.OnFixedUpdateProcessControlsInternal(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Awake")]
    class FrameTimeInit
    {
        private static void Postfix()
        {
            FrameTime.ApplyShowFramerateSetting();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateReadImmediateControls")]
    internal class ControlsExt_PlayerShip_UpdateReadImmediateControls
    {
        static void Postfix(PlayerShip __instance)
        {
            ControlsExt.ToggleLoadoutPrimaryOnHotkey(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SwitchVisibleWeapon")]
    class Debugging_PlayerShip_SwitchVisibleWeapon
    {
        static bool Prefix(PlayerShip __instance, bool force_visible = false, WeaponType wt = WeaponType.NUM)
        {
            return Debugging.SwitchVisibleWeapon(__instance, force_visible, wt);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ProcessFiringControls")]
    internal class ProcessFiringControls
    {
        private static void Prefix(PlayerShip __instance)
        {
            MPAnticheat.LimitRefireTime(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ApplyDamage")]
    internal class LogOnDamage
    {
        public static void Prefix(DamageInfo di, PlayerShip __instance)
        {
            ServerStatLog.RecordDamage(di, __instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    public static class MPServerOptimization_FixedUpdateProcessControlsInternal
    {
        public static bool Prefix(PlayerShip __instance)
        {
            return MPServerOptimization.ApplyClientPhysics(__instance);
        }

        public static void Postfix(PlayerShip __instance)
        {
            MPServerOptimization.SendClientPhysics(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateReadControls")]
    public static class MPServerOptimization_FixedUpdateReadControls
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPServerOptimization.TranspileReadControls(codes);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    class TelemetryMod_PlayerShip_FixedUpdateProcessControlsInternal
    {
        private static void Prefix()
        {
            TelemetryMod.PlayerShipFixedUpdateProcessControlsInternalPrefix();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ApplyDamage")]
    class TelemetryMod_PlayerShip_ApplyDamage
    {
        private static void Postfix(DamageInfo di, PlayerShip __instance)
        {
            TelemetryMod.PlayerShipApplyDamagePostfix(di, __instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Awake")]
    class MPInstareap_PlayerShip_Awake
    {
        static void Postfix()
        {
            MPInstareap.PlayerShipAwakePostfix();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Awake")]
    class VRScale_PlayerShip_Update
    {
        private static void Postfix(PlayerShip __instance)
        {
            VRScale.PlayerShipUpdatePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class MPInstareap_PlayerShip_Update
    {
        static void Prefix()
        {
            MPInstareap.PlayerShipUpdatePrefix();
        }

        static void Postfix(PlayerShip __instance)
        {
            MPInstareap.PlayerShipUpdatePostfix(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class MPObserverFollowPlayer
    {
        static void Postfix(PlayerShip __instance)
        {
            MPObserver.FollowObservedPlayer(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class MPObserver_PlayerShip_Update
    {
        static void Postfix(PlayerShip __instance)
        {
            MPObserver.ExpireDamageNumbers(__instance);
        }
    }

    // Edge color effect needs changed for Team matches, otherwise leave as global m_damage_material (red).  This is primarily noticeable as fully charged TB glow
    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class MPTeams_PlayerShip_Update
    {
        static void Postfix(PlayerShip __instance)
        {
            MPTeams.AfterPlayerShipUpdate(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class MPWeaponBehavior_Thunderbolt_PlayerShip_Update
    {
        static void Postfix(PlayerShip __instance)
        {
            MPWeaponBehavior.Thunderbolt.OnPlayerShipUpdate(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class PlayerShip_Update_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.Update(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateProcessControlsInternal")]
    class PlayerShip_FixedUpdateProcessControlsInternal_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.FixedUpdateProcessControlsInternal(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateReadImmediateControls")]
    class PlayerShip_UpdateReadImmediateControls_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.UpdateReadImmediateControls(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DyingUpdate")]
    class PlayerShip_DyingUpdate_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.DyingUpdate(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "MaybeFireWeapon")]
    class PlayerShip_MaybeFireWeapon_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.MaybeFireWeapon(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "ThunderCharge")]
    class PlayerShip_ThunderCharge_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix(PlayerShip __instance)
        {
            PlayerShipOverride.ThunderCharge(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RpcApplyDamageEffects")]
    class MPInstareap_PlayerShip_RpcApplyDamageEffects
    {
        static void Prefix(ref float damage)
        {
            MPInstareap.PlayerShipRpcApplyDamageEffectsPrefix(ref damage);
        }
    }

    [HarmonyPatch]
    class Playback_PlayerShip_Update
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            return Playback.PlayerShipUpdateTargetMethods();
        }

        static bool Prefix()
        {
            return Playback.PlayerShipUpdatePrefix();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "FixedUpdateAll")]
    class Recorder_PlayerShip_FixedUpdateAll
    {
        static void Postfix()
        {
            Recorder.PlayerShipFixedUpdateAllPostfix();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RpcApplyDamage")]
    class Recorder_RpcApplyDamage
    {
        static void Postfix(PlayerShip __instance, float damage_scaled)
        {
            Recorder.RpcApplyDamagePostfix(__instance, damage_scaled);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RpcApplyDamageEffects")]
    class Recorder_RpcApplyDamageEffects
    {
        static void Postfix(PlayerShip __instance, DamageType damage_type, float damage,
                Vector3 damage_pos)
        {
            Recorder.RpcApplyDamageEffectsPostfix(__instance, damage_type, damage, damage_pos);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "StartDyingCamera")]
    class PlayerShip_StartDyingCamera
    {
        static void Postfix(PlayerShip __instance)
        {
            if (__instance.c_player.isLocalPlayer)
                System.GC.Collect();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DrawEffectMesh")]
    class PlayerShip_DrawEffectMesh
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ShipEffectMesh.UseCachedMountFilters(instructions, "DrawEffectMesh");
        }

        static bool Prefix(PlayerShip __instance, ref MaterialPropertyBlock ___m_spawn_mpb, float str, bool cloak)
        {
            if (!ShipEffectMesh.EffectMeshOutsideView(__instance))
                return true;
            ShipEffectMesh.KeepEffectMeshProperties(ref ___m_spawn_mpb, str, cloak);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DrawEffectMeshWeapon")]
    class PlayerShip_DrawEffectMeshWeapon
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ShipEffectMesh.UseCachedMountFilters(instructions, "DrawEffectMeshWeapon");
        }

        static bool Prefix(PlayerShip __instance, ref MaterialPropertyBlock ___m_spawn_mpb, float str)
        {
            if (!ShipEffectMesh.EffectMeshOutsideView(__instance))
                return true;
            ShipEffectMesh.KeepEffectMeshProperties(ref ___m_spawn_mpb, str, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Awake")]
    class PlayerShip_Awake
    {
        static void Postfix(PlayerShip __instance)
        {
            ShipGuiLayout.Apply(__instance);
            ShipLightCull.InstallOnShip(__instance);
            ShipMeshCombine.Attach(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "Update")]
    class PlayerShip_Update
    {
        static void Postfix(PlayerShip __instance)
        {
            RemoteThunderboltLight.SwitchOffWhenDark(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateMaterial")]
    class PlayerShip_UpdateMaterial
    {
        static void Postfix(PlayerShip __instance, ref float ___m_prev_headlight, float ___m_headlight_brightness)
        {
            ShipMaterialLatch.Close(__instance, ref ___m_prev_headlight, ___m_headlight_brightness);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "RestoreLights")]
    class PlayerShip_RestoreLights
    {
        static void Postfix(PlayerShip __instance)
        {
            ShipLightCull.Rearm(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SetCockpitVisibility")]
    class PlayerShip_SetCockpitVisibility
    {
        static void Postfix(PlayerShip __instance)
        {
            RenderExperiments.KeepShipShadowsOff(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SetCustomBody")]
    class PlayerShip_SetCustomBody
    {
        static void Postfix(PlayerShip __instance)
        {
            ShipMaterialLatch.Reopen(__instance);
            RenderExperiments.KeepShipShadowsOff(__instance);
            ShipMeshCombine.Attach(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "SetCustomWings")]
    class PlayerShip_SetCustomWings
    {
        static void Postfix(PlayerShip __instance)
        {
            ShipMaterialLatch.Reopen(__instance);
            RenderExperiments.KeepShipShadowsOff(__instance);
            ShipMeshCombine.Attach(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DeactivateCloak")]
    class PlayerShip_DeactivateCloak
    {
        static void Postfix(PlayerShip __instance)
        {
            ShipMeshCombine.Reassert(__instance);
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "DrawEffectMesh")]
    class ServerCleanup_PlayerShip_DrawEffectMesh
    {
        static bool Prepare()
        {
            return ServerCleanup.SkipVisuals;
        }

        static bool Prefix()
        {
            return ServerCleanup.DrawsVisuals();
        }
    }

    [HarmonyPatch(typeof(PlayerShip), "UpdateMaterial")]
    class ServerCleanup_PlayerShip_UpdateMaterial
    {
        static bool Prepare()
        {
            return ServerCleanup.SkipVisuals;
        }

        static bool Prefix()
        {
            return ServerCleanup.DrawsVisuals();
        }
    }
}
