using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using GameMod.Core;
using Overload;
using UnityEngine;

namespace GameMod
{
    public static class LatencyTest
    {
        public enum Phase { Ready, Listening, Checking, Clicking, Finishing, Result, Failed }

        public static readonly MenuState msLatencyTest = (MenuState)85;
        public static readonly UIElementType uiLatencyTest = (UIElementType)98;
        public const int SoundMenuSelection = 11;
        public const int SelectionMicrophone = 2700;
        public const int SelectionStart = 2701;
        public const int SelectionBack = 2702;
        public const int ClicksWanted = 5;
        public const float ClickGapSeconds = 1.2f;
        public const int RunsKept = 30;
        private const float LoopbackScore = 0.8f;
        private const float UnstableSpreadMs = 20f;

        public static Phase State { get; private set; }
        public static bool Measuring { get { return State == Phase.Listening || State == Phase.Checking || State == Phase.Clicking || State == Phase.Finishing; } }
        public static int ClicksLeft { get { return ClicksWanted - presses.Count; } }
        public static bool CanClick { get { return Time.realtimeSinceStartup - lastClickTime > ClickGapSeconds; } }
        public static bool CheckRunning { get { return checkPress >= 0; } }
        public static int CheckRelease { get { return checkRelease; } }
        public static bool Holding { get { return pendingPress >= 0; } }
        public static string Detail { get; private set; }
        public static double LatencyMs { get; private set; }
        public static double LatencyMinMs { get; private set; }
        public static double LatencyMaxMs { get; private set; }
        public static bool Unstable { get; private set; }
        public static bool Loopback { get; private set; }
        public static float[] Recording { get { return recording; } }
        public static int Recorded { get { return recorded; } }
        public static int MicRate { get { return micRate; } }
        public static List<int> ReleaseSamples { get { return releases; } }
        public static int[] ClickSamples { get { return clickSamples; } }
        public static int[] ChirpSamples { get { return chirpSamples; } }
        public static int Located { get { return located; } }

        private static int microphoneIndex;
        private static string micDevice;
        private static int micRate;
        private static float[] recording;
        private static int recorded;
        private static readonly List<int> presses = new List<int>();
        private static readonly List<int> releases = new List<int>();
        private static int pendingPress;
        private static readonly int[] clickSamples = new int[ClicksWanted];
        private static readonly int[] chirpSamples = new int[ClicksWanted];
        private static readonly ClickToEar.Match[] matches = new ClickToEar.Match[ClicksWanted];
        private static volatile int located;
        private static volatile bool locating;
        private static int checkPress;
        private static int checkRelease;
        private static volatile bool checkLocated;
        private static ClickToEar.Match checkMatch;
        private static float[] micDelayScores;
        private static int micDelayClicks;
        private static volatile int micDelay;
        private static readonly int[] locatedWithDelay = new int[ClicksWanted];
        private static float[] chirp;
        private static float lastClickTime;
        private static float phaseStart;
        private static float firstSampleTime;
        private static int nonZeroSample;
        private static string rateNote;
        private static int framesAtStart;
        private static float fps;
        private static AudioSource speaker;
        private static volatile bool audioReset;
        private static bool watchingAudioReset;
        private static int vSyncBeforeTest;

        public static string MicrophoneName
        {
            get
            {
                string[] devices = MicrophoneInput.Devices;
                return devices[microphoneIndex % devices.Length];
            }
        }

        public static void Open()
        {
            UIManager.DestroyAll();
            MenuManager.ChangeMenuState(msLatencyTest, true);
            MenuManager.PlaySelectSound();
        }

