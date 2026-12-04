using System.Collections.Generic;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        public static int DrawScoresForTeam(UIElement uie, MpTeam team, Vector2 pos, float col1, float col2, float col3, float col4, float col5)
        {
            List<Player> players = NetworkManager.m_PlayersForScoreboard;
            List<int> list = new List<int>();
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].m_mp_team == team && !players[i].m_spectator)
                {
                    list.Add(i);
                }
            }
            list.Sort((int a, int b) => ((players[a].m_kills * 3 + players[a].m_assists).CompareTo(players[b].m_kills * 3 + players[b].m_assists) != 0) ? (players[a].m_kills * 3 + players[a].m_assists).CompareTo(players[b].m_kills * 3 + players[b].m_assists) : players[b].m_deaths.CompareTo(players[a].m_deaths));
            list.Reverse();
            list = MPTeams.SortTeamScores(list);
            Color color = MPTeams.TeamColor(team, 1);
            Color color2 = MPTeams.TeamColor(team, 4);
            for (int num = 0; num < list.Count; num++)
            {
                Player player = NetworkManager.m_PlayersForScoreboard[list[num]];
                if ((bool)player && !player.m_spectator)
                {
                    float num2 = ((!player.gameObject.activeInHierarchy) ? 0.3f : 1f);
                    if (num % 2 == 0)
                    {
                        UIManager.DrawQuadUI(pos, 400f, 13f, UIManager.m_col_ub0, uie.m_alpha * num2 * 0.1f, 13);
                    }
                    Color c;
                    if (player.isLocalPlayer)
                    {
                        UIManager.DrawQuadUI(pos, 410f, 12f, color, uie.m_alpha * num2 * 0.15f, 20);
                        c = color2;
                        UIManager.DrawQuadUI(pos - Vector2.up * 12f, 400f, 1.2f, c, uie.m_alpha * num2 * 0.5f, 4);
                        UIManager.DrawQuadUI(pos + Vector2.up * 12f, 400f, 1.2f, c, uie.m_alpha * num2 * 0.5f, 4);
                    }
                    else
                    {
                        c = color;
                    }
                    UIManager.DrawSpriteUI(pos + Vector2.right * (col1 - 35f), 0.11f, 0.11f, c, uie.m_alpha * num2, Player.GetMpModifierIcon(player.m_mp_mod1, true));
                    UIManager.DrawSpriteUI(pos + Vector2.right * (col1 - 15f), 0.11f, 0.11f, c, uie.m_alpha * num2, Player.GetMpModifierIcon(player.m_mp_mod2, false));
                    uie.DrawPlayerNameBasic(pos + Vector2.right * col1, player.m_mp_name, c, player.m_mp_rank_true, 0.6f, num2, player.m_mp_platform, col2 - col1 - 10f);
                    uie.DrawDigitsVariable(pos + Vector2.right * col2, player.m_kills, 0.65f, StringOffset.CENTER, c, uie.m_alpha * num2);
                    uie.DrawDigitsVariable(pos + Vector2.right * col3, player.m_assists, 0.65f, StringOffset.CENTER, c, uie.m_alpha * num2);
                    uie.DrawDigitsVariable(pos + Vector2.right * col4, player.m_deaths, 0.65f, StringOffset.CENTER, c, uie.m_alpha * num2);
                    c = uie.GetPingColor(player.m_avg_ping_ms);
                    uie.DrawDigitsVariable(pos + Vector2.right * col5, player.m_avg_ping_ms, 0.65f, StringOffset.CENTER, c, uie.m_alpha * num2);
                    pos.y += 25f;
                }
            }
            return list.Count;
        }
    }
}
