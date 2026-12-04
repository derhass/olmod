using System.Reflection;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod {
    // ADVANCED GRAPHICS OPTIONS.  Both menu methods are replaced wholesale,
    // because the engine paginates by a hardcoded 2 and a page cannot be added
    // from the outside.  Only one replacement can exist, so every added page
    // comes through here, and the menu lives in Core/Menus/ with the other
    // option screens rather than inside whichever feature happened to add a page.
    // Pages 0 and 1 are the engine's own; page 2 is drawn and handled by
    // GpuPerformance.cs, so that a feature's settings and its UI stay in one
    // file and this only paginates.

    class Menus_UIElement_DrawGraphicsAdvancedMenu
    {
        const int PAGES = 4;

        internal static bool DrawGraphicsAdvancedMenu(UIElement __instance)
        {
            UIManager.ui_bg_dark = true;
            Vector2 position = __instance.m_position;
            __instance.DrawMenuBG();
            UIElement.ToolTipActive = false;
            position.y = UIManager.UI_TOP + 20f;
            __instance.DrawHeaderMedium(position, Loc.LS("ADVANCED GRAPHICS OPTIONS"));
            switch (MenuManager.m_menu_micro_state)
            {
                case 0:
                    position.y += 40f;
                    __instance.DrawSmallHeader1(position, Loc.LS("FULL-SCREEN EFFECTS"), 250f);
                    position.y = -232.5f;
                    __instance.DrawMenuSeparator(position - Vector2.up * 40f);
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("ANISOTROPIC FILTER"), position, 2, MenuManager.GetToggleSetting(MenuManager.gfx_ani_filter), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("AMBIENT OCCLUSION"), position, 3, MenuManager.GetToggleSetting(MenuManager.gfx_ssao), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("ANTI-ALIASING"), position, 4, MenuManager.GetAntiAliasing(), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("BLOOM"), position, 5, MenuManager.GetBloom(), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("POST-PROCESSING"), position, 6, MenuManager.GetPostProcessing(), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("SCREEN-SPACE REFLECTIONS"), position, 7, MenuManager.GetToggleSetting(MenuManager.gfx_ssr), string.Empty);
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("LENS FLARES"), position, 1, MenuManager.GetToggleSetting(MenuManager.gfx_lens_flare), (!GameplayManager.VRActive) ? string.Empty : Loc.LS("LENS FLARES DON'T WORK IN VR.  PLEASE DISABLE MANUALLY."));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("TEXTURE RESOLUTION"), position, 0, MenuManager.GetTextureLevel(), string.Empty);
                    break;
                case 1:
                    position.y += 40f;
                    __instance.DrawSmallHeader1(position, Loc.LS("CUSTOM OPTIMIZATIONS"), 250f);
                    position.y = -232.5f;
                    __instance.DrawMenuSeparator(position - Vector2.up * 40f);
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("POWERUP LIGHT FADING"), position, 5, MenuManager.GetLightPowerupFade(), Loc.LS("POWERUP-CREATED LIGHTS FADE AT A DISTANCE"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("DISTANCE LIGHT FADING"), position, 3, MenuManager.GetToggleSetting(MenuManager.gfx_light_distance_fade), Loc.LS("LEVEL LIGHTS FADE AWAY AT A DISTANCE AND OFF-SCREEN"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("REDUCED SHADERS"), position, 7, MenuManager.GetToggleSetting(MenuManager.gfx_shaders_simpler), Loc.LS("USES ALTERNATE DISTORTION AND ROBOT SHADER (GAME RESTART REQUIRED)"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("REDUCED SHADOW LIGHTS"), position, 2, MenuManager.GetToggleSetting(MenuManager.gfx_reduced_shadows), Loc.LS("CHANGES SOME LEVEL LIGHTS TO NON-SHADOW-CASTING (LEVEL RESTART REQUIRED)"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("LIGHT RANGE"), position, 4, MenuManager.GetGFXReduction(MenuManager.gfx_light_reduced_range), Loc.LS("ALL LEVEL LIGHTS HAVE A SLIGHTLY SMALLER RANGE (LEVEL RESTART REQUIRED)"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("PARTICLE COUNT"), position, 6, MenuManager.GetGFXReduction(MenuManager.gfx_particles_reduced), Loc.LS("REDUCES COUNT OF MOST TYPES OF PARTICLES (GAME RESTART REQUIRED)"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("ROBOT EXPLOSIONS"), position, 1, MenuManager.GetGFXReduction(MenuManager.gfx_explosions_reduced), Loc.LS("AFFECTS AMOUNT OF DEBRIS AND SOME PARTICLE TYPES FROM EXPLOSIONS"));
                    position.y += 62f;
                    __instance.SelectAndDrawStringOptionItem(Loc.LS("EFFECTS LIGHTING"), position, 0, MenuManager.GetFXLighting(), Loc.LS("AFFECTS LIGHTS FOR PROJECTILES AND OTHER DYNAMIC LIGHTS"));
                    break;
                case 2:
                    position.y += 40f;
                    __instance.DrawSmallHeader1(position, Loc.LS("QUALITY SETTINGS"), 250f);
                    position.y = -232.5f;
                    __instance.DrawMenuSeparator(position - Vector2.up * 40f);
                    GfxQualitySettings.DrawPage(__instance, ref position);
                    break;
                case 3:
                    position.y += 40f;
                    __instance.DrawSmallHeader1(position, Loc.LS("PERFORMANCE"), 250f);
                    position.y = -232.5f;
                    __instance.DrawMenuSeparator(position - Vector2.up * 40f);
                    GpuPerf.DrawPage(__instance, ref position);
                    position.y += 62f;
                    ImpactMarks.DrawOption(__instance, position);
                    position.y += 62f;
                    Perf.FramePacer.DrawOption(__instance, position);
                    break;
            }
            position.y = -232.5f + 7f * 62f; // bottom row of the full pages, so the separator and page controls sit at the same height on every page
            __instance.DrawMenuSeparator(position + Vector2.up * 40f);
            __instance.DrawMenuToolTip(position + Vector2.up * 40f);
            __instance.DrawPageControls(position + Vector2.up * 85f,
                string.Format(Loc.LS("PAGE {0} OF {1}"), MenuManager.m_menu_micro_state + 1, PAGES),
                true, true, false, false, 420, 302);
            position.x = 0f;
            position.y = UIManager.UI_BOTTOM - 30f;
            __instance.SelectAndDrawItem(Loc.LS("BACK"), position, 100, false);
            __instance.MaybeShowMpStatus();
            return false;
        }
    }

    class Menus_MenuManager_GraphicsAdvancedUpdate
    {
        const int PAGES = 4;

        private static readonly MethodInfo _GoBack = AccessTools.Method(typeof(MenuManager), "GoBack");
        private static readonly MethodInfo _PlayHighlightSound = AccessTools.Method(typeof(MenuManager), "PlayHighlightSound");
        private static readonly FieldInfo _m_menu_state_timer = AccessTools.Field(typeof(MenuManager), "m_menu_state_timer");

        static void GoBack()
        {
            _GoBack.Invoke(null, null);
            UIManager.DestroyAll();
            MenuManager.PlaySelectSound();
        }

        internal static bool GraphicsAdvancedUpdate()
        {
            MenuManager.UpdateMPStatus();
            UIManager.MouseSelectUpdate();
            switch (MenuManager.m_menu_sub_state)
            {
                case MenuSubState.INIT:
                    if ((float)_m_menu_state_timer.GetValue(null) > 0.25f)
                    {
                        UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, UIElementType.GRAPHICS_ADVANCED_MENU);
                        MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                        MenuManager.SetDefaultSelection(0);
                        MenuManager.m_menu_micro_state = 0;
                    }
                    break;
                case MenuSubState.ACTIVE:
                    UIManager.ControllerMenu();
                    if (Controls.JustPressed(CCInput.MENU_SECONDARY))
                    {
                        MenuManager.m_mp_status_minimized = !MenuManager.m_mp_status_minimized;
                        MenuManager.PlayCycleSound();
                    }
                    if (Controls.JustPressed(CCInput.MENU_PGUP) || (UIManager.PushedSelect() && UIManager.m_menu_selection == 198))
                    {
                        _PlayHighlightSound.Invoke(null, new object[] { 0.4f, 0.05f });
                        MenuManager.UIPulse();
                        MenuManager.m_menu_micro_state = (MenuManager.m_menu_micro_state + PAGES - 1) % PAGES;
                        break;
                    }
                    if (Controls.JustPressed(CCInput.MENU_PGDN) || (UIManager.PushedSelect() && UIManager.m_menu_selection == 199))
                    {
                        _PlayHighlightSound.Invoke(null, new object[] { 0.4f, 0.05f });
                        MenuManager.UIPulse();
                        MenuManager.m_menu_micro_state = (MenuManager.m_menu_micro_state + 1) % PAGES;
                        break;
                    }
                    if (UIManager.PushedSelect(100) || (MenuManager.option_dir && UIManager.PushedDir()))
                    {
                        MenuManager.MaybeReverseOption();
                        switch (MenuManager.m_menu_micro_state)
                        {
                            case 0:
                                switch (UIManager.m_menu_selection)
                                {
                                    case 0:
                                        MenuManager.gfx_tex_level = (MenuManager.gfx_tex_level + 3 + UIManager.m_select_dir) % 3;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetTextureLevel(MenuManager.gfx_tex_level);
                                        break;
                                    case 1:
                                        MenuManager.gfx_lens_flare = (MenuManager.gfx_lens_flare + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 2:
                                        MenuManager.gfx_ani_filter = (MenuManager.gfx_ani_filter + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetAniFilter(MenuManager.gfx_ani_filter == 1);
                                        break;
                                    case 3:
                                        MenuManager.gfx_ssao = (MenuManager.gfx_ssao + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 4:
                                        MenuManager.gfx_smaa = (MenuManager.gfx_smaa + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 5:
                                        MenuManager.gfx_bloom = (MenuManager.gfx_bloom + 3 + UIManager.m_select_dir) % 3;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 6:
                                        MenuManager.gfx_post = (MenuManager.gfx_post + 4 + UIManager.m_select_dir) % 4;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 7:
                                        MenuManager.gfx_ssr = (MenuManager.gfx_ssr + 1) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        MenuManager.SetCameraGraphics();
                                        break;
                                    case 100:
                                        GoBack();
                                        break;
                                }
                                break;
                            case 1:
                                switch (UIManager.m_menu_selection)
                                {
                                    case 0:
                                        MenuManager.gfx_fx_lighting = (MenuManager.gfx_fx_lighting + 3 + UIManager.m_select_dir) % 3;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 1:
                                        MenuManager.gfx_explosions_reduced = (MenuManager.gfx_explosions_reduced + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 2:
                                        MenuManager.gfx_reduced_shadows = (MenuManager.gfx_reduced_shadows + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 3:
                                        MenuManager.gfx_light_distance_fade = (MenuManager.gfx_light_distance_fade + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 4:
                                        MenuManager.gfx_light_reduced_range = (MenuManager.gfx_light_reduced_range + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 5:
                                        MenuManager.gfx_light_powerup_fade = (MenuManager.gfx_light_powerup_fade + 3 + UIManager.m_select_dir) % 3;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 6:
                                        MenuManager.gfx_particles_reduced = (MenuManager.gfx_particles_reduced + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 7:
                                        MenuManager.gfx_shaders_simpler = (MenuManager.gfx_shaders_simpler + 2 + UIManager.m_select_dir) % 2;
                                        MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                                        break;
                                    case 100:
                                        GoBack();
                                        break;
                                }
                                break;
                            case 2:
                                if (UIManager.m_menu_selection == 100)
                                {
                                    GoBack();
                                    break;
                                }
                                GfxQualitySettings.HandleSelection(UIManager.m_menu_selection);
                                break;
                            case 3:
                                if (UIManager.m_menu_selection == 100)
                                {
                                    GoBack();
                                    break;
                                }
                                GpuPerf.HandleSelection(UIManager.m_menu_selection);
                                ImpactMarks.HandleSelection(UIManager.m_menu_selection);
                                Perf.FramePacer.HandleSelection(UIManager.m_menu_selection);
                                break;
                        }
                    }
                    MenuManager.UnReverseOption();
                    break;
            }
            return false;
        }
    }
}
