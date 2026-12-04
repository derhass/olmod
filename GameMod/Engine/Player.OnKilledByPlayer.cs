using System;
using GameMod.Core;
using Overload;
using UnityEngine;
using UnityEngine.Networking;

namespace GameMod.Overrides
{
    static partial class PlayerOverride
    {
        static readonly Func<Player, DamageInfo, int> GetKillTypeFromDamageInfo_OnKilledByPlayer = EngineAccess.Method<Func<Player, DamageInfo, int>>(typeof(Player), "GetKillTypeFromDamageInfo");
        static readonly Action<string, object[]> TLog_OnKilledByPlayer = EngineAccess.Method<Action<string, object[]>>(typeof(NetworkMatch), "TLog");

        public static void OnKilledByPlayer(Player p, DamageInfo di)
        {
            if (!NetworkServer.active)
            {
                Debug.LogWarning("[Server] function 'System.Void Overload.Player::OnKilledByPlayer(Overload.DamageInfo)' called on client");
                return;
            }
            p.m_deaths++;
            Player player = null;
            if (di.owner != null)
            {
                player = di.owner.GetComponent<Player>();
            }
            bool isSelfKill = false;
            int num = -1;
            int num2 = -1;
            PlayerDamageRecord pdr;
            bool flag = false;
            if (player != null && player.connectionToClient.connectionId != p.connectionToClient.connectionId)
            {
                TLog_OnKilledByPlayer("Server kill, killer: " + player.m_mp_name + " killed: " + p.m_mp_name + " frame: " + Time.frameCount, new object[0]);
                p.FindAssistPlayer(player.connectionToClient.connectionId, player.m_mp_team, NetworkMatch.GetMode() != MatchMode.ANARCHY, out pdr);
                p.CallRpcAddDeath();
                if (player.m_mp_team == p.m_mp_team && p.m_mp_team != MpTeam.ANARCHY)
                {
                    if (pdr.client_id > -1)
                    {
                        flag = true;
                        MonsterballAddon.MaybeAddPointForTeam(pdr.mp_team);
                    }
                    else
                    {
                        MonsterballAddon.MaybeSubtractPointForTeam(p.m_mp_team);
                    }
                }
                else
                {
                    MonsterballAddon.MaybeAddPointForTeam(player.m_mp_team);
                }
                if (flag)
                {
                    num = pdr.client_id;
                    p.CallRpcAddKill(pdr.mp_name, pdr.client_id, pdr.mp_team, p.m_mp_name, p.connectionToClient.connectionId, p.m_mp_team, pdr.dmg_type);
                }
                else
                {
                    string text = player.m_mp_name;
                    if (pdr.client_id > -1)
                    {
                        num2 = pdr.client_id;
                        pdr.player.CallRpcAddAssist();
                        text = "*" + text;
                    }
                    num = player.connectionToClient.connectionId;
                    player.CallRpcAddKill(text, player.connectionToClient.connectionId, player.m_mp_team, p.m_mp_name, p.connectionToClient.connectionId, p.m_mp_team, GetKillTypeFromDamageInfo_OnKilledByPlayer(p, di));
                }
            }
            else
            {
                TLog_OnKilledByPlayer("Server kill, killer is null, killed: " + p.m_mp_name + " frame: " + Time.frameCount, new object[0]);
                p.FindAssistPlayer(p.connectionToClient.connectionId, p.m_mp_team, NetworkMatch.GetMode() != MatchMode.ANARCHY, out pdr);
                p.CallRpcAddDeath();
                if (pdr.client_id > -1)
                {
                    num = pdr.client_id;
                    MonsterballAddon.MaybeAddPointForTeam(pdr.mp_team);
                    if (pdr.player != null)
                    {
                        pdr.player.CallRpcAddKill(pdr.mp_name, pdr.client_id, pdr.mp_team, p.m_mp_name, p.connectionToClient.connectionId, p.m_mp_team, pdr.dmg_type);
                    }
                }
                else
                {
                    MonsterballAddon.MaybeSubtractPointForTeam(p.m_mp_team);
                    num = p.connectionToClient.connectionId;
                    isSelfKill = true;
                    p.CallRpcAddKill(p.m_mp_name, p.connectionToClient.connectionId, p.m_mp_team, p.m_mp_name, p.connectionToClient.connectionId, p.m_mp_team, GetKillTypeFromDamageInfo_OnKilledByPlayer(p, di));
                }
            }
            string assistPlayerId = null;
            string killerPlayerId = null;
            string playerId = null;
            int killerPing = 0;
            int ping = 0;
            PlayerLobbyData value;
            if (NetworkMatch.m_players.TryGetValue(p.connectionToClient.connectionId, out value))
            {
                ServerStatLog.SetDefender(value.m_name, value.m_team);
                ping = value.m_avg_ping_ms;
                playerId = value.m_player_id;
            }
            if (num != -1 && NetworkMatch.m_players.TryGetValue(num, out value))
            {
                ServerStatLog.SetAttacker(value.m_name, value.m_team);
                killerPing = value.m_avg_ping_ms;
                killerPlayerId = value.m_player_id;
            }
            if (num2 != -1 && NetworkMatch.m_players.TryGetValue(num2, out value))
            {
                ServerStatLog.SetAssisted(value.m_name, value.m_team);
                assistPlayerId = value.m_player_id;
            }
            string causeOfDeath = string.Empty;
            try
            {
                causeOfDeath = di.weapon.ToString();
            }
            catch
            {
            }
            Telemetry.ReportPlayerDeath(playerId, killerPlayerId, assistPlayerId, causeOfDeath, di.pos, ping, killerPing, isSelfKill);
            MPDeathReview.ReportPlayerDeath(p, num2, num);
            ServerStatLog.AddKill(di, pdr, flag);
        }
    }
}
