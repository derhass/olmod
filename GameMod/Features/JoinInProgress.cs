using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;

namespace GameMod {
    class MPJoinInProgress
    {
        public const int NET_VERSION_JIP = 1;

        public static bool NetworkMatchEnabled = true;
        public static bool MenuManagerEnabled = true;
        public static bool SingleMatchEnable = false;

        public static List<NetworkInstanceId> PlayersReady = new List<NetworkInstanceId>();

        public static bool MatchHasStartedMod(bool m_match_has_started)
        {
            return m_match_has_started && (!NetworkMatchEnabled || (int)NetworkMatch.GetMatchState() >= (int)MatchState.POSTGAME);
        }

        private static FieldInfo _NetworkMatch_m_match_force_playlist_level_idx = typeof(NetworkMatch).GetField("m_match_force_playlist_level_idx", AccessTools.all);
        public static string NetworkMatchLevelName()
        {
            int m_match_force_playlist_level_idx = (int)_NetworkMatch_m_match_force_playlist_level_idx.GetValue(null);
            if (m_match_force_playlist_level_idx < 0 || m_match_force_playlist_level_idx >= GameManager.MultiplayerMission.NumLevels)
                return null;
            if (GameManager.MultiplayerMission.IsLevelAnAddon(m_match_force_playlist_level_idx))
                return GameManager.MultiplayerMission.GetAddOnLevelIdStringHash(m_match_force_playlist_level_idx);
            return GameManager.MultiplayerMission.GetLevelFileName(m_match_force_playlist_level_idx);
        }

        public static void SetReady(Player player, bool ready, bool serverPreReady = false)
        {
            // Keep track of who has been set ready so we're not wasting CPU cycles making someone visible who is already visible.  Especially needed with the JIP visibility workaround.
            if (ready)
            {
                if (PlayersReady.Contains(player.netId))
                {
                    return;
                }
                PlayersReady.Add(player.netId);
            }
            else
            {
                PlayersReady.Remove(player.netId);
            }

            player.c_player_ship.c_cockpit.gameObject.SetActive(ready);
            player.c_player_ship.c_mesh_collider.enabled = ready;
            player.c_player_ship.c_mesh_collider.gameObject.SetActive(ready);
            player.c_player_ship.c_level_collider.enabled = ready;
            player.c_player_ship.c_level_collider.gameObject.SetActive(ready);
            player.c_player_ship.gameObject.layer = ready ? 9 : 2;
            player.c_player_ship.enabled = ready;
            player.c_player_ship.gameObject.SetActive(ready);
            player.enabled = ready || serverPreReady;
            player.gameObject.SetActive(ready || serverPreReady);

            if (ready)
            {
                player.c_player_ship.RestoreLights();
                MPOpponentCockpits.SetOpponentCockpitVisibility(player,false);
            }
            else
            {
                player.c_player_ship.DeactivateLights();
            }
        }

        public static void DrawCreateOpenMatch(UIElement uie, ref Vector2 position)
        {
            if (!MenuManager.m_mp_lan_match)
                return;
            uie.SelectAndDrawItem(Loc.LS("CREATE OPEN MATCH"), position, 2, false);
            position.y += 62f;
            if (UIManager.m_menu_selection == 2)
            {
                UIElement.ToolTipActive = true;
                UIElement.ToolTipTitle = "CREATE OPEN MATCH";
                UIElement.ToolTipDescription = "CREATE MATCH AND ALLOW OTHERS TO JOIN AFTER STARTING";
            }
            else
                UIElement.ToolTipActive = false;
            uie.DrawMenuToolTip(position + Vector2.up * 40f);
        }

        private static void OnJIPJustJoinedMessage(NetworkMessage rawMsg)
        {
            if (Server.IsActive())
            {
                return;
            }

            var msg = rawMsg.ReadMessage<JIPJustJoinedMessage>();

            var player = Overload.NetworkManager.m_Players.Find(p => p.netId == msg.playerId);

            if (!player)
            {
                return;
            }

            MPJoinInProgress.SetReady(player, msg.ready);

            // Check if we should be using 1v1 scoring
            if (NetworkMatch.GetMode() == MatchMode.ANARCHY)
            {
                NetworkMatch.m_head_to_head = (NetworkMatch.m_players.Count(x => !x.Value.m_name.StartsWith("OBSERVER")) < 3);
            }
        }

