using GameMod.VersionHandling;
using Overload;
using UnityEngine;

namespace GameMod.Overrides
{
    static partial class UIElementOverride
    {
        public static void DrawMainMenu(UIElement uie)
        {
            Vector2 position = uie.m_position;
            uie.DrawMenuBG();
            UIElement.ToolTipActive = false;
            float num = 0.3f;
            Color c = Color.Lerp(UIManager.m_col_em0, UIManager.m_col_em1, Random.value * 0.5f);
            position.y = -290f;
            UIManager.DrawSpriteUI(position, num, num, c, uie.m_alpha * 0.25f, 53);
            c = Color.Lerp(UIManager.m_col_em4, UIManager.m_col_em5, Random.value * 0.8f);
            UIManager.DrawSpriteUI(position, num, num, c, uie.m_alpha, 54);
            c = Color.Lerp(UIManager.m_col_hi5, UIManager.m_col_hi6, Random.Range(0.1f, 0.5f * UIElement.FLICKER));
            float a = 1f - Mathf.Pow(1f - uie.m_alpha, 6f);
            UIManager.DrawSpriteUI(position + Vector2.right * (257.5f * num) - Vector2.up * (20f * num), num, num, c, a, 55);
            position.y = -155f;
            position.y -= 60f;
            if (!string.IsNullOrEmpty(PilotManager.PilotName))
            {
                position.x = UIManager.UI_LEFT + 10f;
                uie.DrawStringSmall(Loc.LS("PILOT:") + " " + PilotManager.PilotName.ToUpper(), position, 0.5f, StringOffset.LEFT, UIManager.m_col_ui1, 0.5f);
            }
            position.x = UIManager.UI_RIGHT - 10f;
            uie.DrawStringSmall(PatchVersionInfo.GetVersion(string.Format(Loc.LS("VERSION {0}.{1} BUILD {2}"), GameManager.Version.Major, GameManager.Version.Minor, GameManager.Version.Build)), position, 0.5f, StringOffset.RIGHT, UIManager.m_col_ui1, 0.5f);
            if (GameManager.m_newest_version != null && GameManager.m_newest_version > GameManager.Version)
            {
                position.y += 50f;
                uie.DrawStringSmall(Loc.LS("AN UPDATE IS AVAILABLE") + ": ", position, 0.35f, StringOffset.RIGHT, UIManager.m_col_ui1, 0.5f);
                position.y += 20f;
                uie.DrawStringSmall(string.Format(Loc.LS("VERSION {0}.{1} BUILD {2}"), GameManager.m_newest_version.Major, GameManager.m_newest_version.Minor, GameManager.m_newest_version.Build), position, 0.35f, StringOffset.RIGHT, UIManager.m_col_ui1, 0.5f);
                position.y -= 70f;
            }
            position.y += 60f;
            position.x = 0f;
            uie.DrawMenuSeparator(position - Vector2.up * 40f);
            uie.SelectAndDrawItem(Loc.LS("LOAD SAVED GAME"), position, 5, !SaveLoad.AnyValidSaveSlots());
            position.y += MainMenuRows.Spacing;
            uie.SelectAndDrawItemOutline(Loc.LS("PLAY MISSION"), position, 0, false);
            position.y += MainMenuRows.Spacing;
            uie.SelectAndDrawItemOutline(Loc.LS("PLAY CHALLENGE MODE"), position, 1, false);
            position.y += MainMenuRows.Spacing;
            bool flag = false;
            uie.SelectAndDrawItemOutline(Loc.LS("PLAY MULTIPLAYER"), position, 7, flag, flag);
            position.y += MainMenuRows.Spacing;
            MainMenuRows.Draw(uie, ref position);
            uie.SelectAndDrawItem(Loc.LS("OPTIONS"), position, 2, false);
            position.y += MainMenuRows.Spacing;
            uie.SelectAndDrawItem(Loc.LS("CHANGE PILOT"), position, 3, false);
            position.y += MainMenuRows.Spacing;
            uie.SelectAndDrawItem(Loc.LS("CREDITS"), position, 6, false);
            position.y += MainMenuRows.Spacing;
            uie.SelectAndDrawItem(Loc.LS("QUIT"), position, 10, false);
            uie.DrawMenuSeparator(position + Vector2.up * 40f);
            position.x = -500f;
            uie.SelectAndDrawHalfItem("OVERLOAD ON DISCORD", position, 11, false);
            MenuMusic.DrawMenuMusicRow(uie, ref position);
            position.x = 0f;
            position.y = UIManager.UI_BOTTOM - 20f;
            uie.DrawStringSmall(Loc.LS("COPYRIGHT © 2017-2018 REVIVAL PRODUCTIONS, LLC"), position, 0.5f, StringOffset.CENTER, UIManager.m_col_ui1, 0.5f);
            if (GameplayManager.VRActive)
            {
                uie.DrawStringSmall(string.Format(Loc.LS("{0} TO RECENTER VR IN MENUS"), ScriptTutorialMessage.ControlString(CCInput.MENU_RECENTER)), new Vector2(-300f, 300f), 0.4f, StringOffset.RIGHT, UIManager.m_col_ub0, 1f);
            }
        }
    }
}