        public static void MenuUpdate(ref float timer)
        {
            UIManager.MouseSelectUpdate();
            if (MenuManager.m_menu_sub_state == MenuSubState.INIT)
            {
                if (timer <= 0.25f)
                    return;
                UnityRenderLayer menuLayer = UIManager.url[0];
                if (menuLayer.MXnumQuads < 8192)
                {
                    menuLayer.X_STEPS = 63;
                    menuLayer.InitXArrays();
                }
                MicrophoneInput.Refresh();
                State = Phase.Ready;
                UIManager.CreateUIElement(UIManager.SCREEN_CENTER, 7000, uiLatencyTest);
                MenuManager.m_menu_sub_state = MenuSubState.ACTIVE;
                timer = 0f;
                MenuManager.SetDefaultSelection(SelectionStart);
                return;
            }
            if (MenuManager.m_menu_sub_state != MenuSubState.ACTIVE || timer <= 0.25f)
                return;

            if (Measuring)
            {
                bool back = Controls.JustPressed(CCInput.MENU_BACK) || UIManager.PushedSelect(100) && UIManager.m_menu_selection == SelectionBack;
                if (back)
                {
                    MenuManager.PlaySelectSound();
                    StopMeasuring(Phase.Ready);
                }
                else
                    TickMeasurement();
                return;
            }
            if (Controls.JustPressed(CCInput.MENU_BACK))
            {
                Close(ref timer);
                return;
            }

            UIManager.ControllerMenu();
            if (!UIManager.PushedSelect(100) && !UIManager.PushedDir())
                return;
            switch (UIManager.m_menu_selection)
            {
                case SelectionMicrophone:
                    MicrophoneInput.Refresh();
                    int count = MicrophoneInput.Devices.Length;
                    microphoneIndex = (microphoneIndex + UIManager.m_select_dir + count) % count;
                    MenuManager.PlayCycleSound(1f, UIManager.m_select_dir);
                    break;
                case SelectionStart:
                    Start();
                    break;
                case SelectionBack:
                    Close(ref timer);
                    break;
            }
        }

        private static void Close(ref float timer)
        {
            MenuManager.PlaySelectSound();
            timer = 0f;
            UIManager.DestroyAll(false);
            MenuManager.ChangeMenuState(MenuState.SOUND_OPTIONS, true);
        }

        private static void Start()
        {
            if (!watchingAudioReset)
            {
                AudioSettings.OnAudioConfigurationChanged += deviceChanged => audioReset = true;
                watchingAudioReset = true;
            }
            micDevice = MicrophoneName;
            if (!MicrophoneInput.Start(microphoneIndex % MicrophoneInput.Devices.Length))
            {
                Fail("THE MICROPHONE DID NOT START. SELECT ANOTHER MICROPHONE.");
                return;
            }
            micRate = MicrophoneInput.Rate;
            chirp = ClickToEar.Chirp(micRate);
            recording = new float[micRate * 120];
            recorded = 0;
            presses.Clear();
            releases.Clear();
            pendingPress = -1;
            for (int i = 0; i < ClicksWanted; i++)
            {
                clickSamples[i] = chirpSamples[i] = -1;
                matches[i] = new ClickToEar.Match { ClickSample = -1, ChirpSample = -1 };
            }
            located = 0;
            micDelayScores = new float[ClickToEar.MaxMicDelayMs + 1];
            micDelayClicks = 0;
            micDelay = 0;
            checkPress = -1;
            checkRelease = -1;
            lastClickTime = 0f;
            firstSampleTime = -1f;
            nonZeroSample = -1;
            rateNote = "";
            Loopback = false;
            Unstable = false;
            Detail = null;
            GameManager.m_audio.MusicVolume = 0f;
            vSyncBeforeTest = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Perf.FramePacer.ForcedFramerate = 200;
            UIManager.m_menu_selection = -1;
            Enter(Phase.Listening);
        }

