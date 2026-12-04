using System;
using System.Collections.Generic;
using System.Reflection;
using GameMod.Core;
using HarmonyLib;
using Overload;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Networking.NetworkSystem;

namespace GameMod.Overrides
{
    static partial class NetworkMatchOverride
    {
        static readonly Type processLobbyHostActiveMatchInfoType = AccessTools.Inner(typeof(NetworkMatch), "HostActiveMatchInfo");
        static readonly Func<object> processLobbyGetHostActiveInfo = EngineAccess.StaticGetter<object>(typeof(NetworkMatch), "m_host_active_info");
        static readonly FieldInfo processLobbyMatchHasStarted = AccessTools.Field(processLobbyHostActiveMatchInfoType, "m_match_has_started");
        static readonly FastInvokeHandler processLobbyCanStartNow = MethodInvoker.GetHandler(AccessTools.Method(processLobbyHostActiveMatchInfoType, "CanStartNow"));
        static readonly FastInvokeHandler processLobbyUpdateLobbyStatus = MethodInvoker.GetHandler(AccessTools.Method(processLobbyHostActiveMatchInfoType, "UpdateLobbyStatus"));
        static readonly FastInvokeHandler processLobbyGetLobbyInformation = MethodInvoker.GetHandler(AccessTools.Method(typeof(NetworkMatch), "NetSystemHostGetLobbyInformation"));
        static readonly Action<string> processLobbyWatchdogKillMatch = EngineAccess.Method<Action<string>>(typeof(NetworkMatch), "NetSystemWatchdogKillMatch");
        static readonly Action processLobbyNotifyMatchStart = EngineAccess.Method<Action>(typeof(NetworkMatch), "NetSystemNotifyMatchStart");
        static readonly Func<float> processLobbyGetMatchCountdownSeconds = EngineAccess.StaticGetter<float>(typeof(NetworkMatch), "m_match_countdown_seconds");
        static readonly Action<float> processLobbySetMatchCountdownSeconds = EngineAccess.StaticSetter<float>(typeof(NetworkMatch), "m_match_countdown_seconds");
        static readonly Action processLobbySendXboxXuidMap = EngineAccess.Method<Action>(typeof(NetworkMatch), "SendXboxXuidMap");

        public static void ProcessLobby()
        {
            if (!Overload.NetworkManager.IsServer() || processLobbyGetHostActiveInfo() == null)
            {
                return;
            }
            bool flag = false;
            bool flag2 = false;
            lock (processLobbyGetHostActiveInfo())
            {
                if (MPJoinInProgress.MatchHasStartedMod((bool)processLobbyMatchHasStarted.GetValue(processLobbyGetHostActiveInfo())) || NetworkMatch.m_last_lobby_status == null)
                {
                    return;
                }
                if (DateTime.Now - NetworkMatch.m_time_last_lobby_status_update_to_clients >= TimeSpan.FromSeconds(1.0))
                {
                    flag = true;
                }
                NetworkMatch.HostLobbyInformation hostLobbyInformation = (NetworkMatch.HostLobbyInformation)processLobbyGetLobbyInformation(null, processLobbyGetHostActiveInfo());
                if (DateTime.Now >= hostLobbyInformation.ForceMatchStartTime)
                {
                    if (!(bool)processLobbyCanStartNow(processLobbyGetHostActiveInfo()))
                    {
                        processLobbyWatchdogKillMatch("Time out waiting for enough players to join the match");
                        return;
                    }
                    flag2 = true;
                }
                else if ((bool)processLobbyCanStartNow(processLobbyGetHostActiveInfo()))
                {
                    bool flag3 = true;
                    int num = ((!Overload.NetworkManager.IsHeadless()) ? (-1) : 0);
                    foreach (KeyValuePair<int, PlayerLobbyData> player in NetworkMatch.m_players)
                    {
                        int key = player.Key;
                        if (key == num || (hostLobbyInformation.PlayerVoteStartByConnectionId & (uint)(1 << key)) != 0)
                        {
                            continue;
                        }
                        flag3 = false;
                        break;
                    }
                    if (flag3)
                    {
                        flag2 = true;
                    }
                }
                if (flag || flag2)
                {
                    flag = true;
                    NetworkMatch.m_time_last_lobby_status_update_to_clients = DateTime.Now;
                    processLobbyUpdateLobbyStatus(processLobbyGetHostActiveInfo(), NetworkMatch.m_last_lobby_status);
                }
            }
            if (flag)
            {
                NetworkServer.SendToAll(72, NetworkMatch.m_last_lobby_status);
            }
            if (flag2)
            {
                processLobbyNotifyMatchStart();
                processLobbySetMatchCountdownSeconds((!NetworkMatch.IsActiveMatchPrivate()) ? 15f : 3f);
                IntegerMessage msg = new IntegerMessage(Mathf.RoundToInt(processLobbyGetMatchCountdownSeconds() * 1000f));
                NetworkServer.SendToAll(57, msg);
                NetworkMatch.StartLobbyCountdown(processLobbyGetMatchCountdownSeconds());
                processLobbySendXboxXuidMap();
                XboxOneGameSession.SelectHostAndRequestGameSession();
            }
        }
    }
}