        internal static void AfterRegisterHandlers()
        {
            if (Client.GetClient() == null)
                return;
            Client.GetClient().RegisterHandler(MessageTypes.MsgJIPJustJoined, OnJIPJustJoinedMessage);
        }

        internal static MethodBase HostActiveMatchInfoStartMatchmakerBackfillTarget()
        {
            return typeof(NetworkMatch).GetNestedType("HostActiveMatchInfo", AccessTools.all).GetMethod("StartMatchmakerBackfill");
        }

        internal static IEnumerable<CodeInstruction> TranspileHostActiveMatchInfoStartMatchmakerBackfill(IEnumerable<CodeInstruction> codes)
        {
            return Trans.FieldReadModifier("m_match_has_started", AccessTools.Method(typeof(MPJoinInProgress), "MatchHasStartedMod"), codes);
        }

        internal static MethodBase HostActiveMatchInfoDoTickTarget()
        {
            return typeof(NetworkMatch).GetNestedType("HostActiveMatchInfo", AccessTools.all).GetMethod("DoTick");
        }

        internal static IEnumerable<CodeInstruction> TranspileHostActiveMatchInfoDoTick(IEnumerable<CodeInstruction> codes)
        {
            return Trans.FieldReadModifier("m_match_has_started", AccessTools.Method(typeof(MPJoinInProgress), "MatchHasStartedMod"), codes);
        }

        internal static MethodBase HostActiveMatchInfoOnUpdateGameSessionTarget()
        {
            return typeof(NetworkMatch).GetNestedType("HostActiveMatchInfo", AccessTools.all).GetMethod("OnUpdateGameSession");
        }

        internal static IEnumerable<CodeInstruction> TranspileHostActiveMatchInfoOnUpdateGameSession(IEnumerable<CodeInstruction> codes)
        {
            return Trans.FieldReadModifier("m_match_has_started", AccessTools.Method(typeof(MPJoinInProgress), "MatchHasStartedMod"), codes);
        }

        internal static IEnumerable<CodeInstruction> TranspileNetSystemOnUpdateGameSession(IEnumerable<CodeInstruction> codes)
        {
            return Trans.FieldReadModifier("m_match_has_started", AccessTools.Method(typeof(MPJoinInProgress), "MatchHasStartedMod"), codes);
        }

        internal static IEnumerable<CodeInstruction> TranspileNetSystemNotifyPlayerConnected(IEnumerable<CodeInstruction> codes)
        {
            return Trans.FieldReadModifier("m_match_has_started", AccessTools.Method(typeof(MPJoinInProgress), "MatchHasStartedMod"), codes);
        }

        public static bool MaybeInLobby()
        {
            return MPJoinInProgress.NetworkMatchEnabled || NetworkMatch.InLobby();
        }

        internal static IEnumerable<CodeInstruction> TranspileAcceptNewConnection(IEnumerable<CodeInstruction> codes)
        {
            return Trans.ReplaceCall("InLobby", AccessTools.Method(typeof(MPJoinInProgress), "MaybeInLobby"), codes);
        }

        private static IEnumerator WaitForMPTweaks(int connectionId, int maxSeconds, int informAfter=-1)
        {
            int cnt = 0;
            while (!MPTweaks.ClientHasMod(connectionId) && cnt < maxSeconds * 10)  {
                cnt++;
                yield return new WaitForSecondsRealtime(0.1f);
                if (!NetworkMatch.m_players.ContainsKey(connectionId)) // disconnected?
                    yield break;
                if (cnt == informAfter * 10) {
                    // it's already unlikely to be a modded client.
                    LobbyChatMessage lmsg = new LobbyChatMessage(connectionId, "Server", MpTeam.TEAM0, "This server uses OLMod", false);
                    NetworkServer.SendToClient(connectionId, 75, lmsg);
                }
            }
        }