        private static void TickMeasurement()
        {
            ReadMicrophone();
            LocateNextClick();
            float inPhase = Time.realtimeSinceStartup - phaseStart;
            if (Input.GetMouseButtonDown(0) && CanClick)
                pendingPress = recorded;
            bool released = pendingPress >= 0 && Input.GetMouseButtonUp(0);
            int press = pendingPress;
            if (released)
                pendingPress = -1;
            switch (State)
            {
                case Phase.Listening:
                    if (nonZeroSample < 0 && inPhase > 8f)
                    {
                        StopMeasuring(Phase.Failed);
                        Fail(recorded == 0
                            ? "THE MICROPHONE GIVES NO SOUND. CHECK THE WINDOWS MICROPHONE PRIVACY SETTING."
                            : "THE MICROPHONE GIVES ONLY SILENCE. CHECK ITS MUTE SWITCH, ITS LEVEL AND THE WINDOWS MICROPHONE PRIVACY SETTING.");
                        break;
                    }
                    if (nonZeroSample < 0 || Time.realtimeSinceStartup - firstSampleTime < 1.5f)
                        break;
                    CorrectRate();
                    Enter(Phase.Checking);
                    break;
                case Phase.Checking:
                    if (checkPress < 0 && released)
                    {
                        checkPress = press;
                        checkRelease = recorded;
                        checkLocated = false;
                        lastClickTime = Time.realtimeSinceStartup;
                        PlayChirp();
                    }
                    if (checkPress >= 0)
                        TickCheck();
                    break;
                case Phase.Clicking:
                    if (released)
                    {
                        presses.Add(press);
                        releases.Add(recorded);
                        lastClickTime = Time.realtimeSinceStartup;
                        PlayChirp();
                    }
                    if (presses.Count == ClicksWanted || recorded > recording.Length - micRate)
                    {
                        fps = (Time.frameCount - framesAtStart) / inPhase;
                        Enter(Phase.Finishing);
                    }
                    break;
                case Phase.Finishing:
                    if (located < presses.Count && inPhase < 4f)
                        break;
                    StopMeasuring(Phase.Finishing);
                    Finish();
                    break;
            }
        }

        private static bool ReadyToLocate(int release)
        {
            return recorded >= release + micDelay + (int)((ClickToEar.SearchSeconds + ClickToEar.ChirpSeconds) * micRate);
        }

        private static string Rejection(ClickToEar.Match match)
        {
            if (match.ChirpSample < 0)
                return "nosound";
            if (Loopback)
                return "ok";
            if (match.ClickSample < 0)
                return "noclick";
            if (match.Accepted)
                return "ok";
            return match.LevelTerm <= match.ChirpTerm ? "quiet" : "weak";
        }

        private static string RejectionText(string rejection)
        {
            switch (rejection)
            {
                case "nosound": return "THE TEST SOUND IS NOT HEARD. MOVE THE MICROPHONE CLOSER TO THE SPEAKER OR RAISE THE VOLUME.";
                case "noclick": return "THE CLICK IS NOT HEARD. MOVE THE MOUSE CLOSER TO THE MICROPHONE. TURN OFF NOISE SUPPRESSION.";
                case "quiet": return "THE CLICK IS TOO QUIET. MOVE THE MOUSE CLOSER TO THE MICROPHONE.";
                case "weak": return "THE TEST SOUND IS TOO WEAK. MOVE THE MICROPHONE CLOSER TO THE SPEAKER OR RAISE THE VOLUME.";
                default: return "THE RESULTS DO NOT AGREE. KEEP THE ROOM QUIET DURING THE TEST.";
            }
        }

        private static void ReadMicrophone()
        {
            int count = MicrophoneInput.Read(recording, recorded);
            if (count == 0)
                return;
            if (firstSampleTime < 0f)
                firstSampleTime = Time.realtimeSinceStartup;
            if (nonZeroSample < 0)
                for (int i = recorded; i < recorded + count; i++)
                    if (recording[i] != 0f)
                    {
                        nonZeroSample = i;
                        break;
                    }
            recorded += count;
        }

        private static void CorrectRate()
        {
            float measured = recorded / (Time.realtimeSinceStartup - firstSampleTime);
            if (Math.Abs(measured / micRate - 1f) < 0.04f)
                return;
            int nearest = micRate;
            foreach (int rate in new[] { 8000, 11025, 16000, 22050, 32000, 44100, 48000, 96000 })
                if (Math.Abs(rate - measured) < Math.Abs(nearest - measured))
                    nearest = rate;
            rateNote = string.Format(CultureInfo.InvariantCulture, ", reported {0} Hz, measured {1:0} Hz", micRate, measured);
            micRate = nearest;
            chirp = ClickToEar.Chirp(micRate);
        }

