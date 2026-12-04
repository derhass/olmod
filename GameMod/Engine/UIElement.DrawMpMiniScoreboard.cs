using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Func<UIElement, Vector2> DrawMpMiniScoreboard_GetTempPos = EngineAccess.Getter<UIElement, Vector2>("temp_pos");
        static readonly Action<UIElement, Vector2> DrawMpMiniScoreboard_SetTempPos = EngineAccess.Setter<UIElement, Vector2>("temp_pos");
        delegate void DrawMpMiniScoreboard_DrawTeamScoreSmallCall(UIElement uie, Vector2 pos, MpTeam team, int score, float w, bool my_team);
        static readonly DrawMpMiniScoreboard_DrawTeamScoreSmallCall DrawMpMiniScoreboard_DrawTeamScoreSmall = EngineAccess.Method<DrawMpMiniScoreboard_DrawTeamScoreSmallCall>(typeof(UIElement), "DrawTeamScoreSmall");

        public static void DrawMpMiniScoreboard(UIElement uie, ref Vector2 pos)
        {
            int match_time_remaining = NetworkMatch.m_match_time_remaining;
            int num = (int)NetworkMatch.m_match_elapsed_seconds;
            pos.y -= 15f;
            uie.DrawDigitsTime(pos + Vector2.right * 95f, MPSuddenDeath.GetTimer(), 0.45f, (num <= 10 || match_time_remaining >= 10) ? UIManager.m_col_ui2 : UIManager.m_col_em5, uie.m_alpha);
            pos.y += 25f;
            if (NetworkMatch.GetMode() != MatchMode.ANARCHY)
            {
                MpTeam team = ((LocalPlayer(uie).m_mp_team == MpTeam.TEAM0) ? MpTeam.TEAM1 : MpTeam.TEAM0);
                int teamScore = NetworkMatch.GetTeamScore(LocalPlayer(uie).m_mp_team);
                int teamScore2 = NetworkMatch.GetTeamScore(team);
                if (teamScore >= teamScore2)
                {
                    DrawMpMiniScoreboard_DrawTeamScoreSmall(uie, pos, LocalPlayer(uie).m_mp_team, teamScore, 98f, true);
                    pos.y += 28f;
                    DrawMpMiniScoreboard_DrawTeamScoreSmall(uie, pos, team, teamScore2, 98f, false);
                }
                else
                {
                    DrawMpMiniScoreboard_DrawTeamScoreSmall(uie, pos, team, teamScore2, 98f, false);
                    pos.y += 28f;
                    DrawMpMiniScoreboard_DrawTeamScoreSmall(uie, pos, LocalPlayer(uie).m_mp_team, teamScore, 98f, true);
                }
                pos.y += 6f;
                return;
            }
            pos.y -= 12f;
            pos.x += 6f;
            UIManager.DrawQuadUI(pos, 100f, 1.2f, UIManager.m_col_ui0, uie.m_alpha, 21);
            pos.y += 10f;
            Vector2 temp_pos = DrawMpMiniScoreboard_GetTempPos(uie);
            temp_pos.x = pos.x;
            temp_pos.x += 90f;
            DrawMpMiniScoreboard_SetTempPos(uie, temp_pos);
            for (int i = 0; i < NetworkMatch.m_sorted_anarchy_idx.Count; i++)
            {
                temp_pos.y = pos.y;
                DrawMpMiniScoreboard_SetTempPos(uie, temp_pos);
                Player player = NetworkManager.m_PlayersForScoreboard[NetworkMatch.m_sorted_anarchy_idx[i]];
                if ((bool)player && !player.m_spectator)
                {
                    Color color = ((!player.isLocalPlayer) ? UIManager.m_col_ui2 : UIManager.m_col_hi4);
                    float num2 = ((!player.gameObject.activeInHierarchy) ? 0.3f : 1f);
                    if (MPScoreboards.ShowScores)
                    {
                        if (NetworkMatch.m_head_to_head)
                        {
                            uie.DrawDigitsVariable(temp_pos, player.m_kills, 0.4f, StringOffset.RIGHT, color, uie.m_alpha * num2);
                        }
                        else
                        {
                            uie.DrawDigitsVariable(temp_pos, player.m_kills * 3 + player.m_assists, 0.4f, StringOffset.RIGHT, color, uie.m_alpha * num2);
                        }
                        temp_pos.x -= 40f;
                        DrawMpMiniScoreboard_SetTempPos(uie, temp_pos);
                    }
                    uie.DrawStringSmall(player.m_mp_name, temp_pos, 0.35f, StringOffset.RIGHT, color, num2);
                    temp_pos.x += 10f;
                    DrawMpMiniScoreboard_SetTempPos(uie, temp_pos);
                    if (UIManager.ShouldDrawPlatformId(player.m_mp_platform))
                    {
                        UIManager.DrawSpriteUI(temp_pos, 0.12f, 0.12f, UIManager.m_col_ui0, uie.m_alpha * num2, (int)(226 + player.m_mp_platform));
                    }
                    temp_pos.x += MPScoreboards.NameShiftMPMini();
                    DrawMpMiniScoreboard_SetTempPos(uie, temp_pos);
                    pos.y += 16f;
                }
            }
            pos.y -= 6f;
            UIManager.DrawQuadUI(pos, 100f, 1.2f, UIManager.m_col_ui0, uie.m_alpha, 21);
            pos.x -= 6f;
            pos.y -= 6f;
        }
    }
}
