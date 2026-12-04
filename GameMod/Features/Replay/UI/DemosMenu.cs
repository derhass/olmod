using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Overload;
using UnityEngine;

namespace GameMod.Replay
{
    public static class DemosMenu
    {
        public static readonly MenuState msDemos = (MenuState)81;
        public static readonly UIElementType uiDemos = (UIElementType)94;

        private const int SEL_BACK = 100;
        private const int SEL_RECORD_TOGGLE = 110;
        private const int SEL_PLAY = 120;
        private const int SEL_DELETE = 130;
        private const int SEL_BENCHMARK = 160;
        private const int SEL_LIST_BASE = 1000;
        private const int ROWS_PER_PAGE = 8;

        internal const int SEL_DEMOS_MAIN_MENU = 13;

        private static List<OlrInfo> replays = new List<OlrInfo>();
        private static int selectedIndex = -1;
        private static bool confirmDelete;
        private static string startError;

        public static void DemosUpdate(ref float timer)
        {
            UIManager.MouseSelectUpdate();
            switch (MenuManager.m_menu_sub_state)
            {
                case MenuSubState.INIT:
                    if (timer > 0.25f)
                    {
                        selectedIndex = -1;
                        startError = null;
                        RefreshList();
                        selectedIndex = replays.Count > 0 ? 0 : -1;

                        UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, uiDemos);
                        MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                        timer = 0f;
                        MenuManager.SetDefaultSelection(replays.Count > 0 ? SEL_LIST_BASE : SEL_BACK);
                    }
                    break;

                case MenuSubState.ACTIVE:
                    UIManager.ControllerMenu();
                    if (timer > 0.25f)
                    {
                        // The wheel is a stock second binding for MENU_PGUP/MENU_PGDN
                        // (Controls.cs:584), so CheckPaging claims the same tick this menu
                        // scrolls a single row on: the list jumps 1 or 9 rows depending on
                        // frame timing, and CheckPaging's UIPulse flashes the whole screen
                        // once per tick. The wheel is this menu's; the paging keys stay the
                        // engine's.
                        int wheel = MouseWheel.Step();
                        if (wheel != 0)
                        {
                            ScrollListTo(MenuManager.m_list_items_first + wheel);
                        }
                        else
                        {
                            int first = MenuManager.m_list_items_first;
                            int last = MenuManager.m_list_items_last;
                            bool pagingChanged = checkPaging(ref first, ref last,
                                MenuManager.m_list_items_total_count, ROWS_PER_PAGE);
                            MenuManager.m_list_items_first = first;
                            MenuManager.m_list_items_last = last;
                            if (pagingChanged)
                            {
                                confirmDelete = false;
                                break;
                            }
                        }

                        ScrollListWithSelection();

                        if (!UIManager.PushedSelect(SEL_BACK))
                            break;

                        int selection = UIManager.m_menu_selection;
                        startError = null;
                        if (selection == SEL_BACK)
                        {
                            MenuManager.PlaySelectSound(1f);
                            timer = 0f;
                            UIManager.DestroyAll(false);
                            MenuManager.ChangeMenuState(MenuState.MAIN_MENU, true);
                        }
                        else if (selection == SEL_RECORD_TOGGLE)
                        {
                            Session.SetRecordReplays(!Session.RecordReplays);
                            MenuManager.PlayCycleSound(1f, 1f);
                        }
                        else if (selection == SEL_PLAY)
                        {
                            if (selectedIndex >= 0 && selectedIndex < replays.Count)
                                StartPlayback(ref timer);
                        }
                        else if (selection == SEL_BENCHMARK)
                        {
                            if (selectedIndex >= 0 && selectedIndex < replays.Count)
                            {
                                if (!replays[selectedIndex].IsPlayable)
                                {
                                    MenuManager.PlayCycleSound(1f, -1f);
                                }
                                else
                                {
                                    startError = Benchmark.Start(replays[selectedIndex].path, 0, 45f);
                                    OnStartResult(ref timer);
                                }
                            }
                        }
                        else if (selection == SEL_DELETE)
                        {
                            DoDelete();
                        }
                        else if (selection >= SEL_LIST_BASE && selection < SEL_LIST_BASE + replays.Count)
                        {
                            int rowIndex = selection - SEL_LIST_BASE;
                            confirmDelete = false;
                            if (rowIndex != selectedIndex)
                            {
                                selectedIndex = rowIndex;
                                MenuManager.PlayCycleSound(1f, 1f);
                            }
                            else
                            {
                                StartPlayback(ref timer);
                            }
                        }
                    }
                    break;
            }
        }

