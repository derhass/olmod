using System;
using System.Collections.Generic;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Action<UIElement, Vector2, float, bool> drawMpPreMatchMenuDrawMiniLevelImage = EngineAccess.Method<Action<UIElement, Vector2, float, bool>>(typeof(UIElement), "DrawMiniLevelImage");

        public static void DrawMpPreMatchMenu(UIElement uie)
        {
            uie.DrawMenuBG();
            Vector2 position = uie.m_position;
            position.y = UIManager.UI_TOP + 60f;
            position.x = UIManager.UI_LEFT + 5f;
            uie.DrawQuickChatMP(position);
            position.x = uie.m_position.x;
            position.y = UIManager.UI_TOP + 80f;
            if (MenuManager.m_mp_status != string.Empty)
            {
                uie.DrawMpStatus(position);
                if (MenuManager.m_mp_status_minimized)
                {
                    position.y -= 15f;
                    int rank_true = -1;
                    if (!MenuManager.m_mp_private_match)
                    {
                        foreach (KeyValuePair<int, PlayerLobbyData> player in NetworkMatch.m_players)
                        {
                            if (player.Value.m_id == NetworkMatch.m_my_lobby_id)
                            {
                                rank_true = player.Value.m_rank_true;
                            }
                        }
                    }
                    uie.DrawMpRankList(position, rank_true);
                }
            }
            else
            {
                uie.DrawSmallHeader1(position - Vector2.up * 60f, Loc.LS("STATUS UNKNOWN"), 250f);
            }
            position.y = -208f;
            uie.MaybeDrawPlayerList(position);
            position.y = UIManager.UI_TOP + 60f;
            position.x = UIManager.UI_RIGHT - 10f;
            string s = string.Empty;
            if (MenuManager.m_mp_private_match)
            {
                int num = -1;
                string text = null;
                if (NetworkMatch.m_last_lobby_status != null)
                {
                    if (string.IsNullOrEmpty(NetworkMatch.m_last_lobby_status.m_match_playlist_addon_idstringhash))
                    {
                        num = NetworkMatch.m_last_lobby_status.m_match_playlist_level_index;
                    }
                    else
                    {
                        string match_playlist_addon_idstringhash = NetworkMatch.m_last_lobby_status.m_match_playlist_addon_idstringhash;
                        NetworkMatch.m_last_lobby_status.m_match_playlist_addon_idstringhash = string.Empty;
                        NetworkMatch.m_last_lobby_status.m_match_playlist_level_index = GameManager.MultiplayerMission.FindAddOnLevelNumByIdStringHash(match_playlist_addon_idstringhash);
                        num = NetworkMatch.m_last_lobby_status.m_match_playlist_level_index;
                        if (num < 0)
                        {
                            string[] array = match_playlist_addon_idstringhash.Split(':');
                            string arg = ((array == null || array.Length <= 0) ? string.Empty : array[0]);
                            string arg2 = ((array == null || array.Length <= 1) ? string.Empty : array[1]);
                            text = string.Format("{0} *NOT FOUND* (CRC: {1})", arg, arg2);
                            NetworkMatch.m_last_lobby_status.m_match_playlist_addon_idstringhash = match_playlist_addon_idstringhash;
                        }
                    }
                }
                if (num >= 0 && num < GameManager.MultiplayerMission.NumLevels)
                {
                    s = NetworkMatch.GetModeString();
                    s = s + " - " + GameManager.MultiplayerMission.GetLevelDisplayName(num);
                }
                else if (text != null)
                {
                    s = text;
                }
            }
            else
            {
                s = Loc.LS("MATCHMAKING");
            }
            UIManager.DrawQuadUI(position - Vector2.up * 15f - Vector2.right * 100f, 110f, 1f, UIManager.m_col_ub1, uie.m_alpha, 21);
            uie.DrawStringSmall(s, position, 0.5f, StringOffset.RIGHT, UIManager.m_col_ui4, 1f);
            position.y += 30f;
            if (NetworkMatch.m_last_lobby_status != null)
            {
                int min_num_players_for_match = NetworkMatch.m_last_lobby_status.m_min_num_players_for_match;
                int max_num_players_for_match = NetworkMatch.m_last_lobby_status.m_max_num_players_for_match;
                UIManager.DrawQuadUI(position - Vector2.up * 15f - Vector2.right * 100f, 130f, 1f, UIManager.m_col_ub1, uie.m_alpha, 21);
                uie.DrawStringSmall(Loc.LS("MIN PLAYERS"), position - Vector2.right * 200f, 0.4f, StringOffset.LEFT, UIManager.m_col_ui1, 1f, 160f);
                uie.DrawStringSmall(min_num_players_for_match.ToString(), position, 0.45f, StringOffset.RIGHT, UIManager.m_col_ui2, uie.m_alpha);
                position.y += 20f;
                uie.DrawStringSmall(Loc.LS("MAX PLAYERS"), position - Vector2.right * 200f, 0.4f, StringOffset.LEFT, UIManager.m_col_ui1, 1f, 160f);
                uie.DrawStringSmall(max_num_players_for_match.ToString(), position, 0.45f, StringOffset.RIGHT, UIManager.m_col_ui2, uie.m_alpha);
                position.y += 20f;
                if (!string.IsNullOrEmpty(NetworkMatch.m_client_server_location))
                {
                    uie.DrawStringSmall(Loc.LS("SERVER") + ": " + NetworkMatch.m_client_server_location, position, 0.45f, StringOffset.RIGHT, UIManager.m_col_ui1, 1f, 300f);
                    position.y += 28f;
                }
            }
            else
            {
                position.y += 50f;
            }
            UIManager.DrawQuadUI(position - Vector2.up * 15f - Vector2.right * 100f, 110f, 1f, UIManager.m_col_ub1, uie.m_alpha, 21);
            if (NetworkMatch.m_last_lobby_status != null && NetworkMatch.GetMatchState() != MatchState.LOBBY_LOAD_COUNTDOWN)
            {
                int num2 = Mathf.Max(0, (int)(NetworkMatch.m_last_lobby_status.GetForceStartTime() - DateTime.Now).TotalSeconds);
                int num_pending_connections = NetworkMatch.m_last_lobby_status.m_num_pending_connections;
                uie.DrawStringSmall(Loc.LS("AUTO-START"), position, 0.4f, StringOffset.RIGHT, UIManager.m_col_ui2, 1f, 200f);
                position.y += 35f;
                UIManager.DrawQuadUI(position - Vector2.up * 20f - Vector2.right * 100f, 110f, 1f, UIManager.m_col_ub1, uie.m_alpha, 21);
                uie.DrawDigitsTimeNoHours(position - Vector2.right * 5f, num2, 0.7f, UIManager.m_col_ui4, uie.m_alpha * ((num_pending_connections <= 0) ? 1f : 0.3f));
                position.y += 25f;
                string s2 = ((num_pending_connections <= 0) ? string.Empty : Loc.LS("PLAYER JOINING..."));
                uie.DrawStringSmall(s2, position, 0.4f, StringOffset.RIGHT, UIManager.m_col_ui4, 1f, 200f);
                MPMatchInfo.DrawMatchInfo(uie, position);
            }
            int menuMicroState = MenuManager.m_menu_micro_state;
            if (!MPTeams.DrawLast(uie))
            {
                return;
            }
            switch (menuMicroState)
            {
                case 0:
                    {
                        position.x = 0f;
                        position.y = 294f;
                        bool flag = NetworkMatch.m_last_lobby_status != null && NetworkMatch.m_last_lobby_status.m_can_start_now;
                        uie.SelectAndDrawCheckboxItem(Loc.LS("START MATCH NOW"), position - Vector2.right * 250f, 0, MenuManager.m_mp_ready_to_start && flag, !flag || MenuManager.m_mp_ready_vote_timer > 0f, 0.75f);
                        uie.SelectAndDrawItem(Loc.LS("CUSTOMIZE"), position + Vector2.right * 250f, 1, false, 0.75f);
                        position.y += 62f;
                        uie.SelectAndDrawItem(Loc.LS("OPTIONS"), position - Vector2.right * 250f, 2, false, 0.75f);
                        uie.SelectAndDrawItem(Loc.LS("MULTIPLAYER MENU"), position + Vector2.right * 250f, 100, false, 0.75f);
                        if (Platform.IsRunningInDeveloperMode())
                        {
                            position.y = UIManager.UI_BOTTOM - 65f;
                            uie.DrawStringSmall(Platform.Xform("ERIVINY QRI RQVGVBA - VAGREANY GRFGVAT"), position, 0.45f, StringOffset.CENTER, UIManager.m_col_red, uie.m_alpha * 0.5f);
                        }
                        break;
                    }
                case 1:
                    position.x = 0f;
                    position.y = 62f;
                    uie.DrawMenuSeparator(position - Vector2.up * 40f);
                    uie.DrawSmallHeader1(position, Loc.LS("QUIT MULTIPLAYER MATCH?"), 265f);
                    position.y += 62f;
                    uie.SelectAndDrawItem(Loc.LS("QUIT"), position, 0, false);
                    position.y += 62f;
                    uie.SelectAndDrawItem(Loc.LS("CANCEL"), position, 100, false);
                    uie.DrawMenuSeparator(position + Vector2.up * 40f);
                    break;
                case 3:
                    position.x = 0f;
                    position.y = 62f;
                    uie.DrawMenuSeparator(position - Vector2.up * 40f);
                    uie.DrawSmallHeader1(position, Loc.LS("MULTIPLAYER MATCH STARTING"), 265f);
                    uie.DrawMenuSeparator(position + Vector2.up * 40f);
                    break;
                case 2:
                    position.x = 0f;
                    position.y = 62f;
                    uie.DrawMenuSeparator(position - Vector2.up * 40f);
                    uie.DrawSmallHeader1(position, Loc.LS("VOTE FOR A LEVEL"), 265f);
                    position.y += 62f;
                    if (NetworkMatch.m_last_lobby_status != null && NetworkMatch.m_last_lobby_status.m_match_candidate_pl_scenes != null && NetworkMatch.m_last_lobby_status.m_match_candidate_pl_scenes.Length > 1)
                    {
                        int sceneVoteIndex = NetworkMatch.m_last_lobby_status.GetSceneVoteIndex(NetworkMatch.m_my_lobby_id);
                        int num3 = ((NetworkMatch.m_last_lobby_status.m_match_candidate_pl_scenes != null) ? NetworkMatch.m_last_lobby_status.m_match_candidate_pl_scenes.Length : 0);
                        int[] array2 = new int[num3];
                        for (int i = 0; i < num3; i++)
                        {
                            array2[i] = 0;
                        }
                        for (int j = 0; j < 8; j++)
                        {
                            int sceneVoteIndex2 = NetworkMatch.m_last_lobby_status.GetSceneVoteIndex(j);
                            if (sceneVoteIndex2 >= 0 && sceneVoteIndex2 < num3)
                            {
                                array2[sceneVoteIndex2]++;
                            }
                        }
                        for (int k = 0; k < num3; k++)
                        {
                            int index = NetworkMatch.m_last_lobby_status.m_match_candidate_pl_scenes[k];
                            string text2 = NetworkMatch.GetActivePlaylistScene(index);
                            int levelNumFromFilename = GameManager.MultiplayerMission.GetLevelNumFromFilename(text2);
                            if (levelNumFromFilename != -1)
                            {
                                text2 = GameManager.MultiplayerMission.GetLevelDisplayName(levelNumFromFilename);
                            }
                            int num4 = array2[k];
                            bool check = sceneVoteIndex == k;
                            string s3 = string.Format("{1} [{0}] ", num4, text2);
                            uie.SelectAndDrawCheckboxItem(s3, position, k, check);
                            position.y += 62f;
                        }
                        if (num3 == 3)
                        {
                            position.y -= 155f;
                            position.x -= 535f;
                            drawMpPreMatchMenuDrawMiniLevelImage(uie, position, 200f, UIManager.m_menu_selection >= 0 && UIManager.m_menu_selection <= 2);
                            position.y += 155f;
                        }
                    }
                    position.x = 0f;
                    position.y -= 62f;
                    uie.DrawMenuSeparator(position + Vector2.up * 40f);
                    break;
            }
        }
    }
}
