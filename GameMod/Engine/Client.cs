using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection;
using System.Text;
using System;
using GameMod.Replay;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;
using Overload;
using UnityEngine.Networking.NetworkSystem;
using UnityEngine.Networking;
using UnityEngine;

namespace GameMod.Hooks
{
    [HarmonyPatch(typeof(Client), "SendPlayerLoadoutToServer")]
    internal class MPLoadouts_Client_SendPlayerLoadoutToServer
    {
        static void Postfix()
        {
            MPLoadouts.SendPlayerLoadoutToServer();
        }
    }

    [HarmonyPatch(typeof(Client), "OnRespawnMsg")]
    internal class MPLoadouts_Client_OnRespawnMsg
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPLoadouts.TranspileOnRespawnMsg(codes);
        }
    }

    [HarmonyPatch(typeof(Client), "ReconcileServerPlayerState")]
    class MPObserverReconcile
    {
        static bool Prefix()
        {
            return MPObserver.OnReconcileServerPlayerState();
        }
    }

    [HarmonyPatch(typeof(Client), "SendPlayerLoadoutToServer")]
    class MPSpawnHealth_Client_SendPlayerLoadoutToServer
    {
        static void Postfix()
        {
            MPSpawnHealth.SendLocalSpawnHealthPreferenceToServer();
        }
    }

    [HarmonyPatch(typeof(Client), "InterpolateRemotePlayers")]
    class MPClientExtrapolation_ClientUpdate
    {
        static bool Prefix()
        {
            return MPClientExtrapolation.BeforeInterpolateRemotePlayers();
        }
    }

    [HarmonyPatch(typeof(Client), "FixedUpdate")]
    class MPClientExtrapolation_ClientFixedUpdate
    {
        static bool Prefix()
        {
            return MPClientExtrapolation.BeforeFixedUpdate();
        }
    }

    [HarmonyPatch(typeof(Client), "Connect")]
    class MPClientExtrapolation_Connect
    {
        private static void Postfix()
        {
            MPClientExtrapolation.AfterConnect();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class MPJoinInProgress_Client_OnMatchStart
    {
        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> codes)
        {
            return MPJoinInProgress.TranspileOnMatchStart(codes);
        }
    }

    [HarmonyPatch(typeof(Client), "OnPlayerSnapshotToClient")]
    public class MPNoPositionCompression_OnPlayerSnapshotToClient
    {
        public static bool Prefix(NetworkMessage msg)
        {
            return MPNoPositionCompression.BeforeOnPlayerSnapshotToClient(msg);
        }
    }

    [HarmonyPatch(typeof(Client), "FixedUpdate")]
    class MPPacketStatus_Client_Update
    {
        static void Postfix()
        {
            MPPacketStatus.AfterFixedUpdate();
        }
    }

    [HarmonyPatch(typeof(Client), "Connect")]
    class MPShipPredictionAdaptive_Client_Connect
    {
        static void Postfix()
        {
            MPShipPredictionAdaptive.AfterConnect();
        }
    }

    [HarmonyPatch(typeof(Client), "ReconcileServerPlayerState")]
    class MPSkipClientResimIfNotNecessary_ReconcileServerPlayerState
    {
        private static bool Prefix(Player player, PlayerState[] ___m_player_state_history)
        {
            return MPSkipClientResimulation.BeforeReconcileServerPlayerState(player, ___m_player_state_history);
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class CTFClientHandlers
    {
        static void Postfix()
        {
            CTF.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class CTF_Client_RegisterHandlers
    {
        static void Postfix()
        {
            CTF.AfterClientRegisterHandlersForStats();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MatchModeRace_Client_RegisterHandlers
    {
        static void Postfix()
        {
            Race.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class Monsterball_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MonsterballAddon.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")] // m_local_player.netId will return 0 or an old netid if this gets called earlier than OnMatchStart
    class JoystickRotationFix_SendPlayerLoadoutToServer
    {
        private static void Postfix()
        {
            JoystickRotationFix.SendTurnRampModeToServer();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class CTF_Client_OnMatchStart
    {
        static void Postfix()
        {
            CTF.AfterClientOnMatchStart();
        }
    }

    // Remove Players who are strictly observers from scoreboard
    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class MatchModeRace_Client_OnMatchStart
    {
        static void Postfix()
        {
            Race.AfterClientOnMatchStart();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class Monsterball_Client_OnMatchStart
    {
        static void Postfix()
        {
            MonsterballAddon.AfterClientOnMatchStart();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class MPObserverModifyLevel
    {
        static void Postfix()
        {
            MPObserver.OnMatchStart();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class MPSpawnExtension_Client_OnMatchStart
    {
        static void Postfix()
        {
            MPSpawnExtension.OnMatchStart();
        }
    }

    [HarmonyPatch(typeof(Client), "Disconnect")]
    class JoystickRotationFix_Client_Disconnect
    {
        private static void Postfix()
        {
            JoystickRotationFix.ResetServerSupport();
        }
    }

    [HarmonyPatch(typeof(Client), "Disconnect")]
    class Client_Disconnect
    {
        static void Postfix()
        {
            MPBoostFire.ResetAfterMatch();
        }
    }

    [HarmonyPatch(typeof(Client), "Init")]
    public static class MPServerOptimization_ClientInit
    {
        public static void Postfix(PlayerState[] ___m_player_state_history)
        {
            MPServerOptimization.StorePlayerStateHistory(___m_player_state_history);
        }
    }

    [HarmonyPatch(typeof(Client), "OnLobbyStatusToClient")]
    class MPSetupClientLobbyStatus
    {
        static void Postfix()
        {
            MPDownloadLevel.CheckLobbyLevel();
        }
    }

    [HarmonyPatch(typeof(Client), "OnAcceptedToLobby")]
    class MPAudioTaunts_Client_OnAcceptedToLobby
    {
        static void Postfix()
        {
            MPAudioTaunts.AClient.ClientOnAcceptedToLobbyPostfix();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPAudioTaunts_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPAudioTaunts.AClient.ClientRegisterHandlersPostfix();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class CreeperSyncRegister
    {
        static void Postfix(NetworkClient ___m_network_client)
        {
            MPCreeperSync.AfterRegisterHandlers(___m_network_client);
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPDeathReview_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPDeathReview.OnRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPDestructibleMissiles_Client_RegisterHandlers
    {
        static void Postfix(UnityEngine.Networking.NetworkClient ___m_network_client)
        {
            MPDestructibleMissiles.OnRegisterHandlers(___m_network_client);
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    public static class MPFirePacketEnhancement_Client_RegisterHandlers
    {
        public static void Postfix()
        {
            MPEnhancedFirePacket.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "OnRespawnMsg")]
    class MPAutoSelection_Client_OnRespawnMessage
    {
        public static void Postfix(NetworkMessage msg)
        {
            MPAutoSelection.ClientOnRespawnMessagePostfix(msg);
        }
    }

    [HarmonyPatch(typeof(Client), "OnRespawnMsg")]
    class MPSpawnHealth_Client_OnRespawnMsg
    {
        static void Postfix(NetworkMessage msg)
        {
            MPSpawnHealth.OnRespawnMsg(msg);
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPInstareap_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPInstareap.ClientRegisterHandlersPostfix();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPJoinInProgressClientHandlers
    {
        static void Postfix()
        {
            MPJoinInProgress.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class JIPClientHandlers
    {
        static void Postfix()
        {
            global::GameMod.JIPClientHandlers.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    internal class MPLoadouts_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPLoadouts.OnClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPModPrivateData_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPModPrivateData.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    public class MPNoPositionCompression_RegisterHandlers
    {
        private static void Postfix()
        {
            MPNoPositionCompression.AfterRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPSniperPacketsClientHandlers
    {
        static void Postfix()
        {
            MPSniperPackets.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPSpawnHealth_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPSpawnHealth.OnRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    public class MPTeams_Client_RegisterHandlers
    {
        static void Postfix()
        {
            MPTeams.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "RegisterHandlers")]
    class MPTweaksClientHandlers
    {
        static void Postfix()
        {
            MPTweaks.AfterClientRegisterHandlers();
        }
    }

    [HarmonyPatch(typeof(Client), "OnMatchStart")]
    class Recorder_OnMatchStart
    {
        static void Postfix()
        {
            Recorder.OnMatchStartPostfix();
        }
    }

    [HarmonyPatch(typeof(Client), "Disconnect")]
    class Recorder_Disconnect
    {
        static void Prefix()
        {
            Recorder.DisconnectPrefix();
        }
    }
}

namespace GameMod
{
    [HarmonyPatch]
    public static class OL_Client
    {
        [HarmonyReversePatch]
        [HarmonyPatch(typeof(Client), "GetPlayerFromNetId")]
        public static Player GetPlayerFromNetId(NetworkInstanceId net_id)
        {
            throw new NotImplementedException("GetPlayerFromNetId stub");
        }
    }
}
