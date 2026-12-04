using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Server), "OnLoadoutDataMessage")]
    class MPDestructibleMissiles_Server_OnLoadoutDataMessage
    {
        static void Postfix(NetworkMessage msg)
        {
            MPDestructibleMissiles.OnLoadoutDataMessage(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "SendLoadoutDataToClients")]
    internal class MPLoadouts_Server_SendLoadoutDataToClients
    {
        static void Postfix()
        {
            MPLoadouts.OnSendLoadoutDataToClients();
        }
    }

    [HarmonyPatch(typeof(Server),  "SendLoadoutDataToClients")]
    class MPModifiers_Server_SendLoadoutDataToClients
    {
        static void Prefix()
        {
            MPModifiers.OnSendLoadoutDataToClients();
        }
    }

    [HarmonyPatch(typeof(Server), "AllConnectionsHavePlayerReadyForCountdown")]
    class MPObserverSpawnPatch
    {
        static void Postfix(bool __result)
        {
            MPObserver.OnAllConnectionsHavePlayerReadyForCountdown(__result);
        }
    }

    [HarmonyPatch(typeof(Server), "SendProjectileFiredToClients")]
    class MPObserverFired
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPObserver.TranspileSendProjectileFiredToClients(codes);
        }
    }

    [HarmonyPatch(typeof(Server), "SendLoadoutDataToClients")]
    class MPSpawnHealth_Server_SendLoadoutDataToClients
    {
        static void Postfix()
        {
            MPSpawnHealth.OnSendLoadoutDataToClients();
        }
    }

    // the initial spawn does not trigger RestorePlayerShipDataAfterRespawn
    [HarmonyPatch(typeof(Server), "RespawnPlayer")]
    class MPSpawnHealth_Server_RespawnPlayer
    {
        static void Postfix(Player player)
        {
            MPSpawnHealth.ApplyHealthOnServer(player);
        }
    }

    [HarmonyPatch(typeof(Server), "SendSnapshotsToPlayers")]
    class CreeperSyncSend
    {
        static void Postfix()
        {
            MPCreeperSync.AfterSendSnapshotsToPlayers();
        }
    }

    [HarmonyPatch(typeof(Server), "OnPlayerJoinLobbyMessage")]
    class JIPJoinLobby
    {
        private static void Postfix(NetworkMessage msg)
        {
            MPJoinInProgress.AfterOnPlayerJoinLobbyMessage(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "OnReadyForCountdownToServer")]
    class JIPReadyForCountdown
    {
        private static void Postfix(NetworkMessage msg)
        {
            MPJoinInProgress.AfterOnReadyForCountdownToServer(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "SendSnapshotsToPlayers")]
    public class MPNoPositionCompression_SendSnapshotsToPlayers
    {
        public static bool Prefix()
        {
            return MPNoPositionCompression.BeforeSendSnapshotsToPlayers();
        }
    }

    [HarmonyPatch(typeof(Server), "SendUpdatedStateToPlayers")]
    public class MPNoPositionCompression_SendUpdatedStateToPlayers
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPNoPositionCompression.TranspileSendUpdatedStateToPlayers(codes);
        }
    }

    [HarmonyPatch(typeof(Server), "ProjectileTypeHasLaunchDataSynced")]
    class MPSniperPacketsProjectileTypeHasLaunchDataSynced
    {
        static bool Prefix(ref bool __result)
        {
            return MPSniperPackets.BeforeProjectileTypeHasLaunchDataSynced(ref __result);
        }
    }

    [HarmonyPatch(typeof(Server), "SendJustPressedOrJustReleasedMessage")]
    class MPSniperPacketsSendJustPressedOrJustReleasedMessage
    {
        static bool Prefix(Player player, CCInput button)
        {
            return MPSniperPackets.BeforeSendJustPressedOrJustReleasedMessage(player, button);
        }
    }

    [HarmonyPatch(typeof(Server), "OnLoadoutDataMessage")]
    class MPTweaksOnLoadoutDataMessage
    {
        private static void Postfix(NetworkMessage msg)
        {
            MPTweaks.AfterOnLoadoutDataMessage(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class JoystickRotationFix_Server_RegisterHandlers
    {
        static void Postfix()
        {
            JoystickRotationFix.RegisterServerHandler();
        }
    }

    [HarmonyPatch(typeof(Server), "SendPostgameToAllClients")]
    class JoystickRotationFix_Server_SendPostgameToAllClients
    {
        private static void Postfix()
        {
            JoystickRotationFix.ClearClientSettings();
        }
    }

    [HarmonyPatch(typeof(Server), "OnAddPlayerMessage")]
    class MPIPLogging_NetworkManager_AddPlayer {
        static void Postfix(NetworkMessage msg) {
            MPIPLogging.LogPlayerConnected(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "Listen")]
    class ServerPort
    {
        private static bool Prepare(){
            return GameMod.ServerPort.ReadPortArg();
        }

        private static void Prefix(ref int port)
        {
            GameMod.ServerPort.ApplyPortArg(ref port);
        }
    }

    [HarmonyPatch(typeof(Server), "InvokeDisconnectFlashOnClients")]
    internal class LogOnDisconnect
    {
        static void Prefix(Player disconnected_player)
        {
            ServerStatLog.RecordDisconnect(disconnected_player);
        }
    }

    [HarmonyPatch(typeof(Overload.Server), "ResolvePotentialNameCollision")]
    class MPValidatePlayerNames {
        public static bool Prefix(PlayerLobbyData pld) {
            return GameMod.MPValidatePlayerNames.ResolvePotentialNameCollision(pld);
        }
    }

    [HarmonyPatch(typeof(Overload.Server), "SendPlayersInLobbyToAllClients")]
    class MPBanPlayers_SendPlayersInLobbyToAllClients {
        private static void Prefix() {
            MPBanPlayers.HideBannedJoiningPlayer();
        }

        private static void Postfix() {
            MPBanPlayers.RestoreBannedJoiningPlayer();
        }
    }

    [HarmonyPatch(typeof(Server), "SendPlayersInLobbyToAllClients")]
    class ServerLobbyStatus
    {
        public static void Postfix()
        {
            GameMod.ServerLobbyStatus.SendToTracker();
        }
    }

    [HarmonyPatch(typeof(Server), "ProcessCachedControlsRemote")]
    public static class MPServerOptimization_ProcessCachedControlsRemote
    {
        public static bool Prefix(Player player)
        {
            return MPServerOptimization.ProcessCachedControlsRemote(player);
        }
    }

    [HarmonyPatch(typeof(Server), "AccelerateInputs")]
    public static class MP_ServerAccelerate
    {
        public static bool Prefix()
        {
            return MPServerOptimization.AccelerateInputs();
        }
    }

    [HarmonyPatch(typeof(Server), "OnConnect")]
    class MPDownloadLevelStatusOnConnect
    {
        private static void Postfix(NetworkMessage msg)
        {
            MPDownloadLevel.SendLastStatus(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "OnConnect")]
    class MPSpawnHealth_Server_OnConnect
    {
        static void Postfix(NetworkMessage msg)
        {
            MPSpawnHealth.OnConnect(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "OnConnect")]
    class MPTweaksServerOnConnect
    {
        static void Postfix(NetworkMessage msg)
        {
            MPTweaks.AfterOnConnect(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "OnDisconnect")]
    class MPAudioTaunts_Server_OnDisconnect
    {
        static void Prefix(NetworkMessage msg)
        {
            MPAudioTaunts.AServer.ServerOnDisconnectPrefix(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPAudioTaunts_Server_RegisterHandlers
    {
        static void Postfix()
        {
            MPAudioTaunts.AServer.ServerRegisterHandlersPostfix();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPInstareap_Server_RegisterHandlers
    {
        static void Postfix()
        {
            MPInstareap.ServerRegisterHandlersPostfix();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    internal class MPLoadouts_Server_RegisterHandlers
    {
        static void Postfix()
        {
            MPLoadouts.OnServerRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    public static class MPServerOptimization_RegisterHandlers
    {
        public static void Postfix()
        {
            MPServerOptimization.RegisterPhysicsHandler();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPSniperPacketsServerHandlers
    {
        static void Postfix()
        {
            MPSniperPackets.AfterServerRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPSpawnHealth_Server_RegisterHandlers
    {
        static void Postfix()
        {
            MPSpawnHealth.OnServerRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPTeams_Server_RegisterHandlers
    {
        static void Postfix()
        {
            global::GameMod.MPTeams_Server_RegisterHandlers.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Server), "RegisterHandlers")]
    class MPTweaksServerHandlers
    {
        static void Postfix()
        {
            MPTweaks.AfterServerRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Server), "OnDisconnect")]
    class MPInstareap_Server_OnDisconnect
    {
        static void Postfix(NetworkMessage msg)
        {
            MPInstareap.ServerOnDisconnectPostfix(msg);
        }
    }

    [HarmonyPatch(typeof(Server), "OnDisconnect")]
    class JIPDisconnectRemovePing
    {
        private static void Postfix(NetworkMessage msg)
        {
            MPJoinInProgress.AfterOnDisconnect(msg);
        }
    }

    // a disconnected client's entry would otherwise linger until the next match
    [HarmonyPatch(typeof(Server), "OnDisconnect")]
    class MPSpawnHealth_Server_OnDisconnect
    {
        static void Postfix(NetworkMessage msg)
        {
            MPSpawnHealth.SpawnHealthByConnectionId.Remove(msg.conn.connectionId);
        }
    }
}

namespace GameMod
{
    [HarmonyPatch]
    public static class OL_Server
    {
        [HarmonyReversePatch]
        [HarmonyPatch(typeof(Server), "QueueNewInputsForProcessingOnServer")]
        public static void QueueNewInputsForProcessingOnServer(Player player, PlayerInputMessage msg)
        {
            throw new NotImplementedException("QueueNewInputsForProcessingOnServer stub");
        }

        [HarmonyReversePatch]
        [HarmonyPatch(typeof(Server), "SendJustPressedOrJustReleasedMessage")]
        public static void SendJustPressedOrJustReleasedMessage(Player player, CCInput button)
        {
            throw new NotImplementedException("SendJustPressedOrJustReleasedMessage stub");
        }
    }
}