        private static void StartPlayback(ref float timer)
        {
            if (!replays[selectedIndex].IsPlayable)
            {
                MenuManager.PlayCycleSound(1f, -1f);
                return;
            }
            startError = Playback.Start(replays[selectedIndex].path);
            OnStartResult(ref timer);
        }

        // Playback.Start removes this menu's UI only on success, so on failure the menu
        // is still up and shows startError until the next selection.
        private static void OnStartResult(ref float timer)
        {
            if (startError != null)
            {
                MenuManager.PlayCycleSound(1f, -1f);
                return;
            }
            MenuManager.PlaySelectSound(1f);
            timer = 0f;
        }

        private static void DoDelete()
        {
            if (selectedIndex < 0 || selectedIndex >= replays.Count)
                return;
            if (!confirmDelete)
            {
                confirmDelete = true;
                MenuManager.PlayCycleSound(1f, 1f);
                return;
            }
            try
            {
                File.Delete(replays[selectedIndex].path);
            }
            catch (Exception e)
            {
                Debug.LogErrorFormat("[Replay] delete failed: {0}", e);
            }
            MenuManager.PlaySelectSound(1f);
            RefreshList();
        }

        private delegate bool CheckPagingCall(ref int firstItem, ref int lastItem,
            int numItems, int numItemsPerPage);

        private static readonly CheckPagingCall checkPaging =
            (CheckPagingCall)Delegate.CreateDelegate(typeof(CheckPagingCall),
                AccessTools.Method(typeof(MenuManager), "CheckPaging"));

        private struct DemoRow
        {
            public string listLabel, map, mode, dateTime, duration, playerCount;
        }
        private static readonly List<DemoRow> demoRows = new List<DemoRow>();

        private static void RefreshList()
        {
            replays = OlrFile.ListInfos();
            demoRows.Clear();
            foreach (var info in replays)
            {
                string map;
                if (!info.IsPlayable)
                    map = info.formatVersion > 0 ? string.Format(Loc.LS("OLD FORMAT (V{0})"), info.formatVersion) : Loc.LS("UNREADABLE");
                else
                    map = string.IsNullOrEmpty(info.sceneName)
                        ? Loc.LS("UNKNOWN") : info.sceneName.ToUpperInvariant();
                string date = DateText(info, withTime: false);
                demoRows.Add(new DemoRow
                {
                    listLabel = map + " - " + date,
                    map = map,
                    mode = Session.ModeName(info.matchMode),
                    dateTime = DateText(info, withTime: true),
                    duration = info.durationSeconds < 0f
                        ? "--:--" : Session.FormatTime(info.durationSeconds),
                    playerCount = info.playerCount.ToString(),
                });
            }
            MenuManager.m_list_items_total_count = replays.Count;
            MenuManager.m_list_items_first = 0;
            MenuManager.m_list_items_last = Mathf.Min(ROWS_PER_PAGE - 1, replays.Count - 1);
            MenuManager.m_list_items_max_per_page = Math.Min(replays.Count, ROWS_PER_PAGE);
            MenuManager.m_list_item_paging = replays.Count > ROWS_PER_PAGE;
            selectedIndex = replays.Count > 0 ? Mathf.Clamp(selectedIndex, 0, replays.Count - 1) : -1;
            confirmDelete = false;
        }

        private static void ScrollListTo(int first)
        {
            int perPage = Math.Max(1, MenuManager.m_list_items_max_per_page);
            first = Mathf.Clamp(first, 0, Math.Max(0, replays.Count - perPage));
            MenuManager.m_list_items_first = first;
            MenuManager.m_list_items_last = Math.Min(first + perPage - 1, replays.Count - 1);
        }

        private static int previousSelection = -1;