        private static IEnumerator InformClientAboutOlmod(int connectionId, bool customLevel, int delaySeconds)
        {
            if (!MPTweaks.ClientHasMod(connectionId)) {
                yield return GameManager.m_gm.StartCoroutine(WaitForMPTweaks(connectionId,3,1));
            }
            if (!NetworkMatch.m_players.ContainsKey(connectionId)) // disconnected?
                yield break;
            if (!MPTweaks.ClientHasMod(connectionId)) {
                // client does not have olmod
                LobbyChatMessage lmsg = null;
                if (customLevel) {
                    Debug.LogFormat("[JIP] client {0} does not seem to have olmod but the level is custom, warning it", connectionId);
                    lmsg = new LobbyChatMessage(connectionId, "Server", MpTeam.TEAM0, "Joining this match might be impossible without OLMod!", false);
                    NetworkServer.SendToClient(connectionId, 75, lmsg);
                } else {
                    lmsg = new LobbyChatMessage(connectionId, "Server", MpTeam.TEAM0, "Please install OLMod for enhanced multiplayer experience!", false);
                    NetworkServer.SendToClient(connectionId, 75, lmsg);
                }
                lmsg = new LobbyChatMessage(connectionId, "Server", MpTeam.TEAM0, "See olmod.overloadmaps.com for instructions...", false);
                NetworkServer.SendToClient(connectionId, 75, lmsg);
                if (delaySeconds > 0) {
                    yield return new WaitForSecondsRealtime((float)delaySeconds);
                }
            }
        }

        private static IEnumerator SendSceneLoad(int connectionId)
        {
            // wait until we've received the loadout
            while (!NetworkMatch.m_player_loadout_data.ContainsKey(connectionId))
            {
                if (!NetworkMatch.m_players.ContainsKey(connectionId)) // disconnected?
                    yield break;
                yield return null;
            }
            string level = MPJoinInProgress.NetworkMatchLevelName();
            bool customLevel = (level != null)? level.Contains(':') : false;
            if (customLevel && !MPTweaks.ClientHasMod(connectionId)) {
                // client seems not to have olmod, warn it
                yield return GameManager.m_gm.StartCoroutine(InformClientAboutOlmod(connectionId, customLevel, 8));
                if (!NetworkMatch.m_players.ContainsKey(connectionId)) // disconnected?
                    yield break;
            }

            StringMessage levelNameMsg = new StringMessage(level);
            NetworkServer.SendToClient(connectionId, CustomMsgType.SceneLoad, levelNameMsg);
            Debug.Log("[JIP] sending scene load " + levelNameMsg.value);

            if (NetworkMatch.GetMatchState() == MatchState.LOBBY_LOADING_SCENE)
                yield break;

            StringMessage sceneNameMsg = new StringMessage(GameplayManager.m_level_info.SceneName);
            NetworkServer.SendToClient(connectionId, CustomMsgType.SceneLoaded, sceneNameMsg);
            Debug.Log("[JIP] sending scene loaded " + sceneNameMsg.value);
        }

        internal static void AfterOnPlayerJoinLobbyMessage(NetworkMessage msg)
        {
            MatchState match_state = NetworkMatch.GetMatchState();
            if (match_state != MatchState.LOBBY && match_state != MatchState.LOBBY_LOAD_COUNTDOWN)
            {
                GameManager.m_gm.StartCoroutine(SendSceneLoad(msg.conn.connectionId));
            } else {
                string level = MPJoinInProgress.NetworkMatchLevelName();
                bool customLevel = (level != null)? level.Contains(':') : false;
                GameManager.m_gm.StartCoroutine(InformClientAboutOlmod(msg.conn.connectionId, customLevel, 0));
            }
        }

