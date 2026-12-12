using System;
using Overload;
using UnityEngine;

namespace GameMod
{
    public static class LatencyTestScreen
    {
        private const int SolidSprite = 199;
        private const float GraphLeft = -480f;
        private const float GraphWidth = 960f;
        private const float RowsTop = -250f;
        private const float RowHeight = 68f;
        private const float RowHalfHeight = 29f;
        private const float FromMs = -30f;

        private static float toMs = 300f;

        private static readonly Color Sound = HSBColor.ConvertToColor(0.47f, 0.8f, 0.75f);
        private static readonly Color Failed = HSBColor.ConvertToColor(0.01f, 0.8f, 0.7f);

        public static void Draw(UIElement uie)
        {
            uie.m_alpha = 1f;
            UIManager.ui_bg_dark = true;
            uie.DrawMenuBG();
            uie.DrawHeaderMedium(Vector2.up * (UIManager.UI_TOP + 20f), "AUDIO LATENCY TEST");

            switch (LatencyTest.State)
            {
                case LatencyTest.Phase.Ready:
                    DrawInstructions(uie);
                    break;
                case LatencyTest.Phase.Listening:
                case LatencyTest.Phase.Finishing:
                    DrawText(uie, "LISTENING", -298f, 1.4f, UIManager.m_col_ui2);
                    break;
                case LatencyTest.Phase.Checking:
                    bool canCheck = LatencyTest.CanClick && !LatencyTest.CheckRunning;
                    DrawText(uie, canCheck ? "CLICK" : "CHECKING", -302f, 1.4f, canCheck ? Sound : UIManager.m_col_ui2);
                    DrawText(uie, "CHECK CLICK", -274f, 0.5f, UIManager.m_col_ui1);
                    break;
                case LatencyTest.Phase.Clicking:
                    bool ready = LatencyTest.CanClick || LatencyTest.Holding;
                    DrawText(uie, ready ? "CLICK" : "WAIT", -302f, 1.4f, ready ? Sound : UIManager.m_col_ui2);
                    DrawText(uie, LatencyTest.ClicksLeft + " MORE", -274f, 0.5f, UIManager.m_col_ui1);
                    break;
            }

            DrawRows(uie);
            DrawSolution(uie);
            DrawItems(uie);
        }

        private static readonly string[][] Steps =
        {
            new[] { "PUT THE MICROPHONE NEAR YOUR MOUSE AND NEAR YOUR SPEAKERS.", "HEADPHONES OR A HEADSET: PUT ONE EARCUP ON THE MICROPHONE." },
            new[] { "CLICK START. KEEP THE ROOM QUIET DURING THE TEST." },
            new[] { "CLICK THE LEFT MOUSE BUTTON EACH TIME THE SCREEN SAYS CLICK." },
        };

        private static void DrawInstructions(UIElement uie)
        {
            for (int i = 0; i < Steps.Length; i++)
            {
                float y = -250f + 90f * i;
                uie.DrawStringSmall((i + 1).ToString(), new Vector2(-440f, y), 0.9f, StringOffset.CENTER, Sound, 1f);
                uie.DrawStringSmall(Steps[i][0], new Vector2(-405f, y), 0.75f, StringOffset.LEFT, UIManager.m_col_ui2, 1f, 860f);
                if (Steps[i].Length > 1)
                    uie.DrawStringSmall(Steps[i][1], new Vector2(-405f, y + 28f), 0.55f, StringOffset.LEFT, UIManager.m_col_ui1, 1f, 860f);
            }
        }

        private static void DrawText(UIElement uie, string text, float y, float scale, Color color)
        {
            uie.DrawStringSmall(text, new Vector2(0f, y), scale, StringOffset.CENTER, color, 1f, 1150f);
        }

