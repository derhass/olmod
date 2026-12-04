using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection.Emit;
using GameMod.VersionHandling;
using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;

namespace GameMod {
    class MPTweaks
    {
        public const int NET_VERSION = 1;

        public class ClientInfo
        {
            public Dictionary<string, string> Capabilities = new Dictionary<string, string>();
            public HashSet<string> SupportsTweaks = new HashSet<string>();
            public int NetVersion;
        }

        private static readonly Dictionary<string, string> oldSettings = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> settings = new Dictionary<string, string>();
        public static readonly Dictionary<int, ClientInfo> ClientInfos = new Dictionary<int, ClientInfo>();
        public static bool IncompatibleMatchReported;

        public static bool ClientHasMod(int connectionId)
        {
            return ClientInfos.TryGetValue(connectionId, out var clientInfo) &&
                clientInfo.Capabilities.ContainsKey("ModVersion");
        }

        public static bool ClientHasNetVersion(int connectionId, int netVersion)
        {
            return ClientInfos.TryGetValue(connectionId, out var clientInfo) &&
                clientInfo.NetVersion >= netVersion;
        }

        public static bool ClientHasTweak(int connectionId, string tweak)
        {
            return ClientInfos.TryGetValue(connectionId, out var clientInfo) &&
                clientInfo.SupportsTweaks.Contains(tweak);
        }

        public static void Set(Dictionary<string, string> newSettings)
        {
            settings.Clear();
            foreach (var x in newSettings)
                settings.Add(x.Key, x.Value);
            Debug.Log("[Tweaks] Set " + (Overload.NetworkManager.IsServer() ? "server" : "conn " + NetworkMatch.m_my_lobby_id) + " new " + newSettings.Join() + " settings " + settings.Join()); // CCF - sometimes, these values are blanking. Don't know why. This needs to be investigated and fixed.
            if (NetworkMatch.GetMatchState() == MatchState.PLAYING)
                Apply();
        }

        public static void Reset()
        {
            Debug.Log("[Tweaks] Reset"); // CCF
            settings.Clear();
        }

        public static void InitMatch()
        {
            IncompatibleMatchReported = false;
            Reset();
            ClientInfos.Clear();
        }

        public static string ApplySetting(string key, string value)
        {
            string[] keyParts = key.Split('.');
            if (key == "ctf.returntimer" && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float valFloat))
            {
                var oldValue = CTF.ReturnTimeAmount.ToStringInvariantCulture();
                CTF.ReturnTimeAmount = valFloat;
                CTF.ShowReturnTimer = true;
                return oldValue;
            }
            if (key == "item.pickupcheck" && bool.TryParse(value, out bool valBool))
            {
                MPPickupCheck.PickupCheck = valBool;
                return Boolean.TrueString;
            }
            if (key == "nocompress.reliable_timestamps" && bool.TryParse(value, out bool valTimestamps))
            {
                //Debug.LogFormat("[Tweaks] server sends reliable timestamps: {0}",(valTimestamps)?1:0);
                var oldValue = (MPNoPositionCompression.NewSnapshotVersion == MPNoPositionCompression.SnapshotVersion.VELOCITY_TIMESTAMP)?Boolean.TrueString:Boolean.FalseString;
                MPNoPositionCompression.NewSnapshotVersion = (valTimestamps)?MPNoPositionCompression.SnapshotVersion.VELOCITY_TIMESTAMP:MPNoPositionCompression.SnapshotVersion.VELOCITY;
                return oldValue;
            }
            return null;
        }

        public static void Apply()
        {
            if (oldSettings.Any())
                Debug.Log("[Tweaks] Apply " + (Overload.NetworkManager.IsServer() ? "server" : "conn " + NetworkMatch.m_my_lobby_id) + " restoring to " + oldSettings.Join());
            foreach (var x in oldSettings)
                ApplySetting(x.Key, x.Value);
            oldSettings.Clear();
            foreach (var x in settings)
                oldSettings[x.Key] = ApplySetting(x.Key, x.Value);
            Debug.Log("[Tweaks] Apply " + (Overload.NetworkManager.IsServer() ? "server" : "conn " + NetworkMatch.m_my_lobby_id) + " settings " + settings.Join() + " oldsettings " + oldSettings.Join());
        }
 
        public static void Send(int conn_id = -1)
        {
            //Debug.Log("[Tweaks] Send to " + conn_id + " settings " + settings.Join());
            var msg = new TweaksMessage { m_settings = settings };
            if (conn_id == -1)
            {
                foreach (var conn in NetworkServer.connections)
                    if (conn != null && ClientHasMod(conn.connectionId))
                        conn.Send(MessageTypes.MsgMPTweaksSet, msg);
            }
            else if (ClientHasMod(conn_id))
               NetworkServer.SendToClient(conn_id, MessageTypes.MsgMPTweaksSet, msg);
        }