        private static void SendMatchState(int connectionId)
        {
            if (NetworkMatch.IsTeamMode(NetworkMatch.GetMode()))
                foreach (var team in MPTeams.ActiveTeams)
                    NetworkServer.SendToClient(connectionId, CustomMsgType.SetScoreForTeam, new ScoreForTeamMessage
                    {
                        team = (int)team,
                        score = NetworkMatch.m_team_scores[(int)team]
                    });
            //if (!MPTweaks.ClientHasMod(connectionId))
            //    return;

            // Process any disconnected scoreboard entries, add them to active pilot, and remove stale scoreboard objects
            foreach (var player in Overload.NetworkManager.m_Players)
            {
                // Add any previous records for pilot on join
                var playersSameName = Overload.NetworkManager.m_PlayersForScoreboard.Where(x => !String.IsNullOrEmpty(x.m_mp_name) && x.m_mp_name == player.m_mp_name).ToList();
                player.m_kills = playersSameName.Sum(x => x.m_kills);
                player.m_deaths = playersSameName.Sum(x => x.m_deaths);
                player.m_assists = playersSameName.Sum(x => x.m_assists);

                // Remove previously DC'd players of same name from server scoreboard list
                playersSameName.Where(x => x != player).ToList().ForEach(x => Overload.NetworkManager.m_PlayersForScoreboard.Remove(x));
            }

            var n = Overload.NetworkManager.m_Players.Count;
            var msg = new MatchStateMessage()
            {
                m_match_elapsed_seconds = NetworkMatch.m_match_elapsed_seconds,
                m_player_states = new PlayerMatchState[n]
            };
            int i = 0;
            foreach (var player in Overload.NetworkManager.m_Players)
                msg.m_player_states[i++] = new PlayerMatchState()
                {
                    m_net_id = player.netId,
                    m_kills = player.m_kills,
                    m_deaths = player.m_deaths,
                    m_assists = player.m_assists
                };
            NetworkServer.SendToClient(connectionId, MessageTypes.MsgSetMatchState, msg);

            // Check if we should be using 1v1 scoring
            if (NetworkMatch.GetMode() == MatchMode.ANARCHY)
            {
                NetworkMatch.m_head_to_head = (NetworkMatch.m_players.Count(x => !x.Value.m_name.StartsWith("OBSERVER")) < 3);
            }

            // Send disconnected pilot stats as separate message
            if (MPTweaks.ClientHasTweak(connectionId, "jip"))
            {
                var dcPlayers = Overload.NetworkManager.m_PlayersForScoreboard.Where(x => !Overload.NetworkManager.m_Players.Contains(x));
                var dcmsg = new DisconnectedPlayerMatchStateMessage()
                {
                    m_player_states = new DisconnectedPlayerMatchState[dcPlayers.Count()]
                };
                int j = 0;
                foreach (var player in dcPlayers)
                {
                    dcmsg.m_player_states[j++] = new DisconnectedPlayerMatchState()
                    {
                        m_net_id = NetworkInstanceId.Invalid,
                        m_kills = player.m_kills,
                        m_deaths = player.m_deaths,
                        m_assists = player.m_assists,
                        m_mp_name = player.m_mp_name,
                        m_mp_team = player.m_mp_team
                    };
                }
                NetworkServer.SendToClient(connectionId, MessageTypes.MsgSetDisconnectedMatchState, dcmsg);
            }

            // CTF Stats
            if (MPModPrivateData.MatchMode == ExtMatchMode.CTF)
            {
                NetworkServer.SendToClient(connectionId, MessageTypes.MsgCTFPlayerStats, new CTF.PlayerStatesMessage() { m_player_states = CTF.PlayerStats });
            }

            // Monsterball Stats
            if (MPModPrivateData.MatchMode == ExtMatchMode.MONSTERBALL)
            {
                NetworkServer.SendToClient(connectionId, MessageTypes.MsgMonsterballPlayerStats, new MonsterballAddon.PlayerStatesMessage() { m_player_states = MonsterballAddon.PlayerStats });
            }
        }

        private static float SendPreGame(int connectionId, float pregameWait)
        {
            if (NetworkMatch.m_players.TryGetValue(connectionId, out PlayerLobbyData pld) &&
                pld.m_name.StartsWith("OBSERVER"))
                pregameWait = 0;
            // restore lobby_id which got wiped out in Client.OnSetLoadout
            foreach (var idData in NetworkMatch.m_player_loadout_data)
                idData.Value.lobby_id = idData.Key;
            //Debug.Log("[JIP] SendLoadoutDataToClients: " + NetworkMatch.m_player_loadout_data.Join());
            IntegerMessage durationMsg = new IntegerMessage((int)(pregameWait * 1000));
            NetworkServer.SendToClient(connectionId, CustomMsgType.StartPregameCountdown, durationMsg);
            Debug.Log("[JIP] sending start pregame countdown");

            return pregameWait;
        }