        private static void DrawRows(UIElement uie)
        {
            float[] recording = LatencyTest.Recording;
            if (recording == null || LatencyTest.State == LatencyTest.Phase.Ready)
                return;
            bool listening = LatencyTest.State == LatencyTest.Phase.Listening || LatencyTest.State == LatencyTest.Phase.Checking || LatencyTest.State == LatencyTest.Phase.Clicking;
            bool checking = LatencyTest.State == LatencyTest.Phase.Checking, checkClicked = checking && LatencyTest.CheckRelease >= 0;
            int live = listening && (LatencyTest.Holding || LatencyTest.CanClick) && !checkClicked ? LatencyTest.ReleaseSamples.Count : -1;
            bool showCheck = checkClicked || LatencyTest.State == LatencyTest.Phase.Clicking && LatencyTest.ReleaseSamples.Count == 0 && live < 0 && LatencyTest.CheckRelease >= 0;
            int rows = checking || showCheck ? 1 : Math.Min(Math.Max(LatencyTest.ReleaseSamples.Count, live + 1), LatencyTest.ClicksWanted);
            if (rows == 0)
                return;

            toMs = 300f;
            for (int i = 0; i < LatencyTest.Located; i++)
                if (LatencyTest.ClickSamples[i] >= 0 && LatencyTest.ChirpSamples[i] >= 0)
                    toMs = Mathf.Max(toMs, Mathf.Ceil((DelayMs(i) + ClickToEar.ChirpSeconds * 1000f + 20f) / 50f) * 50f);

            float axisY = RowY(rows - 1) + RowHalfHeight + 10f;
            for (int ms = 0; ms <= toMs; ms += 50)
                uie.DrawStringSmall(ms.ToString(), new Vector2(RowX(ms), axisY), 0.45f, StringOffset.CENTER, ms % 100 == 0 ? UIManager.m_col_ui2 : UIManager.m_col_ui1, 1f);
            uie.DrawStringSmall("MS", new Vector2(GraphLeft + GraphWidth + 14f, axisY), 0.45f, StringOffset.LEFT, UIManager.m_col_ui1, 1f);

            int rate = LatencyTest.MicRate;
            int before = (int)(-FromMs / 1000f * rate), span = (int)((toMs - FromMs) / 1000f * rate);
            float level = ChirpLevel();
            bool tagged = false;
            for (int i = 0; i < rows; i++)
            {
                int click = LatencyTest.ClickSamples[i], chirp = LatencyTest.ChirpSamples[i];
                bool located = i < LatencyTest.Located, heard = located && click >= 0 && chirp >= 0;
                bool failed = located && !heard || checkClicked && !LatencyTest.CheckRunning && LatencyTest.Detail != null;
                int start;
                if (showCheck)
                    start = LatencyTest.CheckRelease - before;
                else if (heard)
                    start = click - before;
                else if (i < LatencyTest.ReleaseSamples.Count)
                    start = LatencyTest.ReleaseSamples[i] - before;
                else
                    start = LatencyTest.Recorded - span;

                float y = RowY(i);
                uie.DrawStringSmall((i + 1).ToString(), new Vector2(GraphLeft - 14f, y), 0.55f, StringOffset.RIGHT, i == live ? UIManager.m_col_ui5 : UIManager.m_col_ui1, 1f);
                for (int ms = 0; ms <= toMs; ms += 50)
                    UIManager.DrawQuadUI(new Vector2(RowX(ms), y), 0.5f, RowHalfHeight, UIManager.m_col_ui1, ms % 100 == 0 ? 0.3f : 0.15f, SolidSprite);
                if (heard)
                {
                    DrawMarkers(uie, i, y, !tagged);
                    tagged = true;
                }
                DrawWaveform(recording, start, start + span, y, level, failed ? Failed : UIManager.m_col_ui3);
                if (failed)
                    uie.DrawStringSmall("FAIL", new Vector2(GraphLeft + GraphWidth - 4f, y), 0.65f, StringOffset.RIGHT, Failed, 1f);
            }
        }

