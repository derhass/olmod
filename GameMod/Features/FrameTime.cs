using Overload;
using System;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GameMod
{
    static class FrameTime
    {
        public static bool mms_show_framerate = false;

        internal static void ApplyShowFramerateSetting()
        {
            GameManager.m_display_fps = FrameTime.mms_show_framerate;
        }

        // fix the FPS calculation
        private static uint lastMeasurementCount = 0;
        private static float lastMeasurementTime = 0.0f;
        private static float currentFrameTime = 0.1f;
        private static float currentDuration = 0.1f;
        private static float currentFPS = 0.0f;

        internal static float CalculateFPS()
        {
           const float intervalLength = 1.0f; // duration (seconds) of base FPS measurement interval
           float now = Time.realtimeSinceStartup;
           float duration = now - lastMeasurementTime;
           uint frameCount = (uint)Time.frameCount;
           uint frames = (frameCount - lastMeasurementCount);
           if (frames > 0) {
               float newFrameTime = duration / frames;
               if (duration >= intervalLength) {
                    // take average frame time during the interval
                   currentFrameTime = newFrameTime;
                   currentDuration = duration;
                   lastMeasurementCount = frameCount;
                   lastMeasurementTime = now;
                   currentFPS = 1.0f / currentFrameTime;
               } else {
                   // mix the previous interval with the new data since then
                   // weighted on the difference of durations
                   float factor = duration / currentDuration;
                   if (factor > 1.0f) {
                       factor = 1.0f;
                   }
                   float avgFrameTime = factor * newFrameTime + (1.0f - factor) * currentFrameTime;
                   currentFPS = 1.0f / avgFrameTime;
               }
           }
           return currentFPS;
        }
    }
}