        private static IEnumerator MatchStart(int connectionId)
        {
            var newPlayer = Server.FindPlayerByConnectionId(connectionId);
            MPBanEntry newPlayerEntry = new MPBanEntry(newPlayer);

            // prevent banned players from JIP into our match
            // there is already a delayed Disconnect going on, just
            // prevent this player from entering the JIP code
            if (MPBanPlayers.IsBanned(newPlayerEntry)) {
                yield break;
            }

            float pregameWait = 3f;

            if (!newPlayer.m_mp_name.StartsWith("OBSERVER"))
            {
                foreach (Player player in Overload.NetworkManager.m_Players)
                {
                    if (MPTweaks.ClientHasTweak(player.connectionToClient.connectionId, "jip"))
                    {
                        NetworkServer.SendToClient(player.connectionToClient.connectionId, MessageTypes.MsgJIPJustJoined, new JIPJustJoinedMessage { playerId = newPlayer.netId, ready = false });
                    }
                }
                MPJoinInProgress.SetReady(newPlayer, false, true); // special case: do not disable the player completely, as this would prevent this player to be sent to new clients joining before we finally switch to ready
            }

            pregameWait = SendPreGame(connectionId, pregameWait);
            yield return new WaitForSeconds(pregameWait);

            Server.SendLoadoutDataToClients();

            if (newPlayer.m_mp_name.StartsWith("OBSERVER"))
            {
                Debug.LogFormat("[JIP] enabling spectator for {0}", newPlayer.m_mp_name);
                newPlayer.Networkm_spectator = true;
                Debug.LogFormat("[JIP] enabled spectator for {0}", newPlayer.m_mp_name);

                yield return null; // make sure spectator change is received before sending MatchStart
            }
            else
            {
                foreach (Player player in Overload.NetworkManager.m_Players)
                {
                    if (MPTweaks.ClientHasTweak(player.connectionToClient.connectionId, "jip"))
                    {
                        NetworkServer.SendToClient(player.connectionToClient.connectionId, MessageTypes.MsgJIPJustJoined, new JIPJustJoinedMessage { playerId = newPlayer.netId, ready = true });
                    }
                }
                MPJoinInProgress.SetReady(newPlayer, true);
            }

            if (NetworkMatch.GetMatchState() != MatchState.PLAYING)
                yield break;

            IntegerMessage modeMsg = new IntegerMessage((int)NetworkMatch.GetMode());
            NetworkServer.SendToClient(connectionId, CustomMsgType.MatchStart, modeMsg);
            SendMatchState(connectionId);

            NetworkSpawnPlayer.Respawn(newPlayer.c_player_ship);
            MPTweaks.Send(connectionId);
            //if (!newPlayer.m_spectator && RearView.MPNetworkMatchEnabled)
            //    newPlayer.CallTargetAddHUDMessage(newPlayer.connectionToClient, "REARVIEW ENABLED", -1, true);
            CTF.SendJoinUpdate(newPlayer);
            Race.SendJoinUpdate(newPlayer);
            foreach (Player player in Overload.NetworkManager.m_Players)
            {
                if (player.connectionToClient.connectionId == connectionId)
                    continue;
                // Resend mode for existing player to move h2h -> anarchy
                NetworkServer.SendToClient(player.connectionToClient.connectionId, CustomMsgType.MatchStart, modeMsg);

                if (!newPlayer.m_spectator)
                    player.CallTargetAddHUDMessage(player.connectionToClient, String.Format(Loc.LS("{0} JOINED MATCH"), newPlayer.m_mp_name), -1, true);

                //Debug.Log("[JIP] spawning on new client net " + player.netId + " lobby " + player.connectionToClient.connectionId);
                NetworkServer.SendToClient(connectionId, CustomMsgType.Respawn, new RespawnMessage
                {
                    m_net_id = player.netId,
                    lobby_id = player.connectionToClient.connectionId,
                    m_pos = player.transform.position,
                    m_rotation = player.transform.rotation,
                    use_loadout1 = player.m_use_loadout1
                });
            }
            ServerStatLog.Connected(newPlayer.m_mp_name);
            MPBanPlayers.ApplyAllBans(); // make sure the newly connected player gets proper treatment if he is BANNED
        }

