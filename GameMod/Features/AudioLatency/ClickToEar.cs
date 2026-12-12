using System;
using System.Collections.Generic;

namespace GameMod
{
    public static class ClickToEar
    {
        public const float ChirpSeconds = 0.060f;
        public const float SearchSeconds = 0.600f;
        public const int MaxMicDelayMs = 400;
        private const float ChirpStartHz = 400f;
        private const float ChirpEndHz = 10000f;
        private const float ChirpEdgeSeconds = 0.002f;
        private const double BandLowHz = 1500.0;
        private const double BandHighHz = 10000.0;

        public static float[] Chirp(int rate)
        {
            int length = (int)(ChirpSeconds * rate);
            int edge = (int)(ChirpEdgeSeconds * rate);
            float topHz = Math.Min(ChirpEndHz, 0.45f * rate);
            float sweepPerSecond = (ChirpEndHz - ChirpStartHz) / ChirpSeconds;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / rate;
                float hz = ChirpStartHz + sweepPerSecond * t;
                if (hz > topHz)
                    break;
                float fade = Math.Min(1f, Math.Min(i, length - 1 - i) / (float)edge);
                fade = Math.Min(fade, (topHz - hz) / (sweepPerSecond * ChirpEdgeSeconds));
                double phase = 2.0 * Math.PI * (ChirpStartHz * t + 0.5 * sweepPerSecond * t * t);
                samples[i] = 0.8f * (float)Math.Sin(phase) * (float)(0.5 - 0.5 * Math.Cos(Math.PI * fade));
            }
            return samples;
        }

        public const float MinConfidence = 0.5f;

        public struct Match
        {
            public int ClickSample;
            public int ChirpSample;
            public float ChirpScore;
            public float ChirpClarityDb;
            public float ClickLevelDb;
            public float LevelTerm;
            public float ChirpTerm;
            public float Confidence { get { return Math.Min(LevelTerm, ChirpTerm); } }
            public bool Heard { get { return ClickSample >= 0 && ChirpSample >= 0; } }
            public bool Accepted { get { return Heard && Confidence >= MinConfidence; } }
        }

        public static Match Locate(float[] mic, int recorded, int rate, int pressSample, int releaseSample, float[] chirp)
        {
            var match = new Match { ClickSample = -1, ChirpSample = -1 };
            int quietFrom = pressSample - (int)(0.300 * rate), quietTo = pressSample - (int)(0.110 * rate);
            int clickFrom = Math.Max(releaseSample - (int)(0.040 * rate), (pressSample + releaseSample) / 2);
            int searchTo = Math.Min(releaseSample + (int)(SearchSeconds * rate), recorded - chirp.Length);
            if (quietFrom < 1 || searchTo - releaseSample < chirp.Length)
                return match;

            float[] band = BandLimit(mic, releaseSample, searchTo - releaseSample + chirp.Length, rate);
            int arrival = FindChirpArrival(band, searchTo - releaseSample, chirp, (int)(0.001 * rate), out match.ChirpScore, out match.ChirpClarityDb);
            match.ChirpSample = arrival < 0 ? -1 : releaseSample + arrival;

            int clickTo = match.ChirpSample >= 0 ? match.ChirpSample - (int)(0.003 * rate) : releaseSample + (int)(0.300 * rate);
            match.ClickSample = FindClickOnset(mic, quietFrom, quietTo, clickFrom, clickTo, rate);
            if (!match.Heard)
                return match;

            float floor = QuietFloor(mic, quietFrom, quietTo, rate);
            match.ClickLevelDb = Decibel(PeakEnergy(mic, match.ClickSample, match.ClickSample + rate / 200) / floor);
            match.LevelTerm = Clamp((match.ClickLevelDb - 10f) / 15f);
            match.ChirpTerm = Clamp((match.ChirpClarityDb - 22f) / 12f);
            return match;
        }

        public static void AddMicDelayScores(float[] scores, float[] mic, int recorded, int rate, int pressSample, int releaseSample)
        {
            int jitter = rate / 100, frame = rate / 500, gap = rate / 500, back = rate * 12 / 1000;
            int from = pressSample - jitter - back, to = releaseSample + MaxMicDelayMs * rate / 1000 + jitter + frame;
            if (from < 0 || to > recorded)
                return;
            var squares = new double[to - from + 1];
            for (int i = from; i < to; i++)
                squares[i - from + 1] = squares[i - from] + (double)mic[i] * mic[i];
            var rise = new float[to - from];
            for (int i = from + back; i + frame <= to; i++)
            {
                double now = (squares[i - from + frame] - squares[i - from]) / frame;
                double before = (squares[i - from - gap] - squares[i - from - back]) / (back - gap);
                rise[i - from] = (float)Math.Log10((now + 1e-12) / (before + 1e-12));
            }
            for (int ms = 0; ms < scores.Length; ms++)
            {
                int delay = ms * rate / 1000;
                float pressRise = WindowMax(rise, pressSample + delay - jitter - from, 2 * jitter);
                float releaseRise = WindowMax(rise, releaseSample + delay - jitter - from, 2 * jitter);
                scores[ms] += Math.Max(0f, Math.Min(pressRise, releaseRise));
            }
        }