        // Scrolls the list when UP/DOWN is pressed on the edge row of the
        // visible window, so the keyboard can reach the off-screen demos.
        private static void ScrollListWithSelection()
        {
            int row = previousSelection - SEL_LIST_BASE;
            if (row >= 0 && row < replays.Count && Controls.JustPressedMenuDirection())
            {
                float menuDirY = Controls.MenuDirection().y;
                if (menuDirY > 0.45f && row == MenuManager.m_list_items_last && row + 1 < replays.Count)
                {
                    ScrollListTo(MenuManager.m_list_items_first + 1);
                    SelectRow(SEL_LIST_BASE + row + 1);
                }
                else if (menuDirY < -0.45f && row == MenuManager.m_list_items_first && row > 0)
                {
                    ScrollListTo(MenuManager.m_list_items_first - 1);
                    SelectRow(SEL_LIST_BASE + row - 1);
                }
            }
            previousSelection = UIManager.m_menu_selection;
        }

        private static void SelectRow(int selection)
        {
            bool engineAlreadyMoved = UIManager.m_menu_selection != previousSelection;
            UIManager.m_menu_selection = selection;
            UIManager.m_sl_prev_valid = false;
            if (!engineAlreadyMoved)
                MenuManager.PlayMoveSound();
        }

        private static bool scrollbarDragging;