        internal static void AfterOnReadyForCountdownToServer(NetworkMessage msg)
        {
            Server.SendLoadoutDataToClients();

            int connectionId = msg.conn.connectionId;
            if (!MPTweaks.ClientHasMod(connectionId) && MPTweaks.MatchNeedsMod())
                return;

            if (NetworkMatch.GetMatchState() == MatchState.PLAYING)
            {
                GameManager.m_gm.StartCoroutine(MatchStart(connectionId));
            }
            else if (NetworkMatch.GetMatchState() == MatchState.PREGAME && NetworkMatch.m_pregame_countdown_active)
            {
                SendPreGame(connectionId, NetworkMatch.m_pregame_countdown_seconds_left);
            }
        }

        private static FieldInfo _ServerPing_m_pings_Field = typeof(ServerPing).GetField("m_pings", BindingFlags.NonPublic | BindingFlags.Static);

        internal static void AfterOnDisconnect(NetworkMessage msg)
        {
            var pings = _ServerPing_m_pings_Field.GetValue(null) as Dictionary<int, PingForConnection>;
            pings.Remove(msg.conn.connectionId);

            var dcPlayers = Overload.NetworkManager.m_PlayersForScoreboard.Where(x => !Overload.NetworkManager.m_Players.Contains(x));
            var dcmsg = new DisconnectedPlayerMatchStateMessage()
            {
                m_player_states = new DisconnectedPlayerMatchState[dcPlayers.Count()]
            };
            int j = 0;
            foreach (var player in dcPlayers)
            {
                dcmsg.m_player_states[j++] = new DisconnectedPlayerMatchState()
                {
                    m_net_id = NetworkInstanceId.Invalid,
                    m_kills = player.m_kills,
                    m_deaths = player.m_deaths,
                    m_assists = player.m_assists,
                    m_mp_name = player.m_mp_name,
                    m_mp_team = player.m_mp_team
                };
            }

            foreach (NetworkConnection cID in NetworkServer.connections)
            {
                if (cID != null && MPTweaks.ClientHasTweak(cID.connectionId, "jip"))
                {
                    //Debug.Log("CCF Sending disconnect msg to " + cID.connectionId);
                    NetworkServer.SendToClient(cID.connectionId, MessageTypes.MsgSetDisconnectedMatchState, dcmsg);
                }
            }
        }

        // Send min_num_players 1 instead of 2 for creating join-in-progress match. Depends on FindPrivateMatchGrouping patch in MPMaxPlayer
        public static void FinalizeRequest(MatchmakerPlayerRequest req)
        {
            if (MenuManager.m_mp_lan_match && (MPJoinInProgress.MenuManagerEnabled || MPJoinInProgress.SingleMatchEnable) &&
                NetworkMatch.m_match_req_password == "")
                req.PlayerAttributes["min_num_players"] = 1;
        }

        // only reset time if state actually changes (JIP resends match state as part of SendMatchState for h2h->anarchy update)
        internal static bool BeforeSetMatchState(MatchState state)
        {
            return state != NetworkMatch.m_match_state;
        }

        // Consolidate scores for multiple copies of pilot name client-side
        internal static void BeforeSortAnarchyPlayerList()
        {
            foreach (var player in Overload.NetworkManager.m_Players)
            {
                // Add any previous records for pilot on join
                var playersSameName = Overload.NetworkManager.m_PlayersForScoreboard.Where(x => !String.IsNullOrEmpty(x.m_mp_name) && x.m_mp_name == player.m_mp_name).ToList();

                if (playersSameName.Count > 1)
                {
                    player.m_kills = playersSameName.Sum(x => x.m_kills);
                    player.m_deaths = playersSameName.Sum(x => x.m_deaths);
                    player.m_assists = playersSameName.Sum(x => x.m_assists);

                    // Remove previously DC'd players from server scoreboard list
                    playersSameName.Where(x => x != player).ToList().ForEach(x => Overload.NetworkManager.m_PlayersForScoreboard.Remove(x));
                }
            }
        }

        internal static void AfterTargetCreateDisconnectFlash(PlayerShip __instance)
        {
            if (NetworkMatch.InGameplay())
            {
                __instance.gameObject.SetActive(false);
                RUtility.DestroyGameObjectDelayed(__instance.gameObject, true, 0);
            }
        }