        public static ClientInfo ClientCapabilitiesSet(int connectionId, Dictionary<string, string> capabilities)
        {
            int netVersion = 0;
            if (capabilities.TryGetValue("NetVersion", out string clientNetVersionStr) &&
                int.TryParse(clientNetVersionStr, out int clientNetVersion))
                netVersion = clientNetVersion;
            var clientInfo = ClientInfos[connectionId] = new ClientInfo { Capabilities = capabilities, NetVersion = netVersion };
            if (capabilities.TryGetValue("SupportsTweaks", out string supportsTweaks))
                foreach (var tweak in supportsTweaks.Split(','))
                    clientInfo.SupportsTweaks.Add(tweak);
            return clientInfo;
        }

        public static void ClientCapabilitiesRemove(int connectionId)
        {
            ClientInfos.Remove(connectionId);
        }

        public static bool MatchNeedsMod()
        {
            return (int)NetworkMatch.GetMode() > (int)MatchMode.TEAM_ANARCHY ||
                (NetworkMatch.IsTeamMode(NetworkMatch.GetMode()) && MPTeams.NetworkMatchTeamCount > 2);
        }

        internal static void AfterInitBeforeEachMatch()
        {
            MPTweaks.InitMatch();
        }

        // send tweaks after mp scene load, needed to make ReadMultiplayerModeFile work for pickupcheck
        // was: NetworkMatch.NetSystemNotifyMatchStart, after start of lobby countdown
        internal static void AfterLoadScene()
        {
            if (MPDownloadLevel.DownloadBusy || MPSpawnExtension.DownloadBusy || !GameplayManager.IsDedicatedServer())
                return;
            Debug.Log("[Tweaks] LoadScene");
            RobotManager.ReadMultiplayerModeFile();
            Debug.Log("[Tweaks] loaded mode file");
            var tweaks = new Dictionary<string, string>() { };
            if (NetworkMatch.GetMode() == CTF.MatchModeCTF)
                tweaks.Add("ctf.returntimer", CTF.ReturnTimeAmountDefault.ToStringInvariantCulture());
            if (!MPCustomModeFile.PickupCheck)
                tweaks.Add("item.pickupcheck", Boolean.FalseString);
            tweaks.Add("nocompress.reliable_timestamps", Boolean.TrueString);
            if (tweaks.Any())
            {
                Debug.LogFormat("[Tweaks] sending tweaks {0}", tweaks.Join());
                MPTweaks.Set(tweaks);
                MPTweaks.Send();
            }
        }

        internal static void AfterStartLevel()
        {
            //Debug.Log("MPTweaksStartLevel");
            if (!GameplayManager.IsMultiplayerActive)
                MPTweaks.Reset();
            MPTweaks.Apply();
        }

        private static void OnMPTweaksSet(NetworkMessage rawMsg)
        {
            var msg = rawMsg.ReadMessage<TweaksMessage>();
            MPTweaks.Set(msg.m_settings);
        }

        internal static void AfterClientRegisterHandlers()
        {
            if (Client.GetClient() == null)
                return;
            Client.GetClient().RegisterHandler(MessageTypes.MsgMPTweaksSet, OnMPTweaksSet);
        }

        private static void OnClientCapabilities(NetworkMessage rawMsg)
        {
            var msg = rawMsg.ReadMessage<TweaksMessage>();
            Debug.LogFormat("[Tweaks] received client capabilities {0}: {1}", rawMsg.conn.connectionId, msg.m_settings.Join());
            MPTweaks.ClientCapabilitiesSet(rawMsg.conn.connectionId, msg.m_settings);
        }

        internal static void AfterServerRegisterHandlers()
        {
            NetworkServer.RegisterHandler(MessageTypes.MsgClientCapabilities, OnClientCapabilities);
        }

        // clear client capabilities on connect in case connection is reused
        internal static void AfterOnConnect(NetworkMessage msg)
        {
            MPTweaks.ClientCapabilitiesRemove(msg.conn.connectionId);
        }

        // send client capabilities for compatible server
        internal static void BeforeOnAcceptedToLobby(AcceptedToLobbyMessage accept_msg)
        {
            if (Client.GetClient() == null)
            {
                Debug.Log("[Tweaks] OnAcceptedToLobby: no client?");
                return;
            }
            var server = accept_msg.m_server_location;
            if (!server.StartsWith("OLMOD ") ||
                server == "OLMOD 0.2.6") // other server / server too old
            {
                Debug.LogFormat("[Tweaks] unsupported server {0}", server);
                return;
            }
            Debug.Log("[Tweaks] sending client capabilites");
            var caps = new Dictionary<string, string>();
            caps.Add("ModVersion", OlmodVersion.FullVersionString);
            caps.Add("Modded", Core.GameMod.Modded ? "1" : "0");
            caps.Add("ModsLoaded", Core.GameMod.ModsLoaded);
            caps.Add("SupportsTweaks", "changeteam,deathreview,sniper,jip,nocompress_0_3_6,customloadouts,damagenumbers,ctfjoin,efirepacket,incompleteloadouts,cphysics,spawnhealth,destructiblemissiles,instareap,instareapsetting" + (MPAudioTaunts.AClient.active ? ",audiotaunts":""));
            caps.Add("ModPrivateData", "1");
            caps.Add("ClassicWeaponSpawns", "1");
            caps.Add("NetVersion", MPTweaks.NET_VERSION.ToString());
            Client.GetClient().Send(MessageTypes.MsgClientCapabilities, new TweaksMessage { m_settings = caps } );
        }

