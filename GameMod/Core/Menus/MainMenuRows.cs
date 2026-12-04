using System.Collections.Generic;
using Overload;
using UnityEngine;

namespace GameMod
{
    // The rows olmod adds to the stock main menu, drawn under PLAY MULTIPLAYER in
    // registration order. This owns only where the rows sit -- each feature keeps its
    // own MainMenuUpdate postfix for what its row does.
    public static class MainMenuRows
    {
        private class Row
        {
            public string Label;
            public int Selection;
        }

        private static readonly List<Row> rows = new List<Row>();

        public static void Add(string label, int selection)
        {
            rows.Add(new Row { Label = label, Selection = selection });
        }

        // The stock 8 rows at 62 px span 434 px; keeping that span leaves the separator
        // and the discord row below it where vanilla put them. Stop shrinking once a row
        // is as tall as its own 48 px mouse rect -- below that neighbouring rows fight
        // over the same clicks.
        public static float Spacing
        {
            get { return Mathf.Max(434f / (7 + rows.Count), 48f); }
        }

        public static void Draw(UIElement ui, ref Vector2 position)
        {
            foreach (Row row in rows)
            {
                ui.SelectAndDrawItem(Loc.LS(row.Label), position, row.Selection, false);
                position.y += Spacing;
            }
        }
    }
}
