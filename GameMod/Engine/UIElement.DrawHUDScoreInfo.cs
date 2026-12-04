using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Action<UIElement, Vector2> DrawHUDScoreInfo_SetTempPos = EngineAccess.Setter<UIElement, Vector2>("temp_pos");
        delegate void DrawHUDScoreInfo_DrawTeamScoreSmallCall(UIElement uie, Vector2 pos, MpTeam team, int score, float w, bool my_team);
        static readonly DrawHUDScoreInfo_DrawTeamScoreSmallCall DrawHUDScoreInfo_DrawTeamScoreSmall = EngineAccess.Method<DrawHUDScoreInfo_DrawTeamScoreSmallCall>(typeof(UIElement), "DrawTeamScoreSmall");

        public static void DrawHUDScoreInfo(UIElement uie, Vector2 pos)
        {
            Vector2 temp_pos;
            UIElement.CM_KILL_FLASH -= RUtility.FRAMETIME_UI;
            if (GameplayManager.IsChallengeMode && !GameplayManager.Level.IsSecret)
            {
                pos.x -= 4f;
                pos.y -= 5f;
                uie.DrawStringSmall(MenuManager.GetDifficultyLevelName(), pos, 0.4f, StringOffset.CENTER, UIManager.m_col_ub1, 1f);
                temp_pos.y = pos.y;
                temp_pos.x = pos.x - 95f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                temp_pos.x = pos.x + 95f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                pos.y += 22f;
                Color col_ui = UIManager.m_col_ui1;
                Color col_hi = UIManager.m_col_hi2;
                int num = ChallengeManager.ActualComboBonus();
                float num2 = Mathf.Clamp01(ChallengeManager.CMComboTimer * (ChallengeManager.CMComboTimer + 0.1f));
                col_ui = Color.Lerp(col_ui, UIManager.m_col_ui6, num2 * UnityEngine.Random.Range(0.8f, 1f));
                uie.DrawOutlineBackdrop(pos, 12f, 180f, col_ui, 1);
                temp_pos.y = pos.y;
                temp_pos.x = pos.x - 98f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                uie.DrawStringSmall(Loc.LS("COMBO BONUS"), temp_pos, 0.4f, StringOffset.LEFT, col_ui, uie.m_alpha, 150f);
                temp_pos.x = pos.x + 93f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                col_hi = Color.Lerp(UIManager.m_col_ui3, UIManager.m_col_ui7, num2 * UnityEngine.Random.Range(0.8f, 1f));
                uie.DrawDigitsThree(temp_pos, num, 0.5f, StringOffset.RIGHT, col_hi, uie.m_alpha);
                temp_pos.x -= 35f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                uie.DrawStringSmall("+", temp_pos, 0.4f, StringOffset.CENTER, col_hi, (num <= 0) ? 0.25f : 1f);
                pos.y += 20f;
                col_ui.a = uie.m_alpha;
                uie.DrawOutlineBackdrop(pos, 6f, 192f, col_ui, 3);
                temp_pos.y = pos.y;
                temp_pos.x = pos.x - 99f + 99f * num2;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                col_hi = Color.Lerp(UIManager.m_col_hi3, UIManager.m_col_hi7, num2 * UnityEngine.Random.Range(0.8f, 1f));
                UIManager.DrawQuadUIInner(temp_pos, 99f * num2, 3f, col_hi, uie.m_alpha, 11, 0.5f);
                pos.y += 20f;
                col_ui = UIManager.m_col_ui1;
                col_hi = UIManager.m_col_hi2;
                if (UIElement.CM_KILL_FLASH > 0f)
                {
                    uie.DrawWideBox(pos, 90f, 19f - UIElement.CM_KILL_FLASH * 7f, UIManager.m_col_ui7, uie.m_alpha * (UIElement.CM_KILL_FLASH * 0.75f + UnityEngine.Random.Range(-0.05f, 0.05f)), 8);
                    uie.DrawWideBox(pos, 90f, 26f - UIElement.CM_KILL_FLASH * 14f, UIManager.m_col_ui6, uie.m_alpha * (UIElement.CM_KILL_FLASH * 0.5f + UnityEngine.Random.Range(-0.05f, 0.05f)), 8);
                }
                col_ui = Color.Lerp(col_ui, UIManager.m_col_ui6, UIElement.CM_KILL_FLASH * UnityEngine.Random.Range(0.5f, 1f));
                col_hi = Color.Lerp(col_hi, UIManager.m_col_hi7, UIElement.CM_KILL_FLASH * UnityEngine.Random.Range(0.5f, 1f));
                if ((int)ChallengeManager.ChallengeRobotsDestroyed < 1000)
                {
                    temp_pos.x = pos.x - 15f;
                    temp_pos.y = pos.y;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawOutlineBackdrop(temp_pos, 12f, 150f, col_ui, 1);
                    temp_pos.x = pos.x + 63f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawDigitsVariableSeparator(temp_pos, ChallengeManager.ChallengeScore, 0.4f, StringOffset.RIGHT, col_hi, uie.m_alpha);
                    temp_pos.x += 32f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawDigitsThree(temp_pos, ChallengeManager.ChallengeRobotsDestroyed, 0.4f, StringOffset.RIGHT, col_ui, uie.m_alpha);
                }
                else
                {
                    temp_pos.x = pos.x - 15f - 5f;
                    temp_pos.y = pos.y;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawOutlineBackdrop(temp_pos, 12f, 145f, col_ui, 1);
                    temp_pos.x = pos.x + 63f - 6f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawDigitsVariableSeparator(temp_pos, ChallengeManager.ChallengeScore, 0.4f, StringOffset.RIGHT, col_hi, uie.m_alpha);
                    temp_pos.x += 39f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawDigitsVariable(temp_pos, ChallengeManager.ChallengeRobotsDestroyed, 0.4f, StringOffset.RIGHT, col_ui, uie.m_alpha);
                    temp_pos.x += 4f;
                }
                temp_pos.x = pos.x - 98f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                uie.DrawStringSmall(Loc.LS("SCORE"), temp_pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ui2, uie.m_alpha);
            }
            else if (GameplayManager.IsMultiplayerActive)
            {
                pos.x -= 4f;
                pos.y -= 5f;
                temp_pos.y = pos.y;
                temp_pos.x = pos.x - 100f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                uie.DrawStringSmall(NetworkMatch.GetModeString(), temp_pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ub0, 1f, 130f);
                temp_pos.x = pos.x + 95f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                int match_time_remaining = NetworkMatch.m_match_time_remaining;
                int num3 = (int)NetworkMatch.m_match_elapsed_seconds;
                uie.DrawDigitsTime(temp_pos, MPSuddenDeath.GetTimer(), 0.45f, (num3 <= 10 || match_time_remaining >= 10) ? UIManager.m_col_ui2 : UIManager.m_col_em5, uie.m_alpha);
                temp_pos.x = pos.x - 100f;
                temp_pos.y -= 20f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                uie.DrawPing(temp_pos);
                pos.y += 24f;
                if (NetworkMatch.GetMode() != MatchMode.ANARCHY)
                {
                    MpTeam team = ((LocalPlayer(uie).m_mp_team == MpTeam.TEAM0) ? MpTeam.TEAM1 : MpTeam.TEAM0);
                    int teamScore = NetworkMatch.GetTeamScore(LocalPlayer(uie).m_mp_team);
                    int teamScore2 = NetworkMatch.GetTeamScore(team);
                    if (teamScore >= teamScore2)
                    {
                        DrawHUDScoreInfo_DrawTeamScoreSmall(uie, pos, LocalPlayer(uie).m_mp_team, teamScore, 98f, true);
                        pos.y += 28f;
                        DrawHUDScoreInfo_DrawTeamScoreSmall(uie, pos, team, teamScore2, 98f, false);
                    }
                    else
                    {
                        DrawHUDScoreInfo_DrawTeamScoreSmall(uie, pos, team, teamScore2, 98f, false);
                        pos.y += 28f;
                        DrawHUDScoreInfo_DrawTeamScoreSmall(uie, pos, LocalPlayer(uie).m_mp_team, teamScore, 98f, true);
                    }
                    pos.y += 6f;
                }
                else
                {
                    pos.y -= 12f;
                    pos.x += 6f;
                    UIManager.DrawQuadUI(pos, 100f, 1.2f, UIManager.m_col_ub1, uie.m_alpha, 21);
                    pos.y += 10f;
                    temp_pos.x = pos.x;
                    temp_pos.x += 90f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    for (int i = 0; i < NetworkMatch.m_sorted_anarchy_idx.Count; i++)
                    {
                        temp_pos.y = pos.y;
                        DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                        Player player = NetworkManager.m_PlayersForScoreboard[NetworkMatch.m_sorted_anarchy_idx[i]];
                        if ((bool)player && !player.m_spectator)
                        {
                            Color color = ((!player.isLocalPlayer) ? UIManager.m_col_ui1 : UIManager.m_col_hi3);
                            float num4 = ((!player.gameObject.activeInHierarchy) ? 0.3f : 1f);
                            if (MPScoreboards.ShowScores)
                            {
                                if (NetworkMatch.m_head_to_head)
                                {
                                    uie.DrawDigitsVariable(temp_pos, player.m_kills, 0.4f, StringOffset.RIGHT, color, uie.m_alpha * num4);
                                }
                                else
                                {
                                    uie.DrawDigitsVariable(temp_pos, player.m_kills * 3 + player.m_assists, 0.4f, StringOffset.RIGHT, color, uie.m_alpha * num4);
                                }
                                temp_pos.x -= 35f;
                                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                            }
                            uie.DrawStringSmall(player.m_mp_name, temp_pos, 0.35f, StringOffset.RIGHT, color, num4);
                            temp_pos.x += 8f;
                            DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                            if (UIManager.ShouldDrawPlatformId(player.m_mp_platform))
                            {
                                UIManager.DrawSpriteUI(temp_pos, 0.1f, 0.1f, color, num4 * 0.6f, (int)(226 + player.m_mp_platform));
                            }
                            temp_pos.x += MPScoreboards.NameShiftHUDScore();
                            DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                            pos.y += 16f;
                        }
                    }
                    pos.y -= 6f;
                    UIManager.DrawQuadUI(pos, 100f, 1.2f, UIManager.m_col_ub1, uie.m_alpha, 21);
                    pos.x -= 6f;
                    pos.y -= 6f;
                }
            }
            else
            {
                Color color = UIManager.m_col_ub0;
                color.a = uie.m_alpha;
                temp_pos.y = pos.y - 12f;
                temp_pos.x = pos.x;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                UIManager.DrawQuadBarHorizontal(temp_pos, 1.2f, 1.2f, 195f, color, 41);
                temp_pos.y = pos.y + 12f;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                UIManager.DrawQuadBarHorizontal(temp_pos, 1.2f, 1.2f, 195f, color, 41);
                temp_pos.x = pos.x + 77f;
                temp_pos.y = pos.y;
                DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                if (LevelCustomInfo.Objective == LevelCustomInfo.ObjectiveType.DESTROY_BOTS)
                {
                    color = Color.Lerp(UIManager.m_col_hi5, UIManager.m_col_hi6, UnityEngine.Random.value * UIElement.FLICKER);
                    uie.DrawDigitsThree(temp_pos, LevelCustomInfo.CustomCount - GameplayManager.m_total_robots_killed, 0.45f, StringOffset.RIGHT, color, uie.m_alpha);
                    temp_pos.y = pos.y;
                    temp_pos.x = pos.x - 95f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                    temp_pos.x = pos.x + 95f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                    temp_pos.x = pos.x - 80f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    uie.DrawStringSmall(Loc.LS("OPERATORS"), temp_pos, 0.4f, StringOffset.LEFT, UIManager.m_col_hi5, uie.m_alpha);
                }
                else
                {
                    if (GameplayManager.IsMultiplayerActive)
                    {
                        uie.DrawDigitsThree(temp_pos, GameManager.m_local_player.m_kills, 0.45f, StringOffset.RIGHT, UIManager.m_col_ui2, uie.m_alpha);
                    }
                    else
                    {
                        uie.DrawDigitsThree(temp_pos, GameplayManager.m_total_robots_killed, 0.45f, StringOffset.RIGHT, UIManager.m_col_ui2, uie.m_alpha);
                    }
                    temp_pos.y = pos.y;
                    temp_pos.x = pos.x - 95f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                    temp_pos.x = pos.x + 95f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    UIManager.DrawSpriteUI(temp_pos, 0.2f, 0.2f, UIManager.m_col_ub1, uie.m_alpha, 41);
                    temp_pos.x = pos.x - 80f;
                    DrawHUDScoreInfo_SetTempPos(uie, temp_pos);
                    if (GameplayManager.IsMultiplayerActive)
                    {
                        uie.DrawStringSmall(Loc.LS("KILLS"), temp_pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ui2, uie.m_alpha);
                    }
                    else
                    {
                        uie.DrawStringSmall(Loc.LS("DESTROYED"), temp_pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ui2, uie.m_alpha);
                    }
                }
            }
            pos.y += 22f;
            if (GameplayManager.IsMultiplayerActive)
            {
                pos.x += 100f;
                uie.DrawRecentKillsMP(pos);
                if (GameManager.m_player_ship.m_wheel_select_state == WheelSelectState.QUICK_CHAT)
                {
                    pos.y = UIManager.UI_TOP + 128f;
                    pos.x = -448f;
                    uie.DrawQuickChatWheel(pos);
                }
                else
                {
                    pos.y = UIManager.UI_TOP + 60f;
                    pos.x = UIManager.UI_LEFT + 5f;
                    uie.DrawQuickChatMP(pos);
                }
                return;
            }
            pos.x += 80f;
            uie.DrawRecentKillList(pos);
            if (ChallengeManager.m_recent_upgrade_timer > (float)GameplayManager.m_game_time)
            {
                string text = string.Empty;
                if (ChallengeManager.m_recent_upgrade_weapon_index != -1)
                {
                    text = LocalPlayer(uie).GetWeaponName((WeaponType)ChallengeManager.m_recent_upgrade_weapon_index) + " [" + LocalPlayer(uie).GetWeaponTag((WeaponType)ChallengeManager.m_recent_upgrade_weapon_index) + "] " + Loc.LS("UPGRADE AWARDED!");
                }
                else if (ChallengeManager.m_recent_upgrade_missile_index != -1)
                {
                    text = LocalPlayer(uie).GetMissileName((MissileType)ChallengeManager.m_recent_upgrade_missile_index) + " [" + LocalPlayer(uie).GetMissileTag((MissileType)ChallengeManager.m_recent_upgrade_missile_index) + "] " + Loc.LS("UPGRADE AWARDED!");
                }
                if (text != string.Empty)
                {
                    pos.y = UIManager.UI_TOP + 55f + ((!ChallengeManager.CountdownMode) ? 0f : 80f);
                    pos.x = UIManager.UI_LEFT + 100f - ((!ChallengeManager.CountdownMode) ? 0f : 90f);
                    uie.DrawStringSmall(text, pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ui2, uie.m_alpha);
                    string controlNameForMessages = Controls.GetControlNameForMessages(CCInput.HOLOGUIDE, false);
                    text = ((!(controlNameForMessages == string.Empty)) ? string.Format(Loc.LS("PRESS {0} TO TOGGLE"), controlNameForMessages) : Loc.LS("TOGGLE UPGRADES WITH HOLOGUIDE CONTROL (NOT BOUND)"));
                    pos.y += 22f;
                    uie.DrawStringSmall(text, pos, 0.4f, StringOffset.LEFT, UIManager.m_col_ui2, uie.m_alpha);
                }
            }
        }
    }
}