        public static int MicDelay(float[] scores, int clicks, int rate)
        {
            int best = 0;
            for (int ms = 1; ms < scores.Length; ms++)
                if (scores[ms] > scores[best])
                    best = ms;
            return clicks == 0 || scores[best] < 0.5f * clicks ? 0 : best * rate / 1000;
        }

        private static float WindowMax(float[] values, int from, int length)
        {
            float max = float.MinValue;
            for (int i = Math.Max(from, 0); i < Math.Min(from + length, values.Length); i++)
                max = Math.Max(max, values[i]);
            return max;
        }

        public static bool Consistent(List<double> acceptedMs, double delayMs, double toleranceMs)
        {
            if (acceptedMs.Count < 3)
                return true;
            var sorted = new List<double>(acceptedMs);
            sorted.Sort();
            return Math.Abs(delayMs - sorted[sorted.Count / 2]) <= toleranceMs;
        }

        private static float QuietFloor(float[] mic, int quietFrom, int quietTo, int rate)
        {
            int frame = Math.Max(8, rate / 1000);
            var frames = new List<float>();
            for (int start = quietFrom; start + frame <= quietTo; start += frame / 4)
                frames.Add(FrameEnergy(mic, start, frame));
            frames.Sort();
            return Math.Max(frames[frames.Count / 2], 1e-12f);
        }

        private static float PeakEnergy(float[] mic, int from, int to)
        {
            int frame = Math.Max(8, (to - from) / 5);
            float peak = 0f;
            for (int start = from; start + frame <= to; start += frame / 2)
                peak = Math.Max(peak, FrameEnergy(mic, start, frame));
            return peak;
        }

        private static float Decibel(float ratio)
        {
            return 10f * (float)Math.Log10(Math.Max(ratio, 1e-12f));
        }

        private static float Clamp(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }

        private static int FindClickOnset(float[] mic, int quietFrom, int quietTo, int from, int to, int rate)
        {
            var quietSteps = new float[quietTo - quietFrom];
            for (int i = quietFrom; i < quietTo; i++)
                quietSteps[i - quietFrom] = Math.Abs(mic[i] - mic[i - 1]);
            Array.Sort(quietSteps);
            float sampleStep = 2f * Math.Max(quietSteps[(int)(quietSteps.Length * 0.99)], 1e-6f);

            int onset = -1;
            foreach (int frame in new[] { rate / 1000, rate / 500 })
            {
                int found = FirstLoudFrame(mic, quietFrom, quietTo, from, to, Math.Max(frame, 8));
                if (found >= 0 && (onset < 0 || found < onset))
                    onset = found;
            }
            if (onset < 0)
                return -1;
            for (int i = Math.Max(onset - rate / 2000, 1); i < Math.Min(onset + rate / 500, to); i++)
                if (Math.Abs(mic[i] - mic[i - 1]) > sampleStep)
                    return i;
            return onset;
        }

        private static int FirstLoudFrame(float[] mic, int quietFrom, int quietTo, int from, int to, int frame)
        {
            int hop = Math.Max(2, frame / 4), before = frame * 5;
            if (to - from < frame)
                return -1;
            var quietFrames = new List<float>();
            for (int start = quietFrom; start + frame <= quietTo; start += hop)
                quietFrames.Add(FrameEnergy(mic, start, frame));
            quietFrames.Sort();
            float loud = Math.Max(3f * quietFrames[(int)(quietFrames.Count * 0.99)], 8f * quietFrames[quietFrames.Count / 2]);
            loud = Math.Max(loud, 1e-12f);
            for (int start = from; start + frame <= to; start += hop)
            {
                float energy = FrameEnergy(mic, start, frame);
                if (energy >= loud && energy >= 6f * FrameEnergy(mic, start - before, before))
                    return start;
            }
            return -1;
        }

        private static float FrameEnergy(float[] mic, int start, int frame)
        {
            float sum = 0f;
            for (int i = start; i < start + frame; i++)
            {
                float step = mic[i] - mic[i - 1];
                sum += step * step;
            }
            return sum / frame;
        }