        private static void DrawMarkers(UIElement uie, int i, float y, bool withTags)
        {
            float clickX = RowX(0f), chirpX = RowX(DelayMs(i)), chirpEndX = RowX(DelayMs(i) + ClickToEar.ChirpSeconds * 1000f);
            UIManager.DrawQuadUI(new Vector2((clickX + chirpX) / 2f, y), (chirpX - clickX) / 2f, RowHalfHeight, UIManager.m_col_ui2, 0.1f, SolidSprite);
            UIManager.DrawQuadUI(new Vector2((chirpX + chirpEndX) / 2f, y), (chirpEndX - chirpX) / 2f, RowHalfHeight, Sound, 0.18f, SolidSprite);
            UIManager.DrawQuadUI(new Vector2(clickX, y), 1f, RowHalfHeight, UIManager.m_col_hi3, 1f, SolidSprite);
            UIManager.DrawQuadUI(new Vector2(chirpX, y), 1f, RowHalfHeight, Sound, 1f, SolidSprite);
            if (!withTags)
                return;
            uie.DrawStringSmall("CLICK", new Vector2(clickX - 5f, y - RowHalfHeight + 8f), 0.35f, StringOffset.RIGHT, UIManager.m_col_hi3, 1f);
            uie.DrawStringSmall("SOUND", new Vector2(chirpX + 5f, y - RowHalfHeight + 8f), 0.35f, StringOffset.LEFT, Sound, 1f);
        }

        private static void DrawSolution(UIElement uie)
        {
            float y = RowsTop + RowHeight * LatencyTest.ClicksWanted + 52f;
            float right = GraphLeft + GraphWidth;
            if (LatencyTest.Measuring)
            {
                if (LatencyTest.Detail != null)
                    DrawText(uie, LatencyTest.Detail, LatencyTest.State == LatencyTest.Phase.Checking ? RowsTop + RowHeight + 24f : y, 0.55f, LatencyTest.Loopback ? UIManager.m_col_ui2 : Failed);
                return;
            }
            if (LatencyTest.State == LatencyTest.Phase.Failed)
            {
                uie.DrawStringSmall(LatencyTest.Detail, new Vector2(right - 200f, y), 0.5f, StringOffset.RIGHT, UIManager.m_col_ui2, 1f);
                uie.DrawStringSmall("TEST FAILED", new Vector2(right, y), 0.9f, StringOffset.RIGHT, Failed, 1f);
                return;
            }
            if (LatencyTest.State != LatencyTest.Phase.Result)
                return;
            uie.DrawStringSmall(LatencyTest.Loopback ? "GAME OUTPUT ONLY" : "END TO END AUDIO LATENCY", new Vector2(right - 200f, y), 0.65f, StringOffset.RIGHT, UIManager.m_col_ui2, 1f);
            uie.DrawStringSmall(LatencyTest.LatencyMs.ToString("0.0") + " MS", new Vector2(right, y), 1.1f, StringOffset.RIGHT, UIManager.m_col_ui5, 1f);
            uie.DrawStringSmall(string.Format("MIN {0:0.0}   MAX {1:0.0}", LatencyTest.LatencyMinMs, LatencyTest.LatencyMaxMs), new Vector2(right, y + 26f), 0.45f, StringOffset.RIGHT, UIManager.m_col_ui1, 1f);
            if (LatencyTest.Unstable)
                uie.DrawStringSmall("UNSTABLE", new Vector2(right - 200f, y + 26f), 0.45f, StringOffset.RIGHT, Failed, 1f);
            if (LatencyTest.Detail != null)
                DrawText(uie, LatencyTest.Detail, y + 52f, 0.45f, UIManager.m_col_ui1);
        }