        public static void DrawDemos(UIElement ui)
        {
            const float listX = -330f, detailX = 330f, columnHalfWidth = 212f;
            const float itemScale = 0.85f, itemTextSize = 0.6f;
            const float rowStride = 62f;
            const float listTop = -279f;
            const float listBottom = listTop + rowStride * (ROWS_PER_PAGE - 1);
            const float actionY = listBottom - 90f;
            const float recordToggleY = actionY + 132f;

            ui.m_alpha = 1f;
            UIManager.ui_bg_dark = true;
            ui.DrawMenuBG();
            ui.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 30f), Loc.LS("DEMOS"), 265f);
            ui.DrawMenuSeparator(new Vector2(0f, UIManager.UI_TOP + 55f));
            ui.DrawMenuSeparator(new Vector2(0f, UIManager.UI_BOTTOM - 140f));

            if (replays.Count == 0)
            {
                ui.DrawLabelSmall(new Vector2(0f, (listTop + listBottom) * 0.5f),
                    Loc.LS("NO REPLAYS RECORDED YET"), 400f);
            }
            else
            {
                Vector2 rowPos = new Vector2(listX, listTop);
                for (int i = MenuManager.m_list_items_first;
                     i <= MenuManager.m_list_items_last && i < replays.Count; i++)
                {
                    if (i == selectedIndex)
                    {
                        Vector2 boxHalf = new Vector2(500f * itemScale * 0.5f + 32f, 28f);
                        Color boxColor = UIManager.m_col_ui2;
                        boxColor.a = ui.m_alpha;
                        UIManager.DrawBoxOutline(rowPos - boxHalf, rowPos + boxHalf, boxColor, 1.5f, 13);
                    }
                    ui.SelectAndDrawItem(demoRows[i].listLabel, rowPos, SEL_LIST_BASE + i,
                        false, itemScale, 0.5f);
                    rowPos.y += rowStride;
                }

                int perPage = Math.Max(1, MenuManager.m_list_items_max_per_page);
                if (replays.Count > perPage)
                {
                    const float barX = -60f;
                    int maxFirst = replays.Count - perPage;
                    float trackTop = listTop - 10f;
                    float trackBottom = listBottom + 10f;
                    float trackHeight = trackBottom - trackTop;
                    float thumbHeight = trackHeight * perPage / replays.Count;

                    bool mouseOnTrack = Mathf.Abs(UIManager.m_mouse_pos.x - barX) <= 14f &&
                        UIManager.m_mouse_pos.y >= trackTop - 6f &&
                        UIManager.m_mouse_pos.y <= trackBottom + 6f;
                    if (Input.GetMouseButtonDown(0) && mouseOnTrack)
                        scrollbarDragging = true;
                    if (!Input.GetMouseButton(0))
                        scrollbarDragging = false;
                    if (scrollbarDragging)
                    {
                        float dragRange = trackHeight - thumbHeight;
                        float dragFraction = dragRange > 0f
                            ? Mathf.Clamp01((UIManager.m_mouse_pos.y - trackTop - thumbHeight * 0.5f) / dragRange)
                            : 0f;
                        ScrollListTo(Mathf.RoundToInt(dragFraction * maxFirst));
                    }

                    Vector2 trackCenter = new Vector2(barX, (trackTop + trackBottom) * 0.5f);
                    UIManager.DrawQuadUI(trackCenter, 6f, trackHeight * 0.5f + 4f,
                        UIManager.m_col_ub0, ui.m_alpha * 0.1f, 12);
                    UIManager.DrawQuadUI(trackCenter, 1.2f, trackHeight * 0.5f,
                        UIManager.m_col_ui0, ui.m_alpha * 0.5f, 12);

                    float thumbFraction = Mathf.Clamp01((float)MenuManager.m_list_items_first / maxFirst);
                    float thumbTop = trackTop + thumbFraction * (trackHeight - thumbHeight);
                    Vector2 thumbCenter = new Vector2(barX, thumbTop + thumbHeight * 0.5f);
                    Color thumbColor = (scrollbarDragging || mouseOnTrack)
                        ? Color.Lerp(UIManager.m_col_ui5, UIManager.m_col_ui6,
                            UnityEngine.Random.Range(0f, 0.2f * UIElement.FLICKER))
                        : UIManager.m_col_ui2;
                    UIManager.DrawQuadUIInner(thumbCenter, 5f, thumbHeight * 0.5f, thumbColor,
                        ui.m_alpha, 11, 0.75f);
                }

                if (selectedIndex < 0 || selectedIndex >= replays.Count)
                {
                    ui.DrawLabelSmall(new Vector2(detailX, listTop), Loc.LS("SELECT A DEMO"), columnHalfWidth);
                }
                else
                {
                    var info = replays[selectedIndex];
                    var row = demoRows[selectedIndex];

                    Vector2 labelPos = new Vector2(detailX - columnHalfWidth + 6f, listTop - 6f);
                    DrawDetailLine(ui, ref labelPos, "MAP", row.map);
                    DrawDetailLine(ui, ref labelPos, "MODE", row.mode);
                    DrawDetailLine(ui, ref labelPos, "DATE", row.dateTime);
                    DrawDetailLine(ui, ref labelPos, "DURATION", row.duration);
                    DrawDetailLine(ui, ref labelPos, "PLAYERS", row.playerCount);

                    if (info.playerNames != null && info.playerNames.Length > 0)
                    {
                        labelPos.y += 12f;
                        for (int i = 0; i < info.playerNames.Length && i < 8; i++) // two columns of four
                        {
                            Vector2 at = labelPos + new Vector2(i < 4 ? 4f : 212f, (i % 4) * 22f);
                            ui.DrawStringSmall(Session.RosterName(info.playerNames[i], i), at, 0.3f, StringOffset.LEFT,
                                UIManager.m_col_ui1, 1f, 200f);
                        }
                    }
                }

                bool buttonsDisabled = selectedIndex < 0;
                bool playDisabled = buttonsDisabled || !replays[selectedIndex].IsPlayable;
                ui.SelectAndDrawItem(Loc.LS("PLAY"), new Vector2(detailX, actionY - 52f),
                    SEL_PLAY, playDisabled, itemScale, itemTextSize);
                ui.SelectAndDrawItem(Loc.LS("BENCHMARK"), new Vector2(detailX, actionY),
                    SEL_BENCHMARK, playDisabled, itemScale, itemTextSize);
                ui.SelectAndDrawItem(Loc.LS(confirmDelete ? "CONFIRM DELETE" : "DELETE"),
                    new Vector2(detailX, actionY + 52f), SEL_DELETE, buttonsDisabled,
                    itemScale, itemTextSize);
            }

            if (startError != null)
                ui.DrawStringSmall(startError, new Vector2(detailX, actionY - 104f), 0.4f,
                    StringOffset.CENTER, UIManager.m_col_damage, 1f, columnHalfWidth * 2f);

            ui.SelectAndDrawItem(string.Format(Loc.LS("RECORD MATCHES: {0}"), Loc.LS(Session.RecordReplays ? "ON" : "OFF")),
                new Vector2(detailX, recordToggleY), SEL_RECORD_TOGGLE, false,
                itemScale, itemTextSize);
            ui.SelectAndDrawItem(Loc.LS("BACK"), new Vector2(0f, UIManager.UI_BOTTOM - 105f),
                SEL_BACK, false, itemScale, itemTextSize);
        }

        private static void DrawDetailLine(UIElement ui, ref Vector2 pos, string label, string value)
        {
            ui.DrawStringSmall(Loc.LS(label), pos, 0.35f, StringOffset.LEFT, UIManager.m_col_ui0, 1f, -1f);
            ui.DrawStringSmall(value, pos + Vector2.right * 110f, 0.4f, StringOffset.LEFT,
                UIManager.m_col_ui1, 1f, 300f);
            pos.y += 26f;
        }

        private static string DateText(OlrInfo info, bool withTime)
        {
            if (info.date == DateTime.MinValue)
                return "--/--/----";
            return info.date.ToString(withTime ? "dd MM yyyy HH:mm" : "dd MM yyyy",
                System.Globalization.CultureInfo.InvariantCulture);
        }

        internal static void MainMenuUpdatePostfix()
        {
            if (MenuManager.m_menu_sub_state == MenuSubState.ACTIVE &&
                !NetworkManager.IsHeadless() && UIManager.PushedSelect() &&
                UIManager.m_menu_selection == DemosMenu.SEL_DEMOS_MAIN_MENU)
            {
                UIManager.DestroyAll();
                MenuManager.ChangeMenuState(DemosMenu.msDemos);
                MenuManager.PlaySelectSound(1f);
            }
        }

        internal static void MenuManagerUpdatePostfix(ref float ___m_menu_state_timer)
        {
            if (MenuManager.m_menu_state == DemosMenu.msDemos)
                DemosMenu.DemosUpdate(ref ___m_menu_state_timer);
        }

        internal static void UIElementDrawPostfix(UIElement __instance)
        {
            if (__instance.m_type == DemosMenu.uiDemos && !__instance.m_fade_die)
                DemosMenu.DrawDemos(__instance);
        }
    }

    static class Commands
    {
        internal static void RegisterCommands()
        {
            uConsole.RegisterCommand("replay", new uConsole.DebugCommand(CmdReplay));
            uConsole.RegisterCommand("replay_save", new uConsole.DebugCommand(CmdReplaySave));
        }

        internal static void LogReplayList(List<string> paths, string usage)
        {
            uConsole.Log("replays in " + OlrFile.Directory + ":");
            for (int i = 0; i < paths.Count; i++)
                uConsole.Log("  [" + i + "] " + Path.GetFileName(paths[i]));
            uConsole.Log(usage);
        }

        internal static string ResolveReplayPath(List<string> paths, string indexOrName)
        {
            int index;
            if (int.TryParse(indexOrName, out index) && index >= 0 && index < paths.Count)
                return paths[index];
            return paths.Find(path => Path.GetFileName(path).ToLower()
                                          .Contains(indexOrName.ToLower()));
        }

        internal static void CmdReplaySave()
        {
            if (Recorder.IsRecording)
            {
                Recorder.StopAndSave();
                uConsole.Log("Recording saved.");
            }
            else
            {
                uConsole.Log("Not currently recording.");
            }
        }

        internal static void CmdReplay()
        {
            var demoPaths = OlrFile.ListPaths();
            if (uConsole.GetNumParameters() == 0)
            {
                LogReplayList(demoPaths, "Use: replay <index|name>");
                return;
            }
            string demoArg = uConsole.GetString();
            string path = ResolveReplayPath(demoPaths, demoArg);
            if (path == null)
            {
                uConsole.Log("Replay not found: " + demoArg);
                return;
            }
            uConsole.Log("Playing " + Path.GetFileName(path));
            string error = Playback.Start(path);
            if (error != null)
                uConsole.Log("Replay failed: " + error);
        }
    }
}