        private static int FindChirpArrival(float[] band, int lags, float[] chirp, int peakSpan, out float score, out float clarityDb)
        {
            score = clarityDb = 0f;
            float[] envelope = MatchEnvelope(band, lags, chirp);

            var summed = new double[lags + 1];
            for (int lag = 0; lag < lags; lag++)
                summed[lag + 1] = summed[lag] + envelope[lag];
            var sharp = new bool[lags];
            for (int lag = 0; lag < lags; lag++)
            {
                int from = Math.Max(0, lag - chirp.Length), to = Math.Max(from + 1, lag - 2 * peakSpan);
                sharp[lag] = envelope[lag] >= 6.0 * (summed[to] - summed[from]) / (to - from);
            }

            double chirpEnergy = 0;
            foreach (float s in chirp)
                chirpEnergy += s * s;
            double windowEnergy = 0;
            for (int k = 0; k < chirp.Length; k++)
                windowEnergy += band[k] * band[k];

            int strongest = -1;
            double strongestScore = 0;
            for (int lag = 0; lag < lags; lag++)
            {
                if (sharp[lag] && (strongest < 0 || envelope[lag] > envelope[strongest]))
                {
                    strongest = lag;
                    strongestScore = envelope[lag] / Math.Sqrt(chirpEnergy * Math.Max(windowEnergy, 1e-12));
                }
                windowEnergy += band[lag + chirp.Length] * band[lag + chirp.Length] - band[lag] * band[lag];
            }

            var sorted = (float[])envelope.Clone();
            Array.Sort(sorted);
            if (strongest < 0 || strongestScore < 0.08 || envelope[strongest] < 12f * sorted[lags / 2])
                return -1;
            score = (float)strongestScore;
            clarityDb = 20f * (float)Math.Log10(envelope[strongest] / Math.Max(sorted[lags / 2], 1e-12f));

            for (int lag = 0; lag < lags; lag++)
            {
                if (!sharp[lag] || envelope[lag] < 0.25f * envelope[strongest])
                    continue;
                int peak = lag;
                for (int k = lag; k < Math.Min(lag + peakSpan, lags); k++)
                    if (envelope[k] > envelope[peak])
                        peak = k;
                return peak;
            }
            return -1;
        }

        private static float[] BandLimit(float[] mic, int from, int count, int rate)
        {
            int size = 1;
            while (size < count)
                size <<= 1;
            var re = new double[size];
            var im = new double[size];
            for (int i = 0; i < count; i++)
                re[i] = mic[from + i];
            Fft(re, im, false);
            for (int k = 0; k < size; k++)
            {
                double hz = Math.Min(k, size - k) * (double)rate / size;
                if (hz < BandLowHz || hz > BandHighHz)
                    re[k] = im[k] = 0;
            }
            Fft(re, im, true);
            var band = new float[count];
            for (int i = 0; i < count; i++)
                band[i] = (float)re[i];
            return band;
        }

        private static float[] MatchEnvelope(float[] band, int lags, float[] chirp)
        {
            int size = 1;
            while (size < lags + chirp.Length)
                size <<= 1;
            var segmentRe = new double[size];
            var segmentIm = new double[size];
            for (int i = 0; i < lags + chirp.Length - 1; i++)
                segmentRe[i] = band[i];
            var chirpRe = new double[size];
            var chirpIm = new double[size];
            for (int i = 0; i < chirp.Length; i++)
                chirpRe[i] = chirp[i];

            Fft(segmentRe, segmentIm, false);
            Fft(chirpRe, chirpIm, false);
            for (int k = 0; k < size; k++)
            {
                double re = segmentRe[k] * chirpRe[k] + segmentIm[k] * chirpIm[k];
                double im = segmentIm[k] * chirpRe[k] - segmentRe[k] * chirpIm[k];
                double analytic = k == 0 || k == size / 2 ? 1 : k < size / 2 ? 2 : 0;
                segmentRe[k] = re * analytic;
                segmentIm[k] = im * analytic;
            }
            Fft(segmentRe, segmentIm, true);

            var envelope = new float[lags];
            for (int lag = 0; lag < lags; lag++)
                envelope[lag] = (float)Math.Sqrt(segmentRe[lag] * segmentRe[lag] + segmentIm[lag] * segmentIm[lag]);
            return envelope;
        }

        private static void Fft(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1)
                    j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    double swap = re[i]; re[i] = re[j]; re[j] = swap;
                    swap = im[i]; im[i] = im[j]; im[j] = swap;
                }
            }
            for (int length = 2; length <= n; length <<= 1)
            {
                double angle = (inverse ? 2 : -2) * Math.PI / length;
                double stepRe = Math.Cos(angle), stepIm = Math.Sin(angle);
                for (int start = 0; start < n; start += length)
                {
                    double wRe = 1, wIm = 0;
                    for (int k = 0; k < length / 2; k++)
                    {
                        int a = start + k, b = a + length / 2;
                        double tRe = re[b] * wRe - im[b] * wIm;
                        double tIm = re[b] * wIm + im[b] * wRe;
                        re[b] = re[a] - tRe; im[b] = im[a] - tIm;
                        re[a] += tRe; im[a] += tIm;
                        double nextRe = wRe * stepRe - wIm * stepIm;
                        wIm = wRe * stepIm + wIm * stepRe;
                        wRe = nextRe;
                    }
                }
            }
            if (inverse)
                for (int i = 0; i < n; i++)
                {
                    re[i] /= n;
                    im[i] /= n;
                }
        }
    }
}
