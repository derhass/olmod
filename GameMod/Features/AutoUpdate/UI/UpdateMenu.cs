using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.VersionHandling
{
    /// <summary>
    /// The player's half of the self updater: a pulsing UPDATE item in the left main menu
    /// column, and the popup it opens -- what is being installed, what changed since the
    /// running version, and BACK / UPDATE.
    ///
    /// The popup is drawn over the live main menu rather than as a menu state of its own, so
    /// it owns the main menu's input while it is up: the draw leaves only its own two items
    /// in the selection list, and the MainMenuUpdate prefix below replaces the stock handling.
    /// </summary>
    public static class UpdateMenu
    {
        // 12 is the slot the dead GET OLMOD item used, in the left column with the stock items
        internal const int SEL_UPDATE = 12;
        private const int SEL_BACK = 2610;
        private const int SEL_INSTALL = 2611;

        private const int VISIBLE_LINES = 12;
        private const float BOX_HALF_WIDTH = 470f;
        private const float BOX_HALF_HEIGHT = 250f;
        private const float EDGE_HALF = 1.5f;

        // DrawQuadUI stretches a whole atlas sprite across the quad, so a sprite's transparent
        // antialiasing margin becomes a fraction of the bar rather than a fixed hairline: all
        // three BOX_SOLID sprites fade over the outer ~2.5-3% of their 163x163, which on a bar
        // 940 units wide is 23-29 units of nothing at each end -- that is what left the frame
        // open at the corners, and picking the crispest of them only shortened it.
        // 199 is AtlasIndex0.NONE, the sentinel RWInput returns for "this control has no icon"
        // and the engine therefore never draws. It is 20x20 of pure opaque white with another
        // opaque pixel of atlas around it, so it has no margin at any size and nothing for a
        // bilinear tap at the quad's edge to blend towards. A flat fill is all this popup
        // wants from the atlas.
        private const int SOLID = 199;           // AtlasIndex0.NONE

        private enum LineKind { Release, Heading, Title, Bullet, Body, Blank }

        private struct ChangelogLine
        {
            public LineKind kind;
            public string text;
            public bool continued;
            public string[] columns;
        }

        private static readonly Regex valueRow = new Regex(@"^(\s*[^:/]+:)\s+([0-9~.,%]+(?:\s*/\s*[0-9~.,%]+)+)$");

        private static List<ChangelogLine> changelog;
        private static int firstLine;
        private static int selection = SEL_BACK;
        private static bool popupDrawn;
        private static SelfUpdateState drawnState;

        private static readonly string[] STEP_LABELS =
            { "DOWNLOADING", "CHECKING THE DOWNLOAD", "UNPACKING", "INSTALLING", "RESTARTING THE GAME" };

        private static float previewInstallStart = -1f;

        public static bool PopupOpen { get; private set; }

        // A preview opens the popup with nothing actually pending: it lists everything
        // published rather than only what is newer, and its action button is inert. Without
        // it this screen can only be seen by publishing a release, since running the newest
        // one is exactly the case where the main menu offers no UPDATE item.
        public static bool Preview { get; private set; }

        // what the popup is reporting on
        private static List<SelfUpdate.Release> Releases
        {
            get { return Preview ? SelfUpdate.PublishedReleases : SelfUpdate.NewReleases; }
        }

        private static bool PreviewInstalling
        {
            get { return Preview && previewInstallStart >= 0f; }
        }

        private static bool Installing
        {
            get { return PreviewInstalling || (!Preview && SelfUpdate.State == SelfUpdateState.Downloading); }
        }

        private static bool StepsShown
        {
            get { return PreviewInstalling || (!Preview && SelfUpdate.Step != InstallStep.None); }
        }

        private static InstallStep ShownStep
        {
            get
            {
                if (!Preview)
                    return SelfUpdate.Step;
                float elapsed = Time.unscaledTime - previewInstallStart;
                if (elapsed < 3f)
                    return InstallStep.Download;
                return (InstallStep)Mathf.Min((int)InstallStep.Verify + (int)(elapsed - 3f), (int)InstallStep.Restart);
            }
        }

        private static int ShownDownloadPercent
        {
            get
            {
                if (!Preview)
                    return SelfUpdate.DownloadPercent;
                return Mathf.Min(100, Mathf.RoundToInt((Time.unscaledTime - previewInstallStart) / 3f * 100f));
            }
        }

        private static SelfUpdate.Release Newest
        {
            get
            {
                List<SelfUpdate.Release> releases = Releases;
                return releases == null || releases.Count == 0 ? null : releases[0];
            }
        }

        // the right-hand popup button: install, or retry whatever failed; null when there is
        // nothing to act on
        private static string ActionLabel
        {
            get
            {
                if (Preview)
                    return "UPDATE";
                switch (SelfUpdate.State)
                {
                    case SelfUpdateState.Available: return "UPDATE";
                    case SelfUpdateState.Failed: return "RETRY";
                    default: return null;
                }
            }
        }

        public static void OpenPopup(bool preview = false)
        {
            PopupOpen = true;
            Preview = preview;
            popupDrawn = false;
            firstLine = 0;
            selection = SEL_BACK;
            changelog = null;
            previewInstallStart = -1f;
            MenuManager.PlaySelectSound();
        }

        public static void ClosePopup()
        {
            PopupOpen = false;
            Preview = false;
            MenuManager.PlaySelectSound();
        }

        // text for the main menu item, or null when there is nothing to offer the player
        private static string ItemLabel
        {
            get
            {
                switch (SelfUpdate.State)
                {
                    case SelfUpdateState.Available: return "UPDATE";
                    case SelfUpdateState.Downloading: return "UPDATING";
                    case SelfUpdateState.Installed: return "RESTART TO FINISH";
                    case SelfUpdateState.Failed: return "UPDATE FAILED";
                    default: return null;
                }
            }
        }

        // ---- the main menu item ----

        // A slow weak pulse behind the stock half item geometry: an update is worth noticing
        // without competing with the item the player is actually on.
        public static void DrawUpdateItem(UIElement ui)
        {
            string label = ItemLabel;
            if (label == null)
                return;

            // two rows above the discord half item, which the demos row keeps at y 279
            Vector2 pos = new Vector2(-500f, 171f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f);

            Color glow = UIManager.m_col_hi5;
            glow.a = (0.1f + 0.18f * pulse) * ui.m_alpha;
            UIManager.DrawQuadBarHorizontal(pos, 26f + 5f * pulse, 26f + 5f * pulse, 200f, glow, 7);

            ui.TestMouseInRect(pos, 134.5f, 24f, SEL_UPDATE);
            ui.DrawSmallItemOrange(label, pos, UIManager.m_menu_selection == SEL_UPDATE, false, 0.4f, 0.5f);

            // which release the button would install, so pressing it is not the way to find out
            if (SelfUpdate.State == SelfUpdateState.Available && SelfUpdate.Latest != null)
                ui.DrawStringSmall(SelfUpdate.Latest.name + " AVAILABLE", pos - Vector2.up * 38f, 0.4f,
                    StringOffset.CENTER, UIManager.m_col_hi5, 1f);
        }

        // ---- the popup ----

        public static void DrawPopup(UIElement ui)
        {
            // a state change (a finished re-check, a failed install) changes what there is to show
            if (drawnState != SelfUpdate.State)
            {
                drawnState = SelfUpdate.State;
                changelog = null;
            }

            // The stock items drew first and registered themselves; nothing behind a modal may
            // be navigated to. Their TestMouseInRect also left m_mouse_menu_selection pointing at
            // one of them, and MouseSelectUpdate reads that as a fresh hover -- sounding the move
            // cue -- on every frame that UpdatePopup forces the selection back to a popup button.
            UIManager.ResetSelectionList();
            UIManager.m_mouse_menu_selection = -1;

            // The menu behind is dimmed rather than hidden, so the popup reads as sitting on
            // top of it. A black fill never reaches opaque over this material, which is why
            // the border is four bars rather than the engine's recipe of a smaller fill on
            // top of a coloured one (DrawBackdrop).
            UIManager.DrawQuadUI(Vector2.zero, UIManager.UI_RIGHT, UIManager.UI_BOTTOM, Color.black, 0.8f * ui.m_alpha, SOLID);
            UIManager.DrawQuadUI(Vector2.zero, BOX_HALF_WIDTH, BOX_HALF_HEIGHT, Color.black, ui.m_alpha, SOLID);
            DrawFrame(ui);

            ui.DrawStringSmall(Title, new Vector2(0f, -205f), 0.6f, StringOffset.CENTER, UIManager.m_col_hi5, 1f);

            if (StepsShown)
                DrawInstallSteps(ui);
            else
                DrawChangelog(ui);

            bool restartFailed = !Preview && SelfUpdate.State == SelfUpdateState.Installed;
            string detail = restartFailed ? "RESTART THE GAME TO FINISH" : SelfUpdate.StatusDetail;
            if (!string.IsNullOrEmpty(detail) && !PreviewInstalling)
                ui.DrawStringSmall(detail, new Vector2(0f, 110f), 0.45f, StringOffset.CENTER,
                    SelfUpdate.State == SelfUpdateState.Failed ? UIManager.m_col_em4 : UIManager.m_col_ui4, 1f);

            if (!Installing)
                DrawPopupButtons(ui);
            popupDrawn = true;
        }

        private static string Title
        {
            get
            {
                SelfUpdate.Release latest = Newest;
                if (latest == null)
                    return "PYRO UPDATE";
                if (!StepsShown)
                    return "DO YOU WANT TO UPDATE TO PYRO " + latest.name + "?";
                if (Preview)
                    return "UPDATING TO PYRO " + latest.name;
                switch (SelfUpdate.State)
                {
                    case SelfUpdateState.Failed: return "UPDATING TO PYRO " + latest.name + " FAILED";
                    case SelfUpdateState.Installed: return "PYRO " + latest.name + " IS INSTALLED";
                    default: return "UPDATING TO PYRO " + latest.name;
                }
            }
        }

        private static void DrawInstallSteps(UIElement ui)
        {
            int current = (int)ShownStep;
            bool stopped = !Preview &&
                (SelfUpdate.State == SelfUpdateState.Failed || SelfUpdate.State == SelfUpdateState.Installed);
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 5f);

            for (int i = 0; i < STEP_LABELS.Length; i++)
            {
                int step = i + 1;
                Color color = UIManager.m_col_ui0;
                string status = "";
                float alpha = 1f;
                if (step < current)
                {
                    color = UIManager.m_col_ui2;
                    status = "DONE";
                }
                else if (step == current && stopped)
                {
                    color = UIManager.m_col_em4;
                    status = SelfUpdate.State == SelfUpdateState.Failed ? "FAILED" : "DID NOT RESTART";
                }
                else if (step == current)
                {
                    color = UIManager.m_col_hi5;
                    status = ShownStep == InstallStep.Download ? ShownDownloadPercent + "%" : "...";
                    alpha = pulse;
                }

                float y = -130f + 40f * i;
                ui.DrawStringSmall(STEP_LABELS[i], new Vector2(-220f, y), 0.5f, StringOffset.LEFT, color, alpha);
                ui.DrawStringSmall(status, new Vector2(220f, y), 0.5f, StringOffset.RIGHT, color, alpha);
            }
        }

        private static void DrawFrame(UIElement ui)
        {
            Color edge = UIManager.m_col_ui3;
            float a = 0.9f * ui.m_alpha;
            // The horizontal bars run the full outer width and the vertical ones butt into
            // them, rather than all four crossing: the bars are translucent, so an overlap
            // would leave each corner brighter than the sides it joins.
            UIManager.DrawQuadUI(new Vector2(0f, -BOX_HALF_HEIGHT), BOX_HALF_WIDTH + EDGE_HALF, EDGE_HALF, edge, a, SOLID);
            UIManager.DrawQuadUI(new Vector2(0f, BOX_HALF_HEIGHT), BOX_HALF_WIDTH + EDGE_HALF, EDGE_HALF, edge, a, SOLID);
            UIManager.DrawQuadUI(new Vector2(-BOX_HALF_WIDTH, 0f), EDGE_HALF, BOX_HALF_HEIGHT - EDGE_HALF, edge, a, SOLID);
            UIManager.DrawQuadUI(new Vector2(BOX_HALF_WIDTH, 0f), EDGE_HALF, BOX_HALF_HEIGHT - EDGE_HALF, edge, a, SOLID);
        }

        private static void DrawChangelog(UIElement ui)
        {
            if (changelog == null)
                changelog = WrapChangelog(BOX_HALF_WIDTH * 2f - 60f);

            int last = Mathf.Min(firstLine + VISIBLE_LINES, changelog.Count);
            float left = -BOX_HALF_WIDTH + 30f;
            float right = BOX_HALF_WIDTH - 30f;
            float y = -155f;
            for (int i = firstLine; i < last; i++, y += 20f)
            {
                ChangelogLine line = changelog[i];
                float indent, scale;
                Color color;
                GetLineStyle(line.kind, out indent, out scale, out color);

                bool bulleted = line.kind == LineKind.Title || line.kind == LineKind.Bullet;
                if (bulleted && !line.continued)
                    UIManager.DrawQuadUI(new Vector2(left + indent - 12f, y), 3f, 3f, color, ui.m_alpha, SOLID);

                ui.DrawStringSmall(line.text, new Vector2(left + indent, y), scale, StringOffset.LEFT, color, 1f);
                if (line.columns != null)
                    DrawColumns(ui, line.columns, left + indent + 140f, y, scale, color);

                if (line.kind == LineKind.Release)
                {
                    float ruleStart = left + UIManager.GetStringWidth(line.text, 20f * scale) + 12f;
                    UIManager.DrawQuadUI(new Vector2((ruleStart + right) * 0.5f, y), (right - ruleStart) * 0.5f, 1f,
                        UIManager.m_col_ui3, 0.6f * ui.m_alpha, SOLID);
                }
            }

            if (changelog.Count > VISIBLE_LINES)
                ui.DrawStringSmall(last + "/" + changelog.Count, new Vector2(BOX_HALF_WIDTH - 30f, 110f),
                    0.35f, StringOffset.RIGHT, UIManager.m_col_ui0, 1f);
        }

        private static void DrawColumns(UIElement ui, string[] columns, float x, float y, float scale, Color color)
        {
            const float COLUMN_WIDTH = 60f;
            UIManager.m_fixed_width_digits = true;
            for (int i = 0; i < columns.Length; i++)
            {
                float columnLeft = x + COLUMN_WIDTH * i;
                if (i > 0)
                    ui.DrawStringSmall("/", new Vector2(columnLeft + 10f, y), scale, StringOffset.CENTER, color, 1f);
                ui.DrawStringSmall(columns[i], new Vector2(columnLeft + COLUMN_WIDTH, y), scale, StringOffset.RIGHT, color, 1f);
            }
            UIManager.m_fixed_width_digits = false;
        }

        private static void DrawPopupButtons(UIElement ui)
        {
            string action = ActionLabel;

            Vector2 back = new Vector2(action == null ? 0f : -150f, 180f);
            ui.TestMouseInRect(back, 134.5f, 24f, SEL_BACK);
            ui.DrawSmallItem("BACK", back, selection == SEL_BACK, false, 0.4f, 0.5f);

            if (action == null)
                return;
            Vector2 install = new Vector2(150f, 180f);
            ui.TestMouseInRect(install, 134.5f, 24f, SEL_INSTALL);
            ui.DrawSmallItemOrange(action, install, selection == SEL_INSTALL, false, 0.4f, 0.5f);
        }

        // ---- popup input, in place of the stock main menu handling ----

        public static void UpdatePopup()
        {
            // the selection list still holds the stock items until the popup has drawn once
            if (!popupDrawn)
                return;

            if (PreviewInstalling && Time.unscaledTime - previewInstallStart > 7.5f)
                previewInstallStart = -1f;
            if (Installing)
                return;

            if (ActionLabel == null)
                selection = SEL_BACK;

            UIManager.MouseSelectUpdate();
            UIManager.ControllerMenu();
            if (UIManager.m_menu_selection == SEL_BACK || UIManager.m_menu_selection == SEL_INSTALL)
                selection = UIManager.m_menu_selection;
            else
                UIManager.m_menu_selection = selection; // a stock item under the popup cannot be picked

            ScrollChangelog();

            if (!UIManager.PushedSelect(SEL_BACK))
                return;
            if (UIManager.m_menu_selection == SEL_INSTALL && ActionLabel != null)
            {
                if (Preview)
                    previewInstallStart = Time.unscaledTime; // a preview installs nothing
                else if (SelfUpdate.Latest != null)
                    SelfUpdate.StartInstall();
                else
                    SelfUpdate.StartCheck(); // a failed check is retried rather than installed
                MenuManager.PlaySelectSound();
                selection = SEL_BACK;
            }
            else
            {
                ClosePopup();
            }
        }

        // The two buttons sit side by side, so up/down move no selection and are free to
        // scroll; the wheel and the paging keys do the same.
        private static void ScrollChangelog()
        {
            if (changelog == null || changelog.Count <= VISIBLE_LINES)
                return;

            int step = 0;
            if (Controls.JustPressed(CCInput.MENU_UP)) step -= 1;
            if (Controls.JustPressed(CCInput.MENU_DOWN)) step += 1;
            bool isPaging = !MouseWheel.IsTurning;
            if (isPaging && Controls.JustPressed(CCInput.MENU_PGUP)) step -= VISIBLE_LINES;
            if (isPaging && Controls.JustPressed(CCInput.MENU_PGDN)) step += VISIBLE_LINES;
            step += MouseWheel.Step();
            if (step == 0)
                return;

            firstLine = Mathf.Clamp(firstLine + step, 0, changelog.Count - VISIBLE_LINES);
        }

        // ---- changelog text ----

        // Every release between the running version and the newest one, newest first, as lines
        // that fit the popup. The published text is markdown for the website, so the markers
        // that carry no meaning here are dropped rather than shown.
        private static List<ChangelogLine> WrapChangelog(float width)
        {
            var lines = new List<ChangelogLine>();
            if (Releases == null)
                return lines;

            foreach (SelfUpdate.Release release in Releases)
            {
                if (lines.Count > 0)
                    AddWrapped(lines, LineKind.Blank, "", width);
                AddWrapped(lines, LineKind.Release, "PYRO " + release.name, width);
                foreach (string raw in release.changelog.Split('\n'))
                    AddSourceLine(lines, raw, width);
            }
            return lines;
        }

        private static void AddSourceLine(List<ChangelogLine> lines, string raw, float width)
        {
            string line = raw.Replace("`", "").TrimEnd().ToUpperInvariant();
            string bare = line.TrimStart();
            int leading = line.Length - bare.Length;

            if (bare.Length > 0 && bare.Replace("-", "").Length == 0)
                return; // a rule under a heading, which has no line to sit under here

            if (bare.Length == 0)
            {
                LineKind previous = lines[lines.Count - 1].kind;
                if (previous != LineKind.Blank && previous != LineKind.Release)
                    AddWrapped(lines, LineKind.Blank, "", width);
                return;
            }

            if (leading == 0 && bare.StartsWith("**") && bare.EndsWith("**"))
            {
                AddWrapped(lines, LineKind.Heading, bare.Replace("**", ""), width);
                return;
            }

            if (bare.StartsWith("- **"))
            {
                string rest = bare.Substring(4);
                int close = rest.IndexOf("**");
                if (close >= 0)
                {
                    AddWrapped(lines, LineKind.Title, rest.Substring(0, close).TrimEnd(':'), width);
                    string sameLineBody = rest.Substring(close + 2).TrimStart(':', ' ').Replace("**", "");
                    if (sameLineBody.Length > 0)
                        AddWrapped(lines, LineKind.Body, sameLineBody, width);
                    return;
                }
            }

            if (bare.StartsWith("- "))
            {
                AddWrapped(lines, LineKind.Bullet, bare.Substring(2).Replace("**", ""), width);
                return;
            }

            string nesting = new string(' ', Mathf.Max(0, leading - 8));
            Match row = valueRow.Match(nesting + bare);
            if (row.Success)
            {
                string[] values = row.Groups[2].Value.Split('/').Select(value => value.Trim()).ToArray();
                lines.Add(new ChangelogLine { kind = LineKind.Body, text = row.Groups[1].Value, columns = values });
                return;
            }
            AddWrapped(lines, LineKind.Body, nesting + bare.Replace("**", ""), width);
        }

        private static void AddWrapped(List<ChangelogLine> lines, LineKind kind, string text, float width)
        {
            float indent, scale;
            Color color;
            GetLineStyle(kind, out indent, out scale, out color);
            float fontSize = 20f * scale;
            float available = width - indent;

            if (UIManager.GetStringWidth(text, fontSize) <= available)
            {
                lines.Add(new ChangelogLine { kind = kind, text = text });
                return;
            }

            string nesting = text.Substring(0, text.Length - text.TrimStart().Length);
            string current = "";
            bool continued = false;
            foreach (string word in text.Trim().Split(' '))
            {
                string candidate = current.Length == 0 ? nesting + word : current + " " + word;
                if (current.Length > 0 && UIManager.GetStringWidth(candidate, fontSize) > available)
                {
                    lines.Add(new ChangelogLine { kind = kind, text = current, continued = continued });
                    current = nesting + word;
                    continued = true;
                }
                else
                {
                    current = candidate;
                }
            }
            if (current.Length > 0)
                lines.Add(new ChangelogLine { kind = kind, text = current, continued = continued });
        }

        private static void GetLineStyle(LineKind kind, out float indent, out float scale, out Color color)
        {
            switch (kind)
            {
                case LineKind.Release:
                    indent = 0f; scale = 0.45f; color = UIManager.m_col_white2;
                    break;
                case LineKind.Heading:
                    indent = 0f; scale = 0.45f; color = UIManager.m_col_ui6;
                    break;
                case LineKind.Title:
                    indent = 24f; scale = 0.42f; color = UIManager.m_col_hi5;
                    break;
                case LineKind.Bullet:
                    indent = 24f; scale = 0.4f; color = UIManager.m_col_ui5;
                    break;
                default:
                    indent = 44f; scale = 0.4f; color = UIManager.m_col_ui3;
                    break;
            }
        }

        // Draw the update item, and the popup over everything the main menu drew before it.
        internal static void UIElementDrawMainMenuPostfix(UIElement __instance)
        {
            UpdateMenu.DrawUpdateItem(__instance);
            if (UpdateMenu.PopupOpen)
                UpdateMenu.DrawPopup(__instance);
        }

        // The popup is modal: while it is up it owns the main menu's input.
        internal static bool MenuManagerMainMenuUpdatePrefix()
        {
            if (!UpdateMenu.PopupOpen || MenuManager.m_menu_sub_state != MenuSubState.ACTIVE)
                return true;
            UpdateMenu.UpdatePopup();
            return false;
        }

        internal static void MenuManagerMainMenuUpdatePostfix()
        {
            if (UpdateMenu.PopupOpen || MenuManager.m_menu_sub_state != MenuSubState.ACTIVE ||
                NetworkManager.IsHeadless())
                return;
            if (UIManager.PushedSelect(-1) && UIManager.m_menu_selection == UpdateMenu.SEL_UPDATE)
                UpdateMenu.OpenPopup();
        }
    }
}