        // JIP resends CustomMsgType.MatchStart to existing players so they recompute
        // head-to-head when the 3rd player arrives (Client.OnMatchStart -> SetMode).
        // But OnMatchStart also calls ClearMpOverlays, which wipes overlay element 1 -
        // the MP_DEATH_OVERLAY a dead player is looking at. Route that one call through
        // a guard so a player who is dead/dying mid-match keeps their death HUD; at a
        // genuine match start nobody is dead, so clearing still runs as before.
        static void ClearMpOverlaysUnlessDead()
        {
            var ship = GameManager.m_local_player?.c_player_ship;
            if (ship != null && ((bool)ship.m_dead || (bool)ship.m_dying))
                return;
            Client.ClearMpOverlays();
        }

        internal static IEnumerable<CodeInstruction> TranspileOnMatchStart(IEnumerable<CodeInstruction> codes)
        {
            return Trans.ReplaceCall("ClearMpOverlays",
                AccessTools.Method(typeof(MPJoinInProgress), "ClearMpOverlaysUnlessDead"), codes);
        }
    }

    public class JIPJustJoinedMessage : MessageBase
    {
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write((byte)MPJoinInProgress.NET_VERSION_JIP);
            writer.Write(playerId);
            writer.Write(ready);
        }

        public override void Deserialize(NetworkReader reader)
        {
            var version = reader.ReadByte();
            playerId = reader.ReadNetworkId();
            ready = reader.ReadBoolean();
        }

