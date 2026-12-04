using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Func<UIElement, Player> LocalPlayer = EngineAccess.Method<Func<UIElement, Player>>(typeof(UIElement), "get_LocalPlayer");
        static readonly Func<UIElement, string, float> getAlphaEyeGaze = EngineAccess.Method<Func<UIElement, string, float>>(typeof(UIElement), "getAlphaEyeGaze");
        static readonly Action<UIElement, float> DrawSpeedrunTimers = EngineAccess.Method<Action<UIElement, float>>(typeof(UIElement), "DrawSpeedrunTimers");
        static readonly Action<UIElement, Vector2> DrawXPTotalSmall = EngineAccess.Method<Action<UIElement, Vector2>>(typeof(UIElement), "DrawXPTotalSmall");
        static readonly Action<UIElement, Vector2> DrawMpScoreboardRaw = EngineAccess.Method<Action<UIElement, Vector2>>(typeof(UIElement), "DrawMpScoreboardRaw");
        static readonly Func<UIElement, int> m_gwidth = EngineAccess.Getter<UIElement, int>("m_gwidth");

        public static void DrawHUD(UIElement uie)
        {
            if (GameplayManager.m_gameplay_state == GameplayState.EXIT || (bool)GameManager.m_player_ship.m_dying || GameManager.m_local_player.m_spectator || GameManager.m_local_player.m_pregame)
            {
                return;
            }
            float alpha = uie.m_alpha;
            PlayerShip player_ship = GameManager.m_player_ship;
            if ((bool)player_ship.m_dying)
            {
                uie.m_alpha = 0f;
            }
            else
            {
                uie.m_alpha *= UIElement.HUD_ALPHA;
            }
            if (GameplayManager.ShowHud)
            {
                uie.DrawMessages();
                DrawSpeedrunTimers(uie, 0f);
                uie.DrawHUDCountdown();
                float alpha2 = uie.m_alpha;
                float alpha3 = Mathf.Min(getAlphaEyeGaze(uie, "lowercenter"), alpha2);
                if (LocalPlayer(uie).m_hitpoints_recent <= (float)LocalPlayer(uie).m_hitpoints + 0.1f)
                {
                    uie.m_alpha = alpha3;
                }
                Vector2 vector = default(Vector2);
                vector.x = 0f;
                vector.y = UIManager.UI_TOP - 128f;
                uie.DrawHUDArmor(vector);
                uie.m_alpha = alpha3;
                vector.y += 35f;
                uie.DrawHUDEnergyAmmo(vector);
                vector.y += 70f;
                uie.DrawHUDIndicators(vector);
                if (GameManager.m_display_fps && player_ship.m_lock_flash <= 0f)
                {
                    vector.y -= 165f;
                    UIElement.average_fps = FrameTime.CalculateFPS();
                    uie.DrawStringSmall("FPS: " + (int)UIElement.average_fps, vector, 0.5f, StringOffset.CENTER, UIManager.m_col_ui4, 1f);
                    if ((float)LocalPlayer(uie).m_hitpoints < 0f)
                    {
                        vector.y -= 30f;
                        uie.DrawStringSmall("Hits: " + (int)(float)LocalPlayer(uie).m_hitpoints, vector, 0.5f, StringOffset.CENTER, UIManager.m_col_ui4, 1f);
                    }
                }
                uie.m_alpha = alpha2;
                if (player_ship.m_lock_flash > 0f)
                {
                    vector.y -= 175f;
                    Color color = Color.Lerp(UIManager.m_col_hi5, UIManager.m_col_em6, UnityEngine.Random.value * UIElement.FLICKER);
                    color.a = uie.m_alpha * player_ship.m_lock_flash;
                    UIManager.DrawQuadBarHorizontal(vector, 14f, 14f, 55f, color, 8);
                    vector.x -= 2f;
                    uie.DrawStringSmall(Loc.LS("!LOCK!"), vector, 0.6f, StringOffset.CENTER, color, player_ship.m_lock_flash);
                }
                vector.y = UIManager.UI_TOP - 128f;
                vector.x = ((MenuManager.opt_hud_weapons != 0) ? (-448f) : 448f);
                alpha2 = uie.m_alpha;
                uie.m_alpha = Mathf.Min(getAlphaEyeGaze(uie, (MenuManager.opt_hud_weapons != 0) ? "lowerleft" : "lowerright"), alpha2);
                uie.DrawHUDPrimaryWeapon(vector);
                uie.m_alpha = alpha2;
                vector.x = ((MenuManager.opt_hud_weapons != 0) ? 448f : (-448f));
                alpha2 = uie.m_alpha;
                uie.m_alpha = Mathf.Min(getAlphaEyeGaze(uie, (MenuManager.opt_hud_weapons != 0) ? "lowerright" : "lowerleft"), alpha2);
                uie.DrawHUDSecondaryWeapon(vector);
                uie.m_alpha = alpha2;
                if (!MPDeathReview_PatchShowMpScoreboard.PatchShowMpScoreboard(GameplayManager.ShowMpScoreboard))
                {
                    vector.y = UIManager.UI_TOP + 128f + (float)(MenuManager.opt_speedrun_timers ? 50 : 0);
                    vector.x = -448f;
                    uie.DrawGuidebotWheel(vector);
                    int quad_index = UIManager.m_quad_index;
                    vector.x = 0f;
                    vector.y = UIManager.UI_BOTTOM + 128f;
                    uie.DrawHUDWeaponReticle(vector, LocalPlayer(uie).m_weapon_type);
                    uie.DrawHUDMissileReticle(vector, 1f);
                    uie.DrawHUDDamageIndicators(vector);
                    if (MenuManager.opt_hud_reticle == 0)
                    {
                        vector.x = ((MenuManager.opt_hud_weapons != 0) ? (-200f) : 200f);
                        Color color;
                        Color c;
                        if (LocalPlayer(uie).m_overdrive)
                        {
                            color = Color.Lerp(UIManager.m_col_overdrive0, UIManager.m_col_overdrive1, UnityEngine.Random.value * UIElement.FLICKER);
                            c = Color.Lerp(UIManager.m_col_overdrive2, UIManager.m_col_overdrive3, UnityEngine.Random.value * UIElement.FLICKER);
                        }
                        else
                        {
                            color = UIManager.m_col_ub1;
                            c = UIManager.m_col_ui2;
                        }
                        uie.DrawOutlineBackdrop(vector, 14f, 45f, color, 1);
                        if (LocalPlayer(uie).WeaponUsesAmmo())
                        {
                            vector.x -= 25f;
                            UIManager.DrawSpriteUI(vector, 0.15f, 0.15f, color, uie.m_alpha, 57);
                            vector.x += 50f;
                            uie.DrawDigitsThree(vector, LocalPlayer(uie).m_ammo, 0.75f, StringOffset.RIGHT, c, uie.m_alpha);
                            vector.x -= 25f;
                        }
                        else
                        {
                            vector.x -= 25f;
                            UIManager.DrawSpriteUI(vector, 0.15f, 0.15f, color, uie.m_alpha, 58);
                            vector.x += 50f;
                            uie.DrawDigitsThree(vector, (int)((float)LocalPlayer(uie).m_energy + 0.5f), 0.75f, StringOffset.RIGHT, c, uie.m_alpha);
                            vector.x -= 25f;
                        }
                        int missile_type = (int)LocalPlayer(uie).m_missile_type;
                        if (LocalPlayer(uie).m_missile_level.Length >= 0 && missile_type < LocalPlayer(uie).m_missile_level.Length)
                        {
                            color = UIManager.m_col_ub1;
                            c = UIManager.m_col_ui2;
                            vector.x = ((MenuManager.opt_hud_weapons != 0) ? 200f : (-200f));
                            uie.DrawOutlineBackdrop(vector, 14f, 45f, color, 1);
                            vector.x -= 25f;
                            UIManager.DrawSpriteUI(vector, 0.24f, 0.24f, color, uie.m_alpha, (int)(104 + LocalPlayer(uie).m_missile_type));
                            vector.x += 50f;
                            uie.DrawDigitsThree(vector, LocalPlayer(uie).m_missile_ammo[(int)LocalPlayer(uie).m_missile_type], 0.75f, StringOffset.RIGHT, c, uie.m_alpha);
                            vector.x -= 25f;
                        }
                    }
                    if (GameplayManager.VRActive)
                    {
                        float num = 0.75f;
                        if (LocalPlayer(uie).m_cloaked)
                        {
                            num *= 1f / Mathf.Max(0.2f, UIElement.HUD_ALPHA);
                        }
                        UIManager.PreviousQuadsAlpha(quad_index, num);
                    }
                    vector.x = 0f;
                    vector.y += 100f;
                    if (UIElement.WEAPON_SELECT_FLASH > 0f)
                    {
                        float a = 1f - Mathf.Pow(1f - UIElement.WEAPON_SELECT_FLASH, 7f);
                        Color color = Color.Lerp(UIManager.m_col_hi5, UIManager.m_col_hi6, UnityEngine.Random.Range(0f, 0.5f * UIElement.FLICKER));
                        color.a = a;
                        UIManager.DrawQuadBarHorizontal(vector, 16f, 16f, 340f, color, 13);
                        color = UIManager.m_col_black;
                        color.a = 1f - Mathf.Pow(1f - UIElement.WEAPON_SELECT_FLASH, 3f);
                        uie.DrawStringSmallOverrideAlpha(UIElement.WEAPON_SELECT_NAME, vector, 0.75f, StringOffset.CENTER, color, 360f);
                        UIElement.WEAPON_SELECT_FLASH -= RUtility.FRAMETIME_UI;
                    }
                    vector.y = UIManager.UI_TOP + 70f;
                    if (GameplayManager.IsChallengeMode && ChallengeManager.CountdownMode && GameManager.m_player_ship.m_wheel_select_state != WheelSelectState.GUIDEBOT)
                    {
                        if (!GameplayManager.Level.IsSecret || !ChallengeManager.m_upgrade_2_awarded)
                        {
                            vector.y = UIManager.UI_TOP + 70f;
                            vector.x = UIManager.UI_LEFT + 100f;
                            uie.DrawStringSmall(Loc.LS("TIME REMAINING"), vector, 0.4f, StringOffset.CENTER, UIManager.m_col_ui2, 1f);
                            Color color = UIManager.m_col_ui0;
                            color.a = uie.m_alpha;
                            UIManager.DrawQuadBarHorizontal(vector, 11f, 11f, 160f, color, 8);
                            vector.y += 35f;
                            float num2 = Mathf.Max(0f, (float)ChallengeManager.ChallengeModeTime - ((!GameplayManager.Level.IsSecret) ? 0f : ChallengeManager.CMSecretTimerOffset));
                            if (ChallengeManager.m_secret_level_quick_exit && !GameplayManager.Level.IsSecret)
                            {
                                num2 = 0f;
                            }
                            string s = RUtility.ConvertFloatToSeconds(num2);
                            color = UIManager.m_col_ui4;
                            if (num2 < 60f)
                            {
                                float num3 = 1.25f - num2 / 60f;
                                color = Color.Lerp(color, UIManager.m_col_em5, num3 * UnityEngine.Random.Range(0.5f, 0.5f + UIElement.FLICKER));
                            }
                            uie.DrawStringSmall(s, vector, 1f, StringOffset.CENTER, color, 1f);
                        }
                    }
                    else if (GameplayManager.ReactorShowHP && GameManager.m_player_ship.m_wheel_select_state != WheelSelectState.GUIDEBOT)
                    {
                        vector.y = UIManager.UI_TOP + 55f + (float)(MenuManager.opt_speedrun_timers ? 50 : 0);
                        vector.x = UIManager.UI_LEFT + 100f;
                        uie.DrawStringSmall(GameplayManager.ReactorName, vector, 0.4f, StringOffset.CENTER, UIManager.m_col_hi2, 1f);
                        vector.y += 15f;
                        Color color = UIManager.m_col_hi2;
                        color.a = uie.m_alpha;
                        UIManager.DrawQuadBarHorizontal(vector, 8f, 8f, 166f, color, 8);
                        float num4 = 88f * GameplayManager.ReactorHPPct;
                        vector.x -= 88f - num4;
                        UIManager.DrawQuadUIInner(vector, num4, 10f, UIManager.m_col_hi1, uie.m_alpha * UnityEngine.Random.Range(0.2f, 0.25f), 22, 0.98f);
                        color = Color.Lerp(UIManager.m_col_em4, UIManager.m_col_em5, UnityEngine.Random.value * UIElement.FLICKER);
                        UIManager.DrawQuadUIInner(vector, num4, 4f, color, uie.m_alpha, 11, 0.75f);
                    }
                    else if (LevelCustomInfo.Objective == LevelCustomInfo.ObjectiveType.ALIEN_WARP && LevelCustomInfo.CustomCount < LevelCustomInfo.OriginalCount)
                    {
                        UIElement.ALIEN_CORE_FLASH = ((!(UIElement.ALIEN_CORE_FLASH > 0f)) ? 0f : (UIElement.ALIEN_CORE_FLASH - RUtility.FRAMETIME_UI));
                        float num5 = uie.m_alpha * ((LevelCustomInfo.CustomCount != 0) ? 1f : UIElement.ALIEN_CORE_FLASH);
                        Color color = Color.Lerp(UIManager.m_col_ui4, UIManager.m_col_hi7, UIElement.ALIEN_CORE_FLASH);
                        color.a = num5;
                        vector.y = UIManager.UI_TOP + 86f;
                        vector.x = UIManager.UI_LEFT + 100f;
                        uie.DrawStringSmall(Loc.LS("CORES REMAINING"), vector - Vector2.right * 94f, 0.4f, StringOffset.LEFT, color, num5);
                        color = Color.Lerp(UIManager.m_col_ui0, UIManager.m_col_hi6, UIElement.ALIEN_CORE_FLASH);
                        color.a = num5;
                        UIManager.DrawQuadBarHorizontal(vector, 12f, 12f, 170f, color, 8);
                        if (UIElement.ALIEN_CORE_FLASH > 0f)
                        {
                            color = UIManager.m_col_hi6;
                            color.a = UIElement.ALIEN_CORE_FLASH;
                            UIManager.DrawQuadBarHorizontal(vector, 15f, 15f, 170f, color, 7);
                        }
                        color = Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_hi7, UIElement.ALIEN_CORE_FLASH);
                        uie.DrawDigitsVariable(vector + Vector2.right * 87f, LevelCustomInfo.CustomCount, 0.45f, StringOffset.RIGHT, color, num5);
                    }
                    alpha2 = uie.m_alpha;
                    uie.m_alpha = Mathf.Min(getAlphaEyeGaze(uie, "upperleft"), alpha2);
                    if (Robot.GuidebotAlive && GameManager.m_player_ship.m_wheel_select_state != WheelSelectState.GUIDEBOT && !GameplayManager.IsChallengeMode)
                    {
                        float guidebotFadeAmt = Robot.GuidebotFadeAmt;
                        vector.y = UIManager.UI_TOP + ((!GameplayManager.ReactorShowHP) ? 55f : 95f) + (float)(MenuManager.opt_speedrun_timers ? 50 : 0);
                        vector.x = UIManager.UI_LEFT + 100f;
                        uie.DrawStringSmall(Loc.LS("HOLOGUIDE STATUS"), vector, 0.4f, StringOffset.CENTER, UIManager.m_col_ui0, guidebotFadeAmt);
                        vector.y += 17f;
                        Color color = UIManager.m_col_ub1;
                        Color col_ui = UIManager.m_col_ui0;
                        if (Robot.AI_guidebot_submode == AIGuidebotSubmodeType.WANDER_NEAR_PLAYER && Robot.m_guidebot_wander_timer < 4f && Robot.m_guidebot_wander_timer > 0f)
                        {
                            col_ui *= 1f + 2f * Robot.m_guidebot_wander_timer / 2f;
                            color.r *= 1f + 2f * Robot.m_guidebot_wander_timer / 2f;
                            color.g *= 1f + 2f * Robot.m_guidebot_wander_timer / 2f;
                            color.b *= 1f + 2f * Robot.m_guidebot_wander_timer / 2f;
                        }
                        color.a = uie.m_alpha * guidebotFadeAmt;
                        UIManager.DrawQuadBarHorizontal(vector, 8f, 8f, 166f, color, 8);
                        uie.DrawStringSmall(Robot.GuidebotStatusString, vector, 0.3f, StringOffset.CENTER, col_ui, guidebotFadeAmt, 166f);
                        if (GameManager.m_player_ship.AwaitingGuidebotCommand)
                        {
                            vector.y += 17f;
                            vector.x -= 80f;
                            for (int i = 0; i < 8; i++)
                            {
                                uie.DrawStringSmall(PlayerShip.GuidebotCommandStrings[i], vector, 0.3f, StringOffset.LEFT, UIManager.m_col_ub1, guidebotFadeAmt, m_gwidth(uie));
                                vector.y += 14f;
                            }
                        }
                    }
                    uie.m_alpha = alpha2;
                    vector.y = UIManager.UI_TOP + 70f;
                    vector.x = UIManager.UI_RIGHT - 20f;
                    alpha2 = uie.m_alpha;
                    uie.m_alpha = Mathf.Min(getAlphaEyeGaze(uie, "upperright"), alpha2);
                    if (!GameplayManager.IsMultiplayerActive)
                    {
                        DrawXPTotalSmall(uie, vector);
                    }
                    vector.y += 26f;
                    vector.x -= 89f;
                    uie.DrawHUDScoreInfo(vector);
                    uie.m_alpha = alpha2;
                }
                else
                {
                    vector.y = -350f;
                    vector.x = 0f;
                    uie.DrawStringSmall(NetworkMatch.GetModeString(), vector, 0.75f, StringOffset.CENTER, UIManager.m_col_ui5, 1f);
                    vector.y += 25f;
                    uie.DrawStringSmall(GameplayManager.Level.DisplayName, vector, 0.5f, StringOffset.CENTER, UIManager.m_col_ui1, 1f);
                    vector.y += 35f;
                    DrawMpScoreboardRaw(uie, vector);
                }
            }
            uie.m_alpha = alpha;
        }
    }
}
