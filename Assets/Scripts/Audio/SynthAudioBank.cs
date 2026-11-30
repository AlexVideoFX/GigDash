using UnityEngine;

namespace GigDash.Audio
{
    /// <summary>
    /// Procedural PCM audio generator so GigDash has crisp chiptune-rock rhythm and vinyl SFX
    /// immediately while the custom music track is in production.
    /// </summary>
    public static class SynthAudioBank
    {
        const int SampleRate = 44100;

        public static AudioClip PickupBlip { get; private set; }
        public static AudioClip PerfectHit { get; private set; }
        public static AudioClip GoodHit { get; private set; }
        public static AudioClip RecordScratch { get; private set; }
        public static AudioClip MilestoneSting { get; private set; }
        public static AudioClip FailSting { get; private set; }
        public static AudioClip UiClick { get; private set; }
        public static AudioClip AmbientBed { get; private set; }

        public static void EnsureInitialized()
        {
            if (PickupBlip != null) return;

            PickupBlip = CreateSweepClip("SFX_PickupBlip", 0.095f, 880f, 1320f, 0.45f, false);
            PerfectHit = CreatePerfectChordClip("SFX_PerfectHit");
            GoodHit = CreateWhooshClip("SFX_GoodHit", 0.14f);
            RecordScratch = CreateScratchClip("SFX_RecordScratch", 0.34f);
            MilestoneSting = CreateTriadSting("SFX_MilestoneSting", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.11f);
            FailSting = CreateTriadSting("SFX_FailSting", new[] { 392f, 349.23f, 261.63f }, 0.18f);
            UiClick = CreateNoiseClick("SFX_UiClick", 0.025f);
            AmbientBed = CreateAmbientNightBed("AMB_RooftopBed", 4.0f);
        }

        public static AudioClip BuildBeatLoop(float bpm)
        {
            float beatSec = 60f / Mathf.Max(60f, bpm);
            int beats = 8; // 2 bars of 4/4
            float totalSec = beatSec * beats;
            int totalSamples = Mathf.RoundToInt(totalSec * SampleRate);
            var data = new float[totalSamples];

            float[] bassNotes = { 110f, 110f, 130.81f, 146.83f, 110f, 164.81f, 146.83f, 130.81f };
            var rng = new System.Random(1337);

            // Pre-generate reproducible noise buffer for snare/hats
            var noise = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
                noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);

            for (int b = 0; b < beats; b++)
            {
                int beatStart = Mathf.RoundToInt(b * beatSec * SampleRate);

                // Kick on 1, 3 (and syncopated eighth on 2-and / 6-and)
                if (b % 2 == 0)
                    AddKick(data, beatStart, 0.22f, 0.55f);
                else
                    AddSnare(data, noise, beatStart, 0.16f, 0.40f);

                // Offbeat kick on beat 2.5 and 6.5
                if (b == 1 || b == 5)
                    AddKick(data, beatStart + Mathf.RoundToInt(beatSec * 0.5f * SampleRate), 0.18f, 0.42f);

                // Eighth-note hi-hats
                AddHat(data, noise, beatStart, 0.045f, 0.14f);
                AddHat(data, noise, beatStart + Mathf.RoundToInt(beatSec * 0.5f * SampleRate), 0.055f, 0.18f);

                // Driving 8-bit square/saw bass pulse on eighth notes
                float bassFreq = bassNotes[b % bassNotes.Length];
                AddBassPulse(data, beatStart, beatSec * 0.46f, bassFreq, 0.20f);
                AddBassPulse(data, beatStart + Mathf.RoundToInt(beatSec * 0.5f * SampleRate), beatSec * 0.42f, bassFreq * 1.5f, 0.14f);
            }

            // Soft clip + loop-edge micro-fade
            for (int i = 0; i < totalSamples; i++)
                data[i] = Mathf.Clamp(data[i], -0.92f, 0.92f);
            ApplyEdgeFade(data, 0.004f);