        // no capabilities seen when OnLoadoutDataMessage arrives? -> old client
        private static IEnumerator DisconnectCoroutine(int connectionId)
        {
            yield return new WaitForSecondsRealtime(5);
            var conn = NetworkServer.connections[connectionId];
            if (conn != null)
                conn.Disconnect();
        }

        private static bool ClientModifiersValid(int connectionId)
        {
            var conn = NetworkServer.connections[connectionId];
            if (conn != null)
            {
                var player = NetworkMatch.m_player_loadout_data[conn.connectionId];
                if (player != null)
                {
                    return MPModifiers.PlayerModifiersValid(player.m_mp_modifier1, player.m_mp_modifier2);
                }
            }

            return false;
        }

        internal static void AfterOnLoadoutDataMessage(NetworkMessage msg)
        {
            var connId = msg.conn.connectionId;
            if (connId == 0) // ignore local connection
                return;
            if (!MPTweaks.ClientInfos.TryGetValue(connId, out var clientInfo)) {
                clientInfo = MPTweaks.ClientCapabilitiesSet(connId, new Dictionary<string, string>());
            }
            Debug.Log("[Tweaks] conn " + connId + " OnLoadoutDataMessage clientInfo is now " + clientInfo.Capabilities.Join());
            if (!MPTweaks.ClientHasMod(connId) && MPTweaks.MatchNeedsMod()) {
                //LobbyChatMessage chatMsg = new LobbyChatMessage(connId, "SERVER", MpTeam.ANARCHY, "You need OLMOD to join this match", false);
                //NetworkServer.SendToClient(connId, CustomMsgType.LobbyChatToClient, chatMsg);
                NetworkServer.SendToClient(connId, 86, new StringMessage("This match requires OLMod to play."));
                GameManager.m_gm.StartCoroutine(DisconnectCoroutine(connId));
            }
            if ((NetworkMatch.GetMatchState() != MatchState.LOBBY && NetworkMatch.GetMatchState() != MatchState.LOBBY_LOAD_COUNTDOWN) && !ClientModifiersValid(connId)) {
                NetworkServer.SendToClient(connId, 86, new StringMessage("This match has disabled modifiers.  Please disable these modifiers and try again: " + MPModifiers.GetDisabledModifiers()));
                GameManager.m_gm.StartCoroutine(DisconnectCoroutine(connId));
            }
            if (!clientInfo.Capabilities.ContainsKey("ClassicWeaponSpawns") && (MPClassic.matchEnabled || MPModPrivateData.ClassicSpawnsEnabled)) {
                NetworkServer.SendToClient(connId, 86, new StringMessage("This match has classic weapon spawns and requires OLMod 0.3.6 or greater."));
                GameManager.m_gm.StartCoroutine(DisconnectCoroutine(connId));
            }
            // an instareap match is unplayable for a client without the setting: its normal fire
            // path would stay live and the relayed massdriver packets are unknown messages to it.
            // "instareap" alone is a client that knows only the old match mode 5.
            if (MPInstareap.Enabled && !MPTweaks.ClientHasTweak(connId, "instareapsetting")) {
                NetworkServer.SendToClient(connId, 86, new StringMessage("This match runs INSTAREAP and requires a newer Pyro version."));
                GameManager.m_gm.StartCoroutine(DisconnectCoroutine(connId));
            }
            if (clientInfo.Capabilities.ContainsKey("ModPrivateData")) {
                MPModPrivateDataTransfer.SendTo(connId);
            }
        }

        /// <summary>
        /// Doubles the time allotted to wait for a client to start the match.
        /// </summary>
        internal static IEnumerable<CodeInstruction> TranspileCanLaunchCountdown(IEnumerable<CodeInstruction> codes) {
            foreach (var code in codes) {
                if (code.opcode == OpCodes.Ldc_R4) {
                    code.operand = 60f;
                }
                yield return code;
            }
        }
    }

    public class TweaksMessage : MessageBase
    {
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write((byte)0); // version
            writer.WritePackedUInt32((uint)m_settings.Count);
            foreach (var x in m_settings)
            {
                writer.Write(x.Key);
                writer.Write(x.Value);
            }
        }
        public override void Deserialize(NetworkReader reader)
        {
            var version = reader.ReadByte();
            int count = (int)reader.ReadPackedUInt32();
            if (m_settings == null)
                m_settings = new Dictionary<string, string>();
            m_settings.Clear();
            for (int i = 0; i < count; i++) {
                string key = reader.ReadString();
                string value = reader.ReadString();
                m_settings[key] = value;
            }
        }
        public Dictionary<string, string> m_settings;
    }
}