        public NetworkInstanceId playerId;
        public bool ready;
    }

    class Trans
    {
        public static IEnumerable<CodeInstruction> FieldReadModifier(string fieldName, MethodInfo method, IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                yield return code;
                if (code.opcode == OpCodes.Ldfld && ((FieldInfo)code.operand).Name == fieldName)
                    yield return new CodeInstruction(OpCodes.Call, method);
            }
        }

        public static IEnumerable<CodeInstruction> ReplaceCall(string origMethodName, MethodInfo newMethodInfo, IEnumerable<CodeInstruction> codes)
        {
            foreach (var code in codes)
            {
                if (code.opcode == OpCodes.Call && ((MethodInfo)code.operand).Name == origMethodName)
                    code.operand = newMethodInfo;
                yield return code;
            }
        }
    }

    public class PlayerMatchState
    {
        public NetworkInstanceId m_net_id;
        public int m_kills;
        public int m_deaths;
        public int m_assists;
    }

    public class DisconnectedPlayerMatchState : PlayerMatchState
    {
        public string m_mp_name;
        public MpTeam m_mp_team;
    }

    public class MatchStateMessage : MessageBase
    {
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write((byte)0); // version
            writer.Write(m_match_elapsed_seconds);
            writer.WritePackedUInt32((uint)m_player_states.Length);
            foreach (var pl_state in m_player_states)
            {
                writer.Write(pl_state.m_net_id);
                writer.WritePackedUInt32((uint)pl_state.m_kills);
                writer.WritePackedUInt32((uint)pl_state.m_deaths);
                writer.WritePackedUInt32((uint)pl_state.m_assists);
            }
        }
        public override void Deserialize(NetworkReader reader)
        {
            var version = reader.ReadByte();
            m_match_elapsed_seconds = reader.ReadSingle();
            var n = reader.ReadPackedUInt32();
            m_player_states = new PlayerMatchState[n];
            for (int i = 0; i < n; i++)
                m_player_states[i] = new PlayerMatchState()
                {
                    m_net_id = reader.ReadNetworkId(),
                    m_kills = (int)reader.ReadPackedUInt32(),
                    m_deaths = (int)reader.ReadPackedUInt32(),
                    m_assists = (int)reader.ReadPackedUInt32()
                };
        }
        public float m_match_elapsed_seconds;
        public PlayerMatchState[] m_player_states;
    }

    public class DisconnectedPlayerMatchStateMessage : MessageBase
    {
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write((byte)0); // version
            writer.WritePackedUInt32((uint)m_player_states.Length);
            foreach (var pl_state in m_player_states)
            {
                writer.Write(pl_state.m_net_id);
                writer.WritePackedUInt32((uint)pl_state.m_kills);
                writer.WritePackedUInt32((uint)pl_state.m_deaths);
                writer.WritePackedUInt32((uint)pl_state.m_assists);
                writer.Write(pl_state.m_mp_name);
                writer.WritePackedUInt32((uint)pl_state.m_mp_team);
            }
        }
        public override void Deserialize(NetworkReader reader)
        {
            var version = reader.ReadByte();
            var n = reader.ReadPackedUInt32();
            m_player_states = new DisconnectedPlayerMatchState[n];
            for (int i = 0; i < n; i++)
                m_player_states[i] = new DisconnectedPlayerMatchState()
                {
                    m_net_id = reader.ReadNetworkId(),
                    m_kills = (int)reader.ReadPackedUInt32(),
                    m_deaths = (int)reader.ReadPackedUInt32(),
                    m_assists = (int)reader.ReadPackedUInt32(),
                    m_mp_name = reader.ReadString(),
                    m_mp_team = (MpTeam)reader.ReadPackedUInt32()
                };
        }
        public DisconnectedPlayerMatchState[] m_player_states;
    }

    class JIPClientHandlers
    {
        private static void OnSetMatchStateMsg(NetworkMessage msg)
        {
            var msmsg = msg.ReadMessage<MatchStateMessage>();
            NetworkMatch.m_match_elapsed_seconds = msmsg.m_match_elapsed_seconds;
            foreach (var pl_state in msmsg.m_player_states)
            {
                GameObject gameObject = ClientScene.FindLocalObject(pl_state.m_net_id);
                if (gameObject == null)
                    continue;
                var player = gameObject.GetComponent<Player>();
                player.m_kills = pl_state.m_kills;
                player.m_deaths = pl_state.m_deaths;
                player.m_assists = pl_state.m_assists;
            }
            NetworkMatch.SortAnarchyPlayerList();
        }

        private static void OnSetDisconnectedPlayerMatchStateMsg(NetworkMessage msg)
        {
            var msmsg = msg.ReadMessage<DisconnectedPlayerMatchStateMessage>();
            foreach (var pl_state in msmsg.m_player_states)
            {
                GameObject gameObject = ClientScene.FindLocalObject(pl_state.m_net_id);
                if (gameObject == null)
                {
                    // Disconnected players need instantiated client side to get added to scoreboard as proper Players
                    gameObject = UnityEngine.Object.Instantiate<GameObject>(NetworkSpawnPlayer.m_player_prefab);
                    var p = gameObject.GetComponent<Player>();
                    p.m_kills = pl_state.m_kills;
                    p.m_deaths = pl_state.m_deaths;
                    p.m_assists = pl_state.m_assists;
                    p.m_mp_name = pl_state.m_mp_name;
                    p.m_mp_team = pl_state.m_mp_team;
                    p.gameObject.SetActive(false);
                    Overload.NetworkManager.m_PlayersForScoreboard.Add(p);

                    // remove the original pilots and any straggler disconnected pilots by that name
                    Overload.NetworkManager.m_PlayersForScoreboard.Where(x => x != p && x.m_mp_name == pl_state.m_mp_name).ToList().ForEach(x => Overload.NetworkManager.m_PlayersForScoreboard.Remove(x));
                    continue;
                }
                var player = gameObject.GetComponent<Player>();
                player.m_kills = pl_state.m_kills;
                player.m_deaths = pl_state.m_deaths;
                player.m_assists = pl_state.m_assists;
            }
            NetworkMatch.SortAnarchyPlayerList();
        }

        private static void OnAddMpStatus(NetworkMessage msg)
        {
            MenuManager.AddMpStatus(msg.ReadMessage<StringMessage>().value);
        }

        public static void SendAddMpStatus(string status)
        {
            var msg = new StringMessage(status);
            foreach (var conn in NetworkServer.connections)
                if (conn != null && MPTweaks.ClientHasMod(conn.connectionId)) // do not send unsupported message to stock game
                    conn.Send(MessageTypes.MsgAddMpStatus, msg);
        }

        internal static void AfterRegisterHandlers()
        {
            if (Client.GetClient() == null)
                return;
            Client.GetClient().RegisterHandler(MessageTypes.MsgSetMatchState, OnSetMatchStateMsg);
            Client.GetClient().RegisterHandler(MessageTypes.MsgAddMpStatus, OnAddMpStatus);
            Client.GetClient().RegisterHandler(MessageTypes.MsgSetDisconnectedMatchState, OnSetDisconnectedPlayerMatchStateMsg);
        }
    }
}