        private static void TickCheck()
        {
            if (!checkLocated)
            {
                if (!locating && ReadyToLocate(checkRelease))
                {
                    locating = true;
                    float[] mic = recording;
                    int length = recorded, rate = micRate, press = checkPress, release = checkRelease;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        EstimateMicDelay(mic, length, rate, press, release);
                        checkMatch = ClickToEar.Locate(mic, length, rate, press + micDelay, release + micDelay, chirp);
                        checkLocated = true;
                        locating = false;
                    });
                }
                return;
            }

            float inputPeak = 0f;
            for (int i = 0; i < recorded; i++)
                inputPeak = Math.Max(inputPeak, Math.Abs(recording[i]));
            int checkChirp = checkMatch.ChirpSample;
            float chirpPeak = 0f;
            for (int i = Math.Max(checkChirp, 0); checkChirp >= 0 && i < Math.Min(checkChirp + chirp.Length, recorded); i++)
                chirpPeak = Math.Max(chirpPeak, Math.Abs(recording[i]));
            string rejection = Rejection(checkMatch);
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[LatencyTest] check: press {2}, release click {0}, sound {1}, score {3:0.00}, clarity {9:0.0} dB, conf {4:0.00}, level {5:0.0} dB, {6}, input peak {7:0.0} dBFS, sound peak {8:0.0} dBFS, delay {10:0} ms",
                checkMatch.ClickSample, checkChirp, checkPress, checkMatch.ChirpScore, checkMatch.Confidence, checkMatch.ClickLevelDb, rejection,
                20.0 * Math.Log10(Math.Max(inputPeak, 1e-9)), 20.0 * Math.Log10(Math.Max(chirpPeak, 1e-9)), checkMatch.ChirpClarityDb, micDelay * 1000.0 / micRate));
            checkPress = -1;

            if (checkChirp < 0)
            {
                Detail = inputPeak < 0.0003f
                    ? "THE GAME HEARS ALMOST NOTHING ON THIS INPUT. SELECT ANOTHER MICROPHONE OR RAISE ITS LEVEL."
                    : "THE MICROPHONE DOES NOT HEAR THE TEST SOUND. MOVE THE MICROPHONE CLOSER TO THE SPEAKER OR RAISE THE VOLUME.";
                return;
            }
            if (checkMatch.ClickSample < 0 && checkMatch.ChirpScore >= LoopbackScore)
            {
                Loopback = true;
                Detail = "THIS INPUT IS A COPY OF THE GAME OUTPUT. THE RESULT DOES NOT INCLUDE THE SPEAKER.";
            }
            else if (rejection != "ok")
            {
                Detail = RejectionText(rejection);
                return;
            }
            else
            {
                Detail = chirpPeak < 0.01f ? "THE TEST SOUND IS VERY QUIET. A HIGHER MICROPHONE LEVEL GIVES A MORE ACCURATE RESULT." : null;
            }
            framesAtStart = Time.frameCount;
            Enter(Phase.Clicking);
        }

        private static void LocateNextClick()
        {
            if (locating || located >= presses.Count)
                return;
            int index = located, press = presses[index];
            if (!ReadyToLocate(releases[index]))
                return;
            locating = true;
            float[] mic = recording;
            int length = recorded, rate = micRate, release = releases[index];
            bool loopback = Loopback;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                if (!loopback)
                    EstimateMicDelay(mic, length, rate, press, release);
                int delay = loopback ? 0 : micDelay;
                ClickToEar.Match match = ClickToEar.Locate(mic, length, rate, press + delay, release + delay, chirp);
                if (loopback && match.ChirpSample >= 0)
                    match.ClickSample = release;
                locatedWithDelay[index] = delay;
                matches[index] = match;
                clickSamples[index] = match.ClickSample;
                chirpSamples[index] = match.ChirpSample;
                located = index + 1;
                locating = false;
            });
        }

        private static void EstimateMicDelay(float[] mic, int length, int rate, int press, int release)
        {
            ClickToEar.AddMicDelayScores(micDelayScores, mic, length, rate, press, release);
            micDelayClicks++;
            micDelay = ClickToEar.MicDelay(micDelayScores, micDelayClicks, rate);
        }

        private static void Finish()
        {
            for (int i = 0; i < located && !locating && !Loopback; i++)
            {
                if (Math.Abs(locatedWithDelay[i] - micDelay) <= micRate / 100)
                    continue;
                matches[i] = ClickToEar.Locate(recording, recorded, micRate, presses[i] + micDelay, releases[i] + micDelay, chirp);
                clickSamples[i] = matches[i].ClickSample;
                chirpSamples[i] = matches[i].ChirpSample;
                locatedWithDelay[i] = micDelay;
            }
            var each = new double[presses.Count];
            var rejections = new string[presses.Count];
            var acceptedMs = new List<double>();
            for (int i = 0; i < each.Length; i++)
            {
                ClickToEar.Match match = matches[i];
                each[i] = match.Heard ? (match.ChirpSample - match.ClickSample) * 1000.0 / micRate : double.NaN;
                rejections[i] = Rejection(match);
                if (rejections[i] == "ok")
                    acceptedMs.Add(each[i]);
            }
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            double toleranceMs = 10.0 + bufferLength * 1000.0 / AudioSettings.outputSampleRate;
            for (int i = 0; i < each.Length; i++)
                if (rejections[i] == "ok" && !ClickToEar.Consistent(acceptedMs, each[i], toleranceMs))
                    rejections[i] = "disagree";

            var heard = new List<double>();
            var reasonCounts = new Dictionary<string, int>();
            for (int i = 0; i < each.Length; i++)
            {
                if (rejections[i] == "ok")
                {
                    heard.Add(each[i]);
                    continue;
                }
                clickSamples[i] = -1;
                int count;
                reasonCounts.TryGetValue(rejections[i], out count);
                reasonCounts[rejections[i]] = count + 1;
            }
            heard.Sort();
            bool passed = heard.Count >= Math.Max(3, (each.Length + 1) / 2);
            if (passed)
            {
                LatencyMs = Percentile(heard, 0.5);
                LatencyMinMs = heard[0];
                LatencyMaxMs = heard[heard.Count - 1];
                Unstable = LatencyMaxMs - LatencyMinMs > UnstableSpreadMs;
            }
            else
            {
                string commonest = null;
                foreach (KeyValuePair<string, int> reason in reasonCounts)
                    if (commonest == null || reason.Value > reasonCounts[commonest])
                        commonest = reason.Key;
                Detail = RejectionText(commonest ?? "nosound");
            }

            float peak = 0f;
            for (int i = 0; i < recorded; i++)
                peak = Math.Max(peak, Math.Abs(recording[i]));
            string folder = Path.Combine(Application.persistentDataPath, "LatencyTests");
            string runName = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string wavPath = Path.Combine(folder, runName + ".wav");
            string summary = string.Format(CultureInfo.InvariantCulture,
                "{0}{1} | each: {2} | checks: {16} | scores: {3} | clarity dB: {19} | conf: {17} | level dB: {18} | held ms: {15} | DSP buffer {4} x {5}, output {6} Hz, {7:0} fps | mic \"{8}\" via {9}{10}, peak {11:0.0} dBFS, delay {20:0} ms | {12} at {13} Hz, releases at samples {14}",
                passed ? string.Format(CultureInfo.InvariantCulture, "end to end {0:0.0} ms, min {1:0.0}, max {2:0.0}", LatencyMs, LatencyMinMs, LatencyMaxMs) : "FAILED",
                Loopback ? " (loopback input, game output only)" : "",
                string.Join(" ", Array.ConvertAll(each, ms => double.IsNaN(ms) ? "-" : ms.ToString("0.0", CultureInfo.InvariantCulture))),
                string.Join(" ", Array.ConvertAll(matches, match => match.ChirpScore.ToString("0.00", CultureInfo.InvariantCulture)), 0, presses.Count),
                bufferLength, bufferCount, AudioSettings.outputSampleRate, fps,
                micDevice, MicrophoneInput.Backend, rateNote, 20.0 * Math.Log10(Math.Max(peak, 1e-9)),
                wavPath, micRate,
                string.Join(" ", releases.ConvertAll(sample => sample.ToString()).ToArray()),
                HeldMs(),
                string.Join(" ", rejections),
                string.Join(" ", Array.ConvertAll(matches, match => match.Confidence.ToString("0.00", CultureInfo.InvariantCulture)), 0, presses.Count),
                string.Join(" ", Array.ConvertAll(matches, match => match.ClickLevelDb.ToString("0.0", CultureInfo.InvariantCulture)), 0, presses.Count),
                string.Join(" ", Array.ConvertAll(matches, match => match.ChirpClarityDb.ToString("0.0", CultureInfo.InvariantCulture)), 0, presses.Count),
                micDelay * 1000.0 / micRate);
            Debug.Log("[LatencyTest] " + summary);

            float[] mic = recording;
            int length = recorded, rate = micRate;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    SaveWav(wavPath, mic, length, rate);
                    File.WriteAllText(Path.Combine(folder, runName + ".txt"), summary + Environment.NewLine);
                    DeleteOldRuns(folder);
                }
                catch (Exception e)
                {
                    Debug.Log("[LatencyTest] Cannot save the run: " + e.Message);
                }
            });
            Enter(passed ? Phase.Result : Phase.Failed);
        }

        private static void Enter(Phase next)
        {
            State = next;
            phaseStart = Time.realtimeSinceStartup;
        }

        private static void StopMeasuring(Phase next)
        {
            MicrophoneInput.Stop();
            checkPress = -1;
            GameManager.m_audio.MusicVolume = MenuManager.opt_volume_music;
            QualitySettings.vSyncCount = vSyncBeforeTest;
            Perf.FramePacer.ForcedFramerate = 0;
            MenuManager.SetDefaultSelection(SelectionStart);
            Enter(next);
        }

        private static void Fail(string reason)
        {
            Detail = reason;
            presses.Clear();
            releases.Clear();
            Debug.Log("[LatencyTest] " + reason);
            Enter(Phase.Failed);
        }

        private static void PlayChirp()
        {
            int rate = AudioSettings.outputSampleRate;
            if (speaker == null)
            {
                var speakerObject = new GameObject("LatencyTestSpeaker");
                UnityEngine.Object.DontDestroyOnLoad(speakerObject);
                speaker = speakerObject.AddComponent<AudioSource>();
                speaker.playOnAwake = false;
                speaker.spatialBlend = 0f;
                speaker.bypassReverbZones = true;
            }
            if (speaker.clip == null || speaker.clip.frequency != rate || audioReset)
            {
                audioReset = false;
                float[] samples = ClickToEar.Chirp(rate);
                speaker.clip = AudioClip.Create("latency_test_chirp", samples.Length, 1, rate, false);
                speaker.clip.SetData(samples, 0);
            }
            speaker.Play();
        }

        private static void SaveWav(string path, float[] samples, int length, int rate)
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + length * 4);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)3);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 4);
                writer.Write((short)4);
                writer.Write((short)32);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(length * 4);
                for (int i = 0; i < length; i++)
                    writer.Write(samples[i]);
            }
        }

        private static void DeleteOldRuns(string folder)
        {
            string[] runs = Directory.GetFiles(folder, "*.wav");
            Array.Sort(runs, StringComparer.Ordinal);
            for (int i = 0; i < runs.Length - RunsKept; i++)
            {
                File.Delete(runs[i]);
                File.Delete(Path.ChangeExtension(runs[i], ".txt"));
            }
        }

        private static string HeldMs()
        {
            var held = new string[presses.Count];
            for (int i = 0; i < held.Length; i++)
                held[i] = presses[i] < 0 ? "-" : ((releases[i] - presses[i]) * 1000.0 / micRate).ToString("0", CultureInfo.InvariantCulture);
            return string.Join(" ", held);
        }

        private static double Percentile(List<double> sorted, double fraction)
        {
            double at = fraction * (sorted.Count - 1);
            int low = (int)Math.Floor(at), high = (int)Math.Ceiling(at);
            return sorted[low] + (sorted[high] - sorted[low]) * (at - low);
        }
    }
}