        private static void DrawItems(UIElement uie)
        {
            bool measuring = LatencyTest.Measuring;
            uie.SelectAndDrawStringOptionItem("MICROPHONE", new Vector2(0f, 222f), LatencyTest.SelectionMicrophone, LatencyTest.MicrophoneName.ToUpperInvariant(), "", 1.5f, measuring);
            string action = measuring || LatencyTest.State == LatencyTest.Phase.Ready ? "START" : "TEST AGAIN";
            uie.SelectAndDrawItem(action, new Vector2(0f, 280f), LatencyTest.SelectionStart, measuring);
            uie.SelectAndDrawItem("BACK", new Vector2(0f, UIManager.UI_BOTTOM - 30f), LatencyTest.SelectionBack, false);
        }

        private static float DelayMs(int i)
        {
            return (LatencyTest.ChirpSamples[i] - LatencyTest.ClickSamples[i]) * 1000f / LatencyTest.MicRate;
        }

        private static float RowX(float ms)
        {
            return GraphLeft + GraphWidth * (ms - FromMs) / (toMs - FromMs);
        }

        private static float RowY(int i)
        {
            return RowsTop + RowHeight * (i + 0.5f);
        }

        private static float ChirpLevel()
        {
            float level = 0f;
            int chirpLength = (int)(ClickToEar.ChirpSeconds * LatencyTest.MicRate);
            float[] samples = LatencyTest.Recording;
            for (int i = 0; i < LatencyTest.Located; i++)
            {
                int chirp = LatencyTest.ChirpSamples[i];
                if (LatencyTest.ClickSamples[i] < 0 || chirp < 0)
                    continue;
                for (int s = chirp; s < Math.Min(chirp + chirpLength, samples.Length); s++)
                    level = Math.Max(level, Math.Abs(samples[s]));
            }
            return level;
        }

        private static void DrawWaveform(float[] samples, int from, int to, float y, float level, Color plain)
        {
            int columns = (int)GraphWidth;
            int rate = LatencyTest.MicRate, clickLength = rate / 100, chirpLength = (int)(ClickToEar.ChirpSeconds * rate);
            float columnWidth = GraphWidth / columns, halfHeight = RowHalfHeight - 2f;
            float perColumn = (float)(to - from) / columns;
            if (level <= 0f)
                for (int i = Math.Max(from, 0); i < Math.Min(to, samples.Length); i++)
                    level = Math.Max(level, Math.Abs(samples[i]));
            float scale = halfHeight / Math.Max(level, 1e-4f);
            float previousLow = 0f, previousHigh = 0f;
            for (int column = 0; column < columns; column++)
            {
                int start = from + (int)(column * perColumn), end = Math.Max(from + (int)((column + 1) * perColumn), start + 1);
                if (end <= 0 || start >= samples.Length)
                    continue;
                float low = float.MaxValue, high = float.MinValue;
                for (int i = Math.Max(start, 0); i < Math.Min(end, samples.Length); i++)
                {
                    low = Math.Min(low, samples[i]);
                    high = Math.Max(high, samples[i]);
                }
                low = Mathf.Clamp(low * scale, -halfHeight, halfHeight);
                high = Mathf.Clamp(high * scale, -halfHeight, halfHeight);
                float top = column == 0 ? high : Mathf.Max(high, previousLow), bottom = column == 0 ? low : Mathf.Min(low, previousHigh);
                previousLow = low;
                previousHigh = high;
                Color color = plain;
                for (int i = 0; i < LatencyTest.Located; i++)
                {
                    int click = LatencyTest.ClickSamples[i], chirp = LatencyTest.ChirpSamples[i];
                    if (click < 0 || chirp < 0)
                        continue;
                    if (end > click && start < click + clickLength)
                        color = UIManager.m_col_hi3;
                    else if (end > chirp && start < chirp + chirpLength)
                        color = Sound;
                }
                float x = GraphLeft + columnWidth * (column + 0.5f);
                UIManager.DrawQuadUI(new Vector2(x, y - (top + bottom) / 2f), columnWidth * 0.5f, Mathf.Max((top - bottom) / 2f, 0.5f), color, 1f, SolidSprite);
            }
        }
    }
}
