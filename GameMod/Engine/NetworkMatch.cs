using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.Bots;
using GameMod.Overrides;
using GameMod.Replay;
using HarmonyLib;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(NetworkMatch), "RandomAllowedSuperSpawn")]
    class MPAlwaysCloaked_RandomAllowedSuperSpawn
    {
        private static void Prefix()
        {
            MPAlwaysCloaked.OnRandomAllowedSuperSpawn();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "UpdatePlayerLoadout")]
    class MPLoadouts_NetworkMatch_UpdatePlayerLoadout
    {
        static void Prefix(int lobby_id, ref Overload.LoadoutDataMessage ldm)
        {
            MPLoadouts.OnUpdatePlayerLoadout(lobby_id, ref ldm);
        }
    }

    // Update lobby status display
    [HarmonyPatch(typeof(NetworkMatch), "OnAcceptedToLobby")]
    class MPModifiers_MPModifiers_NetworkMatch_OnAcceptedToLobby
    {
        static void Postfix()
        {
            MPModifiers.UpdateLobbyStatus();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ProcessLobbyCountdown")]
    class MPModifiers_NetworkMatch_ProcessLobbyCountdown
    {
        static void Prefix()
        {
            MPModifiers.OnProcessLobbyCountdown();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetMode")]
    class MPObserver_NetworkMatch_SetMode
    {
        static bool Prefix(MatchMode mode, ref MatchMode ___m_match_mode)
        {
            return MPObserver.OnSetMode(mode, ref ___m_match_mode);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "AddWeaponSpawn")]
    public class MPPrimaries_NetworkMatch_AddWeaponSpawn
    {
        public static bool Prefix(WeaponType wt)
        {
            return MPPrimaries.OnAddWeaponSpawn(wt);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetSpawnSuperTimer")]
    class MPSuperCheck
    {
        static bool Prefix(ref float ___m_spawn_super_timer)
        {
            return global::GameMod.MPSuperCheck.OnSetSpawnSuperTimer(ref ___m_spawn_super_timer);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class CreeperSyncMatchInit
    {
        static void Prefix()
        {
            MPCreeperSync.BeforeInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPDeathReview_InitBeforeEachMatch
    {
        private static void Prefix()
        {
            MPDeathReview.OnInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPErrorSmoothingFix_InitBeforeEachMatch
    {
        private static void Prefix()
        {
            MPErrorSmoothingFix.BeforeInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "NetSystemOnUpdateGameSession")]
    class JIPNetOnUpdateGS
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileNetSystemOnUpdateGameSession(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "NetSystemNotifyPlayerConnected")]
    class JIPPlayerConn
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileNetSystemNotifyPlayerConnected(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "AcceptNewConnection")]
    class JIPAcceptConn
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileAcceptNewConnection(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetMatchState")]
    class JIPSetMatchState
    {
        private static bool Prefix(MatchState state)
        {
            return MPJoinInProgress.BeforeSetMatchState(state);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SortAnarchyPlayerList")]
    class MPJoinInProgress_NetworkMatch_SortAnarchyPlayerList
    {
        static void Prefix()
        {
            MPJoinInProgress.BeforeSortAnarchyPlayerList();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "FindPrivateMatchGrouping")]
    class MPMaxPlayerFindPMG
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileFindPrivateMatchGrouping(instructions);
        }

        static void Postfix(DistributedMatchUp.Match[] __result)
        {
            MPMaxPlayer.AfterFindPrivateMatchGrouping(__result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetModeString")]
    class MPModPrivateData_NetworkMatch_GetModeString
    {
        static bool Prefix(MatchMode mode, ref string __result)
        {
            return MPModPrivateData.BeforeGetModeString(ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "OnAcceptedToLobby")]
    class MPTweaksAcceptedToLobby
    {
        private static void Prefix(AcceptedToLobbyMessage accept_msg)
        {
            MPTweaks.BeforeOnAcceptedToLobby(accept_msg);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "CanLaunchCountdown")]
    class MPTweaks_NetworkMatch_CanLaunchCountdown
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPTweaks.TranspileCanLaunchCountdown(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeSpawnPowerup")]
    public class MPTags_NetworkMatch_MaybeSpawnPowerup
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPTags.TranspileMaybeSpawnPowerup(instructions);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetSpawnBasicTimer")]
    class MPTags_NetworkMatch_SetSpawnBasicTimer
    {
        static bool Prefix()
        {
            return MPTags.BeforeSetSpawnBasicTimer();
        }
    }

    //Disable scoring during Postgame state
    [HarmonyPatch(typeof(NetworkMatch), "MaybeEndDeathPause")]
    internal class MonsterballDisablePostgameScore
    {
        private static void Prefix()
        {
            MonsterballAddon.BeforeMaybeEndDeathPause();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetTeamName")]
    static class MPTeamsName
    {
        static bool Prefix(MpTeam team, ref string __result)
        {
            return MPTeams.BeforeGetTeamName(team, ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "Init")]
    static class MPTeamsInit
    {
        static void Prefix()
        {
            MPTeams.BeforeNetworkMatchInit();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "StartPlaying")]
    static class MPTeamsStartPlaying
    {
        static void Prefix()
        {
            MPTeams.BeforeStartPlaying();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    static class MPTeamsInitBeforeEachMatch
    {
        static void Prefix()
        {
            MPTeams.BeforeInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class NetworkMatch_InitBeforeEachMatch
    {
        static void Prefix()
        {
            MPSpawnExtension.ResetForNewLevel();
        }
    }

    // team balancing for new player
    [HarmonyPatch(typeof(NetworkMatch), "NetSystemGetTeamForPlayer")]
    static class MPTeamsForPlayer
    {
        static bool Prefix(ref MpTeam __result, int connection_id)
        {
            return MPTeams.BeforeNetSystemGetTeamForPlayer(ref __result, connection_id);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetHighestScoreTeamAnarchy")]
    static class MPTeamsHighest
    {
        static bool Prefix(ref int __result)
        {
            return MPTeams.BeforeGetHighestScoreTeamAnarchy(ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetHighestScorePowercore")]
    static class MPTeamsHighestMB
    {
        static bool Prefix(ref int __result)
        {
            return MPTeams.BeforeGetHighestScorePowercore(ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class CTFInitBeforeEachMatch
    {
        private static void Postfix()
        {
            CTF.AfterInitBeforeEachMatch();
        }
    }

    // only called on server
    [HarmonyPatch(typeof(NetworkMatch), "StartPlaying")]
    class CTFStartPlaying
    {
        private static void Postfix()
        {
            CTF.AfterStartPlaying();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "IsTeamMode")]
    class CTFIsTeamMode
    {
        private static bool Prefix(MatchMode mode, ref bool __result)
        {
            return CTF.BeforeIsTeamMode(mode, ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetHighestScore")]
    class CTFGetHighestScore
    {
        private static bool Prefix(ref int __result)
        {
            return CTF.BeforeGetHighestScore(ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "PowerupLevelStart")]
    class MatchModeRace_NetworkMatch_PowerupLevelStart
    {
        static void Prefix()
        {
            Race.BeforePowerupLevelStart();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "PowerupLevelStart")]
    public class MPPrimaries_NetworkMatch_PowerupLevelStart
    {
        public static bool Prefix(ref int[] ___m_spawn_weapon_count)
        {
            return MPPrimaries.OnPowerupLevelStart(ref ___m_spawn_weapon_count);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeEndScore")]
    class NetworkMatch_MaybeEndScore
    {
        static bool Prefix()
        {
            return Race.BeforeMaybeEndScore();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeEndTimer")]
    class NetworkMatch_MaybeEndTimer
    {
        static bool Prefix()
        {
            return Race.BeforeMaybeEndTimer();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeEndTimer")]
    class MaybeEndTimer
    {
        public static bool Prefix()
        {
            return MPSuddenDeath.BeforeMaybeEndTimer();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MatchModeRace_NetworkMatch_InitBeforeEachMatch
    {
        private static void Postfix()
        {
            Race.AfterInitBeforeEachMatch();
        }
    }

    // the level remains active, disable windtunnels to prevent continuous bumping in menus
    [HarmonyPatch(typeof(NetworkMatch), "NetSystemShutdown")]
    class DisableWindTunnels
    {
        static void Prefix()
        {
            Race.BeforeNetSystemShutdown();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ExitMatch")]
    internal class JoystickRotationFix_NetworkMatch_ExitMatch
    {
        static void Postfix()
        {
            JoystickRotationFix.ResetServerSupport();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "OnAcceptedToLobby")]
    class MPSetupAcceptedToLobby
    {
        static void Postfix()
        {
            MPSetup.ApplyMatchOLModData();
        }
    }

    // Update lobby status display
    [HarmonyPatch(typeof(NetworkMatch), "OnAcceptedToLobby")]
    class PresetData_MPModifiers_NetworkMatch_OnAcceptedToLobby
    {
        static void Postfix()
        {
            PresetData.UpdateLobbyStatus();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetDefaultMatchSettings")]
    class MPSetupDefault
    {
        public static void Postfix()
        {
            MPSetup.ResetMatchSettings();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ApplyPrivateMatchSettings")]
    class MPSetupApplyPMD
    {
        private static void Postfix(ref bool __result, PrivateMatchDataMessage pmd, ref int ___m_num_players_to_start_match)
        {
            MPSetup.ApplyPrivateMatchData(ref __result, pmd, ref ___m_num_players_to_start_match);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "GetHighestScoreAnarchy")]
    class MPScoreboards_NetworkMatch_GetHighestScoreAnarchy_AssistSwitch
    {
        private static int Postfix(int result)
        {
            return MPScoreboards.AdjustHighestScoreForAssists(result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "StartLobby")]
    class ServerTrackerPost
    {
        public static void Postfix()
        {
            GameMod.ServerTrackerPost.StartPinging();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "StartPlaying")]
    internal class LogOnConnect
    {
        private static void Prefix()
        {
            ServerStatLog.OnStartPlaying();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ExitMatch")]
    internal class LogOnExit
    {
        private static void Prefix()
        {
            ServerStatLog.OnExitMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ProcessLobbyChatMessageOnServer")]
    class MPChatCommands_ProcessLobbyMessage {
        private static bool Prefix(int sender_connection_id, LobbyChatMessage msg) {
            return MPChatCommand.ProcessLobbyMessage(sender_connection_id, msg);
        }
    }

    // Don't update Gamelift pings anymore.
    [HarmonyPatch(typeof(NetworkMatch), "UpdateGameliftPings")]
    class DisableGameLiftPings {
        private static bool Prefix() {
            return false;
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "NetSystemOnGameSessionStart")]
    class MPBanPlayers_FindGameCreator
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPBanPlayers.TranspileFindGameCreator(codes);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "NetSystemOnGameSessionStart")]
    class NetworkMatch_NetSystemOnGameSessionStart
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator ilGen)
        {
            return MPModPrivateData.TranspileNetSystemOnGameSessionStart(instructions, ilGen);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "AcceptNewConnection")]
    class MPBanPlayers_AcceptNewConnection {
        private static void Postfix(ref bool __result, int connection_id, int version, string player_name, string player_session_id, string player_id, string player_uid) {
            MPBanPlayers.CheckJoiningPlayer(ref __result, connection_id, version, player_name, player_session_id, player_id, player_uid);
        }
    }

    // Apply the bans when the match starts
    [HarmonyPatch(typeof(NetworkMatch), "StartPlaying")]
    class MPBanPlayers_OnStartPlaying {
        private static void Postfix() {
            MPBanPlayers.ApplyAllBans();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "StartPlaying")]
    internal class MPItemCollideWithLayer31
    {
        private static void Postfix()
        {
            MPCeiling.OnStartPlaying();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "SetPlayerId")]
    class MPChatCommands_SetPlayerId {
        private static void Prefix(ref string player_id) {
            MPBanPlayers.FallBackToLocalPlayerId(ref player_id);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "TryLocalMatchmaking")]
    class MPServerHostFilter
    {
        private static bool Prepare()
        {
            return MPInternet.ReadHostArg();
        }

        private static void Prefix(List<DistributedMatchUp.Match> candidates, DistributedMatchUp.Match backfillSeedMatch)
        {
            MPInternet.IgnoreWrongHostMatches(candidates, backfillSeedMatch);
        }
    }

    [HarmonyPatch]
    class MPInternetIgnoreIPHostnameForMatchmaking
    {
        public static MethodBase TargetMethod()
        {
            return MPInternet.FindMatchmakingPasswordCallback();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPInternet.TranspileMatchmakingPassword(codes);
        }
    }

    [HarmonyPatch]
    class MPInternetHandleInvalidMatchmakingData
    {
        static MethodBase TargetMethod()
        {
            return MPInternet.FindMatchmakingDataCallback();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPInternet.TranspileSkipNullPlayerId(instructions);
        }
    }

    [HarmonyPatch]
    class JIPStartBackfill
    {
        private static MethodBase TargetMethod()
        {
            return MPJoinInProgress.HostActiveMatchInfoStartMatchmakerBackfillTarget();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileHostActiveMatchInfoStartMatchmakerBackfill(codes);
        }
    }

    [HarmonyPatch]
    class JIPDoTick
    {
        private static MethodBase TargetMethod()
        {
            return MPJoinInProgress.HostActiveMatchInfoDoTickTarget();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileHostActiveMatchInfoDoTick(codes);
        }
    }

    [HarmonyPatch]
    class JIPOnUpdateGS
    {
        private static MethodBase TargetMethod()
        {
            return MPJoinInProgress.HostActiveMatchInfoOnUpdateGameSessionTarget();
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileHostActiveMatchInfoOnUpdateGameSession(codes);
        }
    }

    [HarmonyPatch]
    class MPMaxTryLocalMatchmaking
    {
        static MethodBase TargetMethod()
        {
            return MPMaxPlayer.TryLocalMatchmakingTarget();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return MPMaxPlayer.TranspileTryLocalMatchmaking(instructions);
        }
    }

    [HarmonyPatch]
    class MPReduceJoinTimeout
    {
        private static MethodBase TargetMethod()
        {
            return global::GameMod.MPReduceJoinTimeout.HostPlayerMatchmakerInfoGetStatusTarget();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return global::GameMod.MPReduceJoinTimeout.TranspileHostPlayerMatchmakerInfoGetStatus(codes);
        }
    }

    [HarmonyPatch]
    static class MPTeamsCanStartNow
    {
        static MethodBase TargetMethod()
        {
            return MPTeams.FindCanStartNowMethod();
        }

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> cs)
        {
            return MPTeams.TranspileCanStartNow(cs);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPAudioTaunts_NetworkMatch_InitBeforeEachMatch
    {
        static void Postfix()
        {
            MPAudioTaunts.AServer.NetworkMatchInitBeforeEachMatchPostfix();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPBanPlayers_InitBeforeEachMatch {
        private static void Postfix() {
            MPBanPlayers.ClearMatchCreator();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPClientExtrapolation_InitBeforeEachMatch
    {
        private static void Postfix()
        {
            MPClientExtrapolation.AfterInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPDeathReview_NetworkMatch_InitBeforeEachMatch
    {
        private static void Postfix()
        {
            MPDeathReview.OnNetworkMatchInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "NetSystemOnGameSessionStart")]
    class Hosting_NetworkMatch_NetSystemOnGameSessionStart
    {
        static void Postfix()
        {
            Hosting.NetworkMatchNetSystemOnGameSessionStartPostfix();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "CanLaunchCountdown")]
    class Hosting_NetworkMatch_CanLaunchCountdown
    {
        static bool Prefix(ref bool __result)
        {
            return Hosting.NetworkMatchCanLaunchCountdownPrefix(ref __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "AddPlayerToLobby")]
    class Hosting_NetworkMatch_AddPlayerToLobby
    {
        static void Postfix(int connection_id, string name, PlayerLobbyData __result)
        {
            Hosting.NetworkMatchAddPlayerToLobbyPostfix(connection_id, name, __result);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "RemoveConnectionId")]
    class Hosting_NetworkMatch_RemoveConnectionId
    {
        static void Prefix(int connection_id)
        {
            Hosting.NetworkMatchRemoveConnectionIdPrefix(connection_id);
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPInstareap_NetworkMatch_InitBeforeEachMatch
    {
        static void Postfix()
        {
            MPInstareap.NetworkMatchInitBeforeEachMatchPostfix();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    internal class MPLoadouts_NetworkMatch_InitBeforeEachMatch
    {
        static void Postfix()
        {
            MPLoadouts.NetworkLoadouts.Clear();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPSpawnHealth_NetworkMatch_InitBeforeEachMatch
    {
        static void Postfix()
        {
            MPSpawnHealth.Reset();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class SuddenDeathInitBeforeEachMatch
    {
        private static void Postfix()
        {
            MPSuddenDeath.AfterInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "InitBeforeEachMatch")]
    class MPTweaksInitBeforeEachMatch
    {
        private static void Postfix()
        {
            MPTweaks.AfterInitBeforeEachMatch();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeSpawnPowerup")]
    class MPInstareap_NetworkMatch_MaybeSpawnPowerup
    {
        static bool Prefix()
        {
            return MPInstareap.NetworkMatchMaybeSpawnPowerupPrefix();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "MaybeSpawnPowerup")]
    public class MPPrimaries_NetworkMatch_MaybeSpawnPowerup
    {
        public static void Prefix()
        {
            MPPrimaries.OnMaybeSpawnPowerup();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ExitMatch")]
    class Recorder_ExitMatch
    {
        static void Prefix()
        {
            Recorder.ExitMatchPrefix();
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "StartMatchMakerRequest")]
    class NetworkMatch_StartMatchMakerRequest_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix()
        {
            NetworkMatchOverride.StartMatchMakerRequest();
            return false;
        }
    }

    [HarmonyPatch(typeof(NetworkMatch), "ProcessLobby")]
    class NetworkMatch_ProcessLobby_Override
    {
        [HarmonyPriority(Priority.Last)]
        static bool Prefix()
        {
            NetworkMatchOverride.ProcessLobby();
            return false;
        }
    }
}
