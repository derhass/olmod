using Overload;
using UnityEngine;

namespace GameMod.VersionHandling
{
    // Display olmod related information on main menu
    static class PatchVersionInfo
    {
        internal static string GetVersion(string stockVersion)
        {
            return $"{stockVersion}   {OlmodVersion.FullVersionString.ToUpperInvariant()}";
        }

        // Draw the modified-version label. The update item next to it belongs to the self
        // updater, which draws it in the left column (UpdateMenu).
        internal static void PVersionDisplayPostfix(UIElement __instance)
        {
            Vector2 pos = new Vector2(UIManager.UI_RIGHT - 10f, -155f - 60f + 50f + 40f);
            __instance.DrawStringSmall("UNOFFICIAL MODIFIED VERSION", pos,
                0.35f, StringOffset.RIGHT, UIManager.m_col_ui1, 0.5f, -1f);
        }
    }
}