            var clip = AudioClip.Create("BGM_SynthLoop", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void AddKick(float[] buf, int start, float dur, float amp)
        {
            int len = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), buf.Length - start);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float freq = Mathf.Lerp(145f, 44f, Mathf.Pow(t, 0.35f));
                phase += freq / SampleRate;
                float env = Mathf.Pow(1f - t, 2.2f);
                buf[start + i] += Mathf.Sin(phase * Mathf.PI * 2f) * env * amp;
            }
        }

        static void AddSnare(float[] buf, float[] noise, int start, float dur, float amp)
        {
            int len = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), buf.Length - start);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                phase += 195f / SampleRate;
                float env = Mathf.Pow(1f - t, 2.6f);
                float body = Mathf.Sin(phase * Mathf.PI * 2f) * 0.35f;
                float snap = noise[start + i] * 0.65f;
                buf[start + i] += (body + snap) * env * amp;
            }
        }

        static void AddHat(float[] buf, float[] noise, int start, float dur, float amp)
        {
            int len = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), buf.Length - start);
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                float hp = noise[start + i] - prev;
                prev = noise[start + i];
                float env = Mathf.Pow(1f - t, 3.0f);
                buf[start + i] += hp * 0.5f * env * amp;
            }
        }

        static void AddBassPulse(float[] buf, int start, float dur, float freq, float amp)
        {
            int len = Mathf.Min(Mathf.RoundToInt(dur * SampleRate), buf.Length - start);
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                phase = (phase + freq / SampleRate) % 1f;
                float sq = phase < 0.5f ? 1f : -1f;
                float tri = 1f - 4f * Mathf.Abs(phase - 0.5f);
                float env = Mathf.Min(1f, t * 20f) * Mathf.Pow(1f - t, 1.3f);
                buf[start + i] += (sq * 0.45f + tri * 0.55f) * env * amp;
            }
        }

        static AudioClip CreateSweepClip(string name, float dur, float f0, float f1, float amp, bool square)
        {
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(f0, f1, t);
                phase = (phase + freq / SampleRate) % 1f;
                float wave = square ? (phase < 0.5f ? 1f : -1f) : Mathf.Sin(phase * Mathf.PI * 2f);
                float env = 1f - t;
                data[i] = wave * env * amp;
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreatePerfectChordClip(string name)
        {
            float dur = 0.22f;
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            float p1 = 0f, p2 = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                p1 = (p1 + 587.33f / SampleRate) % 1f;
                p2 = (p2 + 880f / SampleRate) % 1f;
                float tone = (Mathf.Sin(p1 * Mathf.PI * 2f) + (p2 < 0.5f ? 0.5f : -0.5f)) * 0.35f;
                float clap = i < SampleRate * 0.035f ? ((float)rng.NextDouble() * 2f - 1f) * 0.45f * (1f - i / (SampleRate * 0.035f)) : 0f;
                data[i] = (tone * Mathf.Pow(1f - t, 1.5f) + clap);
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateWhooshClip(string name, float dur)
        {
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            var rng = new System.Random(99);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, n, 0.18f);
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = lp * env * 0.4f;
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateScratchClip(string name, float dur)
        {
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            var rng = new System.Random(777);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                // Classic zig-zag turntable scratch chirp
                float freq = 520f - 380f * t + Mathf.Sin(t * Mathf.PI * 6f) * 190f;
                phase = (phase + Mathf.Max(40f, freq) / SampleRate) % 1f;
                float saw = phase * 2f - 1f;
                float grit = ((float)rng.NextDouble() * 2f - 1f) * 0.25f;
                float env = Mathf.Pow(1f - t, 1.1f);
                data[i] = (saw * 0.5f + grit) * env * 0.55f;
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateTriadSting(string name, float[] freqs, float noteDur)
        {
            float overlap = 0.03f;
            float totalDur = freqs.Length * (noteDur - overlap) + overlap + 0.08f;
            int samples = Mathf.RoundToInt(totalDur * SampleRate);
            var data = new float[samples];
            for (int n = 0; n < freqs.Length; n++)
            {
                int start = Mathf.RoundToInt(n * (noteDur - overlap) * SampleRate);
                int len = Mathf.Min(Mathf.RoundToInt((noteDur + 0.08f) * SampleRate), samples - start);
                float phase = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / len;
                    phase = (phase + freqs[n] / SampleRate) % 1f;
                    float wave = Mathf.Sin(phase * Mathf.PI * 2f) * 0.7f + (phase < 0.5f ? 0.3f : -0.3f);
                    float env = Mathf.Pow(1f - t, 1.6f);
                    data[start + i] += wave * env * 0.35f;
                }
            }
            ApplyEdgeFade(data, 0.005f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateNoiseClick(string name, float dur)
        {
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            var rng = new System.Random(123);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                data[i] = ((float)rng.NextDouble() * 2f - 1f) * (1f - t) * 0.35f;
            }
            ApplyEdgeFade(data, 0.004f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip CreateAmbientNightBed(string name, float dur)
        {
            int samples = Mathf.RoundToInt(dur * SampleRate);
            var data = new float[samples];
            var rng = new System.Random(55);
            float brown = 0f;
            for (int i = 0; i < samples; i++)
            {
                float w = (float)rng.NextDouble() * 2f - 1f;
                brown = Mathf.Clamp(brown * 0.985f + w * 0.04f, -0.5f, 0.5f);
                data[i] = brown * 0.28f;
            }
            ApplyEdgeFade(data, 0.05f);
            var clip = AudioClip.Create(name, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void ApplyEdgeFade(float[] data, float fadeSeconds)
        {
            int fadeSamples = Mathf.Min(Mathf.RoundToInt(fadeSeconds * SampleRate), data.Length / 2);
            for (int i = 0; i < fadeSamples; i++)
            {
                float k = (float)i / fadeSamples;
                data[i] *= k;
                data[data.Length - 1 - i] *= k;
            }
        }
    }
}
