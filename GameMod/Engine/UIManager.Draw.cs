using System;
using GameMod.Core;
using GameMod.Replay;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIManagerOverride
    {
        static readonly Func<UnityRenderLayer> Draw_GetUrlDrawing = EngineAccess.StaticGetter<UnityRenderLayer>(typeof(UIManager), "m_url_drawing");
        static readonly Action<UnityRenderLayer> Draw_SetUrlDrawing = EngineAccess.StaticSetter<UnityRenderLayer>(typeof(UIManager), "m_url_drawing");
        static readonly Func<bool> Draw_GetOverlayShowBars = EngineAccess.StaticGetter<bool>(typeof(UIManager), "m_overlay_show_bars");

        public static void Draw()
        {
            UIManager.ResetSelectionList();
            UIElement.SliderValid = false;
            UIManager.StartDrawing(UIManager.url[2], true, 5f);
            UIManager.DrawOverlay();
            UIManager.EndDrawing();
            UIManager.url[1].m_quad_index = 0;
            UIManager.StartDrawing(UIManager.url[0]);
            if (GameplayManager.AutomapActive)
            {
                UIManager.ui_bg_dark = GameplayManager.m_automap.m_automap_state != Automap.AutomapState.ACTIVE;
            }
            else
            {
                UIManager.ui_bg_dark = GameManager.m_game_state != GameManager.GameState.GAMEPLAY || GameplayManager.GamePaused;
            }
            if (UIManager.ui_bg_dark)
            {
                if (GameplayManager.IsMultiplayerActive && GameplayManager.LevelIsLoaded && GameManager.m_local_player.isLocalPlayer)
                {
                    UIManager.ui_bg_fade = Mathf.Min(0.6f, UIManager.ui_bg_fade + RUtility.FRAMETIME_UI * 4f);
                }
                else
                {
                    UIManager.ui_bg_fade = Mathf.Min(1f, UIManager.ui_bg_fade + RUtility.FRAMETIME_UI * 4f);
                }
            }
            else if (GameManager.m_player_ship.m_wheel_select_state != WheelSelectState.NONE)
            {
                UIManager.ui_bg_fade = Mathf.Min(0.6f, UIManager.ui_bg_fade + RUtility.FRAMETIME_UI * 4f);
            }
            else
            {
                UIManager.ui_bg_fade = Mathf.Max(0f, UIManager.ui_bg_fade - RUtility.FRAMETIME_UI * 4f);
            }
            if (GameplayManager.AutomapActive)
            {
                GameplayManager.m_automap.m_map_camera.MaybeUpdateHighlight(1f - UIManager.ui_bg_fade);
            }
            float num = Mathf.Max(UIManager.ui_bg_fade, 1f - UIManager.ui_dying_black_out);
            GameManager.m_viewer.MaybeUpdateHighlight(1f - num);
            MenuManager.option_dir = false;
            UIElement.FLICKER = UIManager.m_flicker_amt[MenuManager.opt_hud_flicker];
            if (GameplayManager.IsMultiplayerActive)
            {
                UIElement.RespawnTimer -= RUtility.FRAMETIME_UI;
                for (int i = 0; i < UIManager.m_num_elements; i++)
                {
                    UIManager.m_ui_element[UIManager.m_sorter[i]].Draw();
                }
                if (!GameManager.m_player_ship.m_dying || GameManager.m_player_ship.m_player_died_due_to_timer || UIManager.ui_blocker_active || NetworkMatch.GetMatchState() == MatchState.SCOREBOARD)
                {
                    UIManager.DrawFullScreenEffects();
                }
            }
            else if (GameplayManager.m_gameplay_state != GameplayState.EXIT && (!GameManager.m_player_ship.m_dying || GameManager.m_player_ship.m_player_died_due_to_timer))
            {
                for (int j = 0; j < UIManager.m_num_elements; j++)
                {
                    UIManager.m_ui_element[UIManager.m_sorter[j]].Draw();
                }
                UIManager.DrawFullScreenEffects();
            }
            UIManager.EndDrawing();
            Draw_SetUrlDrawing(UIManager.url[1]);
            UIManager.m_quad_index = Draw_GetUrlDrawing().m_quad_index;
            UIManager.EndDrawing();
            UIManager.StartDrawing(UIManager.url[3], true, 0f);
            if (GameplayManager.IsMultiplayerActive && !Draw_GetOverlayShowBars())
            {
                UIManager.DrawMultiplayerNames();
            }
            Debugging.DrawSegmentNums();
            Hud.DrawNameplates();
            UIManager.EndDrawing();
        }
    }
}
