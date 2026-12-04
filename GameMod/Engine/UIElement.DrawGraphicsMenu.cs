using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Func<UIElement, int, string> DrawGraphicsMenu_GetShadowQualityName = EngineAccess.Method<Func<UIElement, int, string>>(typeof(UIElement), "GetShadowQualityName");
        static readonly Func<UIElement, int, string> DrawGraphicsMenu_GetGraphicsQualityName = EngineAccess.Method<Func<UIElement, int, string>>(typeof(UIElement), "GetGraphicsQualityName");

        public static void DrawGraphicsMenu(UIElement uie)
        {
            UIManager.ui_bg_dark = true;
            Vector2 position = uie.m_position;
            uie.DrawMenuBG();
            UIElement.ToolTipActive = false;
            uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 19f), Loc.LS("GRAPHICS OPTIONS"));
            position.y -= 55f;
            if (Display.displays.Length > 1)
            {
                position.y -= 248f;
            }
            else
            {
                position.y -= 217f;
            }
            uie.DrawMenuSeparator(position - Vector2.up * 40f);
            uie.SelectAndDrawStringOptionItem(Loc.LS("V-SYNC"), position, 0, MenuManager.GetVSyncSetting(MenuManager.gfx_vsync), Loc.LS("SYNC GAME DRAWING TO MONITOR REFRESH RATE"));
            FramerateLimiter.DrawFrameLimiterSlider(uie, ref position);
            position.y += 62f;
            if (GameplayManager.VRActive)
            {
                uie.DrawStringSmall(Loc.LS("CANNOT CHANGE FOV IN VR"), position, 0.75f, StringOffset.CENTER, UIManager.m_col_ub2, 1f);
            }
            else
            {
                uie.SelectAndDrawStringOptionItem(Loc.LS("FIELD OF VIEW"), position, 1, MenuManager.GetFOV(), Loc.LS("VERTICAL FIELD OF VIEW (GETS SCALED SLIGHTLY IF ASPECT RATIO IS NOT 16:9)"));
            }
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("BRIGHTNESS"), position, 8, MenuManager.GetBrightness(), Loc.LS("SHIP HAS BOTH FLARES AND A HEADLIGHT, SO USE SOME RESTRAINT"));
            position.y += 62f;
            uie.SelectAndDrawStringOptionItem(Loc.LS("DISPLAY MODE"), position, 7, (!Screen.fullScreen) ? Loc.LS("WINDOWED") : Loc.LS("FULL SCREEN"), string.Empty);
            if (Display.displays.Length > 1)
            {
                position.y += 62f;
                uie.SelectAndDrawStringOptionItem(Loc.LS("DISPLAY (REQUIRES RESTART)"), position, 2, Loc.LS("DISPLAY") + " " + (MenuManager.opt_display_num + 1), string.Empty);
            }
            position.y += 62f;
            if (MenuManager.m_enable_all_graphics_settings)
            {
                string text = MenuManager.m_resolution_width + " x " + MenuManager.m_resolution_height;
                if (!MenuManager.IsAvailableResolution())
                {
                    text = text + " (" + Loc.LS("CUSTOM") + ")";
                }
                string s;
                string tool_tip;
                if (GameplayManager.VRActive)
                {
                    s = Loc.LS("MONITOR RESOLUTION");
                    tool_tip = Loc.LS("IN VR AFFECTS ONLY THE MONITOR.  IT IS NOT POSSIBLE TO CHANGE THE HEADSET RESOLUTION.");
                }
                else if (Screen.fullScreen)
                {
                    s = Loc.LS("RESOLUTION");
                    tool_tip = Loc.LS("CHANGE THE FULLSCREEN RESOLUTION");
                }
                else
                {
                    s = Loc.LS("WINDOW SIZE");
                    tool_tip = Loc.LS("CHANGE THE SIZE OF THE GAME WINDOW");
                }
                uie.SelectAndDrawStringOptionItem(s, position, 4, text, tool_tip);
                position.y += 62f;
                uie.SelectAndDrawItem(Loc.LS("APPLY RESOLUTION"), position, 5, !MenuManager.ResolutionIsDifferent());
            }
            if (!MenuManager.m_enable_all_graphics_settings)
            {
                if (Platform.EnhancedMode)
                {
                    position.y += 62f;
                    uie.SelectAndDrawStringOptionItem(Loc.LS("GRAPHICS MODE"), position, 6, DrawGraphicsMenu_GetGraphicsQualityName(uie, MenuManager.gfx_graphics_quality), Loc.LS("CHOOSE ENHANCED QUALITY OR ENHANCED SPEED"));
                }
            }
            else
            {
                position.y += 62f;
                uie.SelectAndDrawStringOptionItem(Loc.LS("SHADOW SETTINGS"), position, 6, DrawGraphicsMenu_GetShadowQualityName(uie, MenuManager.gfx_shadow_quality), Loc.LS("SHADOW RESOLUTION AND SHADOW DRAW DISTANCE (GAME RESTART REQUIRED)"));
                position.y += 62f;
                uie.SelectAndDrawItem(Loc.LS("ADVANCED OPTIONS"), position, 10, false);
            }
            uie.DrawMenuSeparator(position + Vector2.up * 40f);
            uie.DrawMenuToolTip(position + Vector2.up * 40f);
            position.x = 0f;
            position.y = UIManager.UI_BOTTOM - 30f;
            uie.SelectAndDrawItem(Loc.LS("BACK"), position, 100, false);
            uie.MaybeShowMpStatus();
        }
    }
}
