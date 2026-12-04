using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Action<UIElement> MaybeDrawMpStuff_DrawMpDeathOverlay = EngineAccess.Method<Action<UIElement>>(typeof(UIElement), "MaybeDrawMpStuff");

        public static void DrawMpDeathOverlay(UIElement uie)
        {
            int quad_index = UIManager.m_quad_index;
            Vector2 pos = uie.m_position;
            pos.y = -230f;
            pos.x = -610f;
            uie.DrawStringSmall(NetworkMatch.GetModeString(), pos, 0.75f, StringOffset.LEFT, UIManager.m_col_ui5, 1f);
            pos.y += 25f;
            uie.DrawStringSmall(GameplayManager.Level.DisplayName, pos, 0.5f, StringOffset.LEFT, UIManager.m_col_ui1, 1f);
            MaybeDrawMpStuff_DrawMpDeathOverlay(uie);
            pos.x = 0f;
            pos.y = 0f;
            bool flag = GameManager.m_local_player.c_player_ship.m_dead_timer < 0f;
            bool showing_auto_timer = false;
            if (GameManager.m_local_player.c_player_ship.m_dead_timer < 3f && GameManager.m_local_player.c_player_ship.m_dead_timer >= 0f && !MPDeathReview_PatchShowMpScoreboard.PatchShowMpScoreboard(GameplayManager.ShowMpScoreboard))
            {
                int num = (int)GameManager.m_local_player.c_player_ship.m_dead_timer;
                float num2 = GameManager.m_local_player.c_player_ship.m_dead_timer - (float)num;
                Color c = Color.Lerp(UIManager.m_col_ui0, UIManager.m_col_ui7, num2 * 1.1f);
                uie.DrawDigitsVariable(pos, num + 1, 1.5f + num2 * 0.1f, StringOffset.CENTER, c, num2 * ((!UIElement.ReadyToRespawn) ? 0.3f : 1f) * uie.m_alpha);
                showing_auto_timer = true;
            }
            else if (flag && !UIElement.ReadyToRespawn && UIElement.RespawnTimer >= 0f && !MPDeathReview_PatchShowMpScoreboard.PatchShowMpScoreboard(GameplayManager.ShowMpScoreboard))
            {
                int num3 = (int)UIElement.RespawnTimer;
                float num4 = UIElement.RespawnTimer - (float)num3;
                Color c2 = Color.Lerp(UIManager.m_col_hi0, UIManager.m_col_hi7, num4 * 1.1f);
                uie.DrawDigitsVariable(pos, num3 + 1, 1.5f + num4 * 0.1f, StringOffset.CENTER, c2, num4 * uie.m_alpha);
            }
            pos.y += 165f;
            if (GameManager.m_local_player.c_player_ship.m_dead_timer > 0f || !UIElement.ReadyToRespawn)
            {
                uie.DrawMpOverlayLoadout(pos, true, NetworkMatch.m_force_loadout != 1, flag, showing_auto_timer);
            }
            pos.x = 510f;
            pos.y = -230f;
            uie.DrawMpMiniScoreboard(ref pos);
            pos.x += 100f;
            pos.y += 20f;
            uie.DrawRecentKillsMP(pos);
            pos.x = 430f;
            pos.y = -270f;
            uie.DrawPing(pos);
            UIManager.PreviousQuadsBrighten(quad_index, 1.5f);
        }
    }
}
