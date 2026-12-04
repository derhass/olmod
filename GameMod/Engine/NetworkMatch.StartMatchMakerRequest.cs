using System;
using System.Collections.Generic;
using System.Reflection;
using GameMod.Core;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class NetworkMatchOverride
    {
        static readonly Func<INetworkGameClient> startMatchMakerRequestGetGameClient = EngineAccess.StaticGetter<INetworkGameClient>(typeof(NetworkMatch), "m_system_game_client");
        static readonly Action<string> startMatchMakerRequestSetOurPlayerSessionId = EngineAccess.StaticSetter<string>(typeof(NetworkMatch), "m_client_our_player_session_id");
        static readonly Action<string> startMatchMakerRequestSetActiveTicket = EngineAccess.StaticSetter<string>(typeof(NetworkMatch), "m_client_active_matchmaker_ticket");
        static readonly Action<DateTime> startMatchMakerRequestSetActiveTicketStartTime = EngineAccess.StaticSetter<DateTime>(typeof(NetworkMatch), "m_client_active_matchmaker_ticket_start_time");
        static readonly Func<MatchmakerTicketStatus> startMatchMakerRequestGetActiveTicketStatus = EngineAccess.StaticGetter<MatchmakerTicketStatus>(typeof(NetworkMatch), "m_client_active_matchmaker_ticket_status");
        static readonly Action<MatchmakerTicketStatus> startMatchMakerRequestSetActiveTicketStatus = EngineAccess.StaticSetter<MatchmakerTicketStatus>(typeof(NetworkMatch), "m_client_active_matchmaker_ticket_status");
        static readonly Func<string> startMatchMakerRequestGetOurPlayerId = EngineAccess.StaticGetter<string>(typeof(NetworkMatch), "m_client_our_player_id");
        static readonly Func<PrivateMatchDataMessage> startMatchMakerRequestGetPrivateData = EngineAccess.StaticGetter<PrivateMatchDataMessage>(typeof(NetworkMatch), "m_private_data");
        static readonly Func<string> startMatchMakerRequestGetOurPlayerUid = EngineAccess.StaticGetter<string>(typeof(NetworkMatch), "m_client_our_player_uid");
        static readonly Action<string> startMatchMakerRequestSetOurPlayerUid = EngineAccess.StaticSetter<string>(typeof(NetworkMatch), "m_client_our_player_uid");
        static readonly Func<object[]> startMatchMakerRequestGetGameliftRegions = EngineAccess.StaticGetter<object[]>(typeof(NetworkMatch), "m_gamelift_regions");
        static readonly FieldInfo startMatchMakerRequestGameliftRegion = AccessTools.Field(AccessTools.Inner(typeof(NetworkMatch), "GameLiftRegionEndPoint"), "m_region");
        static readonly FieldInfo startMatchMakerRequestGameliftLastPing = AccessTools.Field(AccessTools.Inner(typeof(NetworkMatch), "GameLiftRegionEndPoint"), "m_last_ping");
        static readonly Func<Dictionary<string, string>> startMatchMakerRequestGetSupportedGameliftEndpoints = EngineAccess.StaticGetter<Dictionary<string, string>>(typeof(NetworkMatch), "m_supported_gamelift_region_endpoints");
        static readonly Func<string> startMatchMakerRequestGetMatchmakerName = EngineAccess.Method<Func<string>>(typeof(NetworkMatch), "GetMatchmakerName");
        static readonly Action<string, object[]> startMatchMakerRequestTLog = EngineAccess.Method<Action<string, object[]>>(typeof(NetworkMatch), "TLog");

        public static void StartMatchMakerRequest()
        {
            bool flag = startMatchMakerRequestGetGameClient().IncludeLatencyInMMRequest();
            bool flag2 = NetworkMatch.IsRequestingPrivateMatch();
            string matchmakerName = startMatchMakerRequestGetMatchmakerName();
            string arg = ((!flag2) ? "GENERAL" : "PRIVATE");
            startMatchMakerRequestSetOurPlayerSessionId(null);
            string ticketId = Guid.NewGuid().ToString();
            startMatchMakerRequestSetActiveTicket(null);
            startMatchMakerRequestSetActiveTicketStartTime(DateTime.Now);
            startMatchMakerRequestSetActiveTicketStatus(null);
            MatchmakerPlayerRequest matchmakerPlayerRequest = new MatchmakerPlayerRequest();
            matchmakerPlayerRequest.Team = "players";
            matchmakerPlayerRequest.PlayerID = startMatchMakerRequestGetOurPlayerId();
            matchmakerPlayerRequest.PlayerAttributes = new Dictionary<string, object>();
            matchmakerPlayerRequest.LatencyInMs = new Dictionary<string, int>();
            string[] array;
            if (flag2)
            {
                startMatchMakerRequestTLog("Starting MatchMaker request for a Private match ({0})", new object[] { (startMatchMakerRequestGetPrivateData() != null) ? "CREATOR" : "NON-CREATOR" });
                if (startMatchMakerRequestGetPrivateData() != null)
                {
                    MPModPrivateData.PatchModPrivateData(matchmakerPlayerRequest);
                    string value = PrivateMatchDataMessage.SerializePacked(startMatchMakerRequestGetPrivateData());
                    matchmakerPlayerRequest.PlayerAttributes["private_match_data"] = value;
                    matchmakerPlayerRequest.PlayerAttributes["password"] = new string[1] { startMatchMakerRequestGetPrivateData().m_password.Trim() };
                    matchmakerPlayerRequest.PlayerAttributes["private_initiator"] = 1;
                    matchmakerPlayerRequest.PlayerAttributes["max_num_players"] = startMatchMakerRequestGetPrivateData().m_max_players_for_match;
                }
                else
                {
                    matchmakerPlayerRequest.PlayerAttributes["password"] = new string[1] { NetworkMatch.m_match_req_password.Trim() };
                    matchmakerPlayerRequest.PlayerAttributes["private_initiator"] = 0;
                }
                array = new string[1] { "private" };
            }
            else
            {
                startMatchMakerRequestTLog("Starting MatchMaker request", new object[0]);
                if (NetworkMatch.m_join_playlists.Count == 0)
                {
                    startMatchMakerRequestTLog("Asking for a random playlist, but no join playlists are present", new object[0]);
                    array = new string[1] { NetworkPlaylistManager.GetDefaultPlaylist().m_name };
                }
                else
                {
                    List<string> list = new List<string>();
                    foreach (NetworkPlaylist join_playlist in NetworkMatch.m_join_playlists)
                    {
                        list.Add(join_playlist.m_name);
                    }
                    array = list.ToArray();
                }
                int[] array2;
                if (array.Length == 1)
                {
                    array2 = NetworkPlaylistManager.GetPlaylist(array[0]).m_max_num_players;
                }
                else
                {
                    Func<int[], Dictionary<int, int>> func = delegate (int[] probabilities)
                    {
                        Dictionary<int, int> dictionary3 = new Dictionary<int, int>();
                        int i = 0;
                        for (int num12 = probabilities.Length; i < num12; i++)
                        {
                            int key3 = probabilities[i];
                            int value4;
                            if (dictionary3.TryGetValue(key3, out value4))
                            {
                                dictionary3[key3] = value4 + 1;
                            }
                            else
                            {
                                dictionary3[key3] = 1;
                            }
                        }
                        return dictionary3;
                    };
                    Dictionary<int, int> dictionary = func(NetworkPlaylistManager.GetPlaylist(array[0]).m_max_num_players);
                    int num = 1;
                    for (int num2 = array.Length; num < num2; num++)
                    {
                        Dictionary<int, int> dictionary2 = func(NetworkPlaylistManager.GetPlaylist(array[num]).m_max_num_players);
                        List<int> list2 = new List<int>(dictionary.Keys);
                        int num3 = 0;
                        for (int count = list2.Count; num3 < count; num3++)
                        {
                            int key = list2[num3];
                            int value2;
                            if (!dictionary2.TryGetValue(key, out value2))
                            {
                                dictionary.Remove(key);
                            }
                            else
                            {
                                dictionary[key] = Mathf.Min(dictionary[key], value2);
                            }
                        }
                    }
                    if (dictionary.Count > 0)
                    {
                        List<int> list3 = new List<int>();
                        foreach (KeyValuePair<int, int> item in dictionary)
                        {
                            int key2 = item.Key;
                            int value3 = item.Value;
                            for (int num4 = 0; num4 < value3; num4++)
                            {
                                list3.Add(key2);
                            }
                        }
                        array2 = list3.ToArray();
                    }
                    else
                    {
                        int num5 = 16;
                        int num6 = 0;
                        for (int num7 = array.Length; num6 < num7; num6++)
                        {
                            int[] max_num_players = NetworkPlaylistManager.GetPlaylist(array[num6]).m_max_num_players;
                            int num8 = 0;
                            for (int num9 = max_num_players.Length; num8 < num9; num8++)
                            {
                                num5 = Mathf.Min(num5, max_num_players[num8]);
                            }
                        }
                        array2 = new int[1] { num5 };
                    }
                }
                int num10 = array2[UnityEngine.Random.Range(0, array2.Length)];
                matchmakerPlayerRequest.PlayerAttributes["max_num_players"] = num10;
            }
            string text = "pc";
            string[] array3 = new string[3] { "pc", "ps4", "xbox" };
            matchmakerPlayerRequest.PlayerAttributes["devId"] = matchmakerName;
            matchmakerPlayerRequest.PlayerAttributes["version"] = Overload.NetworkManager.m_version;
            matchmakerPlayerRequest.PlayerAttributes["playlists"] = array;
            matchmakerPlayerRequest.PlayerAttributes["skill"] = 500;
            matchmakerPlayerRequest.PlayerAttributes["platform_self"] = new string[1] { text };
            matchmakerPlayerRequest.PlayerAttributes["platform_other"] = ((MenuManager.opt_mp_cross_platform != 0) ? array3 : new string[1] { text });
            if (startMatchMakerRequestGetOurPlayerUid() == null)
            {
                startMatchMakerRequestSetOurPlayerUid(Guid.NewGuid().ToString());
            }
            matchmakerPlayerRequest.PlayerAttributes["uid"] = startMatchMakerRequestGetOurPlayerUid();
            matchmakerPlayerRequest.PlayerAttributes["e"] = (NetworkEncryption.ClientPerformsEncryption() ? 1 : 0);
            if (flag)
            {
                for (int num11 = 0; num11 < startMatchMakerRequestGetGameliftRegions().Length; num11++)
                {
                    string region = (string)startMatchMakerRequestGameliftRegion.GetValue(startMatchMakerRequestGetGameliftRegions()[num11]);
                    if (startMatchMakerRequestGetSupportedGameliftEndpoints() == null || startMatchMakerRequestGetSupportedGameliftEndpoints().ContainsKey(region))
                    {
                        int last_ping = (int)startMatchMakerRequestGameliftLastPing.GetValue(startMatchMakerRequestGetGameliftRegions()[num11]);
                        if (last_ping != -1)
                        {
                            matchmakerPlayerRequest.LatencyInMs[region] = last_ping;
                        }
                    }
                }
            }
            string arg2 = "Overload";
            string matchMakerName = string.Format("{0}-{1}-{2}", arg, arg2, matchmakerName);
            MPJoinInProgress.FinalizeRequest(matchmakerPlayerRequest);
            startMatchMakerRequestGetGameClient().StartMatchmaking(matchMakerName, ticketId, new MatchmakerPlayerRequest[1] { matchmakerPlayerRequest }, delegate (JObject obj, bool result)
            {
                startMatchMakerRequestSetActiveTicket(ticketId);
                if (!result)
                {
                    startMatchMakerRequestSetActiveTicketStatus(new MatchmakerTicketStatus());
                    startMatchMakerRequestGetActiveTicketStatus().GameSessionConnectionInfo = null;
                    startMatchMakerRequestGetActiveTicketStatus().TicketID = ticketId;
                    startMatchMakerRequestGetActiveTicketStatus().Status = "FAILED";
                }
            });
        }
    }
}
