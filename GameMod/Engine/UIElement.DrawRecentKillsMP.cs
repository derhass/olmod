using System;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        static readonly Action<UIElement, Vector2> DrawRecentKillsMP_SetTempPos = EngineAccess.Setter<UIElement, Vector2>("temp_pos");

        public static void DrawRecentKillsMP(UIElement uie, Vector2 pos)
        {
            int num = GameplayManager.RecentKillNames.Length;
            for (int i = 0; i < num; i++)
            {
                if (GameplayManager.RecentKillTimer[i] > 0f && GameplayManager.RecentKillNames[i] != string.Empty)
                {
                    int num2 = GameplayManager.RecentKillBonus[i] / 256;
                    int mpmc = GameplayManager.RecentKillBonus[i] - num2 * 256;
                    float num3 = Mathf.Clamp01(GameplayManager.RecentKillTimer[i] - 1.8f);
                    Color messageColor = MPColoredPlayerNames.MaybeReplaceVictimColor(MPTeams_UIElement_DrawRecentKillsMP.GetMessageColor(uie, (MpMessageColor)mpmc, num3), i);
                    Color messageColor2 = MPColoredPlayerNames.MaybeReplaceKillerColor(MPTeams_UIElement_DrawRecentKillsMP.GetMessageColor(uie, (MpMessageColor)num2, num3), i);
                    Color color = Color.Lerp(UIManager.m_col_ui0, UIManager.m_col_ui3, num3);
                    if (i == 0)
                    {
                        float num4 = ((!(UIElement.CM_KILL_FLASH > 0f)) ? 1f : (1f + UIElement.CM_KILL_FLASH));
                        messageColor.r *= num4;
                        messageColor.g *= num4;
                        messageColor.b *= num4;
                        messageColor2.r *= num4;
                        messageColor2.g *= num4;
                        messageColor2.b *= num4;
                    }
                    float num5 = Mathf.Min(1f, GameplayManager.RecentKillTimer[i] * 2f) * uie.m_alpha;
                    uie.DrawStringSmall(GameplayManager.RecentKillNames[i], pos, 0.4f, StringOffset.RIGHT, messageColor, num5);
                    float stringWidth = UIManager.GetStringWidth(GameplayManager.RecentKillNames[i], 8f);
                    Vector2 temp_pos;
                    temp_pos.y = pos.y;
                    temp_pos.x = pos.x - (stringWidth + 10f);
                    DrawRecentKillsMP_SetTempPos(uie, temp_pos);
                    if (GameplayManager.RecentKillScore[i] == 16)
                    {
                        UIManager.DrawSpriteUI(temp_pos, 0.15f, 0.15f, color, num5, 128);
                    }
                    else if (GameplayManager.RecentKillScore[i] > 7)
                    {
                        UIManager.DrawSpriteUI(temp_pos, 0.15f, 0.15f, color, num5, 104 + (GameplayManager.RecentKillScore[i] - 8));
                    }
                    else if (GameplayManager.RecentKillScore[i] > -1)
                    {
                        UIManager.DrawSpriteUI(temp_pos, 0.15f, 0.15f, color, num5, 26 + GameplayManager.RecentKillScore[i]);
                    }
                    else
                    {
                        uie.DrawStringSmall(">", temp_pos, 0.4f, StringOffset.CENTER, color, 1f);
                    }
                    temp_pos.x -= 12f;
                    DrawRecentKillsMP_SetTempPos(uie, temp_pos);
                    uie.DrawStringSmall(GameplayManager.RecentKillerNames[i], temp_pos, 0.4f, StringOffset.RIGHT, messageColor2, num5);
                    pos.y += 18f;
                }
            }
        }
    }
}
