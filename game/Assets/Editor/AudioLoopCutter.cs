using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Sound pass 2026-11-22: cuts a short seamless loop out of a long ambience recording, so a 40-second file does not
    // sit decompressed in memory for a sound that only has to keep going. The segment's tail is crossfaded (equal
    // power) into its head, so the cut loops without a click. A cut with no crossfade is a one-shot trimmed of its
    // silent lead-in instead (length 0 = to the end), with a few milliseconds of fade-in so the cut does not click.
    // Re-running overwrites the same WAV from the same source.
    public static class AudioLoopCutter
    {
        public readonly struct Cut
        {
            public readonly string Source;
            public readonly string Output;
            public readonly float Start;
            public readonly float Length;
            public readonly float Crossfade;

            public Cut(string source, string output, float start, float length, float crossfade)
            {
                Source = source;
                Output = output;
                Start = start;
                Length = length;
                Crossfade = crossfade;
            }
        }

        // The originals stay outside the project (tmp/sound-candidates); only the cut loops are imported.
        public const string SourceRoot = "../tmp/sound-candidates";

        public static readonly Cut[] Cuts =
        {
            new($"{SourceRoot}/soundreality-fire-sound-334130.mp3", "Assets/Audio/SFX/SFX_Trap_Fire_Loop.wav", 4f, 8f, 1f),
            new($"{SourceRoot}/freesound_community-earth-rumble-6953.mp3", "Assets/Audio/SFX/SFX_Ambush_Move_Loop.wav", 4f, 6f, 1f),
            new($"{SourceRoot}/lordsonny_two-debris-break-253779.mp3", "Assets/Audio/SFX/SFX_Obstacle_Break.wav", 0.49f, 0f, 0f),
            // 2026-12-06: the crayon hero's whirlwinds, looped while any is out.
            new($"{SourceRoot}/The_sound_of_a_torna_#1-1796486308890.mp3", "Assets/Audio/SFX/SFX_Boss_Crayon_Tornado_Loop.wav", 2f, 12f, 1.5f),
        };

        // One layer of a blend: `length` seconds (0 = to the end) of the source from `clipStart`, placed `at` seconds
        // into the output, its first `fadeIn` seconds rising and its last `fadeOut` seconds falling linearly (the
        // sound mixer's candidate fades).
        public readonly struct Layer
        {
            public readonly string Source;
            public readonly float ClipStart, At, Length, FadeIn, FadeOut, Gain;

            public Layer(string source, float clipStart, float at, float length, float fadeIn, float fadeOut,
                float gain = 1f)
            {
                Source = source;
                ClipStart = clipStart;
                At = at;
                Length = length;
                FadeIn = fadeIn;
                FadeOut = fadeOut;
                Gain = gain;
            }
        }

        // Several sources mixed into one clip, as auditioned in the sound mixer's scenes (tools/sound-mixer). `Gain`
        // scales the mix past what a cue volume (at most 1) can do; peaks over LimitThreshold are bent softly under
        // LimitCeiling instead of clipping.
        public static readonly (string Output, float Gain, Layer[] Layers)[] Blends =
        {
            // 2026-12-06 crayon hero plunge landing: the front of #3 (0-4s), then the back of #1 from 3.7s laid in
            // 2.5s early, so its swell (about 4.3s into #1) lands at about 1.8s, while the shockwave is spreading,
            // over #3's fading tail (2026-12-06 user: the swell came after the shockwave had gone).
            // At gain 1 the landing was lost in play even at cue volume 1 (2026-12-06 user), so it is mixed 3x
            // (+9.5 dB); the limiter touches about 3% of the samples, mostly the second swell at 4.5s.
            ("Assets/Audio/SFX/SFX_Boss_Crayon_Plunge_Land.wav", 3f, new[]
            {
                new Layer($"{SourceRoot}/The_second_half_begi_#3-1796486986999.mp3", 0f, 0f, 4f, 0f, 0.3f),
                new Layer($"{SourceRoot}/The_second_half_begi_#1-1796486986996.mp3", 3.7f, 1.2f, 0f, 0.3f, 0f),
            }),
        };

        private const float TrimFadeInSeconds = 0.005f;

        [MenuItem("Trickal Fan Game/Audio/Cut Ambience Loops")]
        public static void CutAll()
        {
            foreach (Cut cut in Cuts) CutOne(cut);
            foreach ((string output, float gain, Layer[] layers) in Blends) BlendOne(output, gain, layers);
            AssetDatabase.Refresh();
            Debug.Log($"Cut {Cuts.Length} ambience loops and mixed {Blends.Length} blends.");
        }

        // Only the blends, for retiming one without rewriting the loops (a file still open elsewhere blocks the rest).
        [MenuItem("Trickal Fan Game/Audio/Mix Blends")]
        public static void BlendAll()
        {
            foreach ((string output, float gain, Layer[] layers) in Blends) BlendOne(output, gain, layers);
            AssetDatabase.Refresh();
            Debug.Log($"Mixed {Blends.Length} blends.");
        }

        // Logs each source's loudness per second, to choose where a cut starts.
        public static void LogEnvelopes() => LogEnvelopes(1f, float.PositiveInfinity);

        // Logs the first two seconds in 10ms steps, to find where a one-shot's sound begins.
        public static void LogLeadIns() => LogEnvelopes(0.01f, 2f);

        private static void LogEnvelopes(float window, float span)
        {
            foreach (Cut cut in Cuts)
            {
                (float[] data, int channels, int rate) = Load(cut.Source);
                StringBuilder line = new($"Envelope {Path.GetFileName(cut.Source)} ({data.Length / channels / (float)rate:0.0}s, {window}s steps):");
                int step = Mathf.Max(1, Mathf.RoundToInt(window * rate)) * channels;
                int limit = (int)Math.Min(data.Length, span * rate * channels);
                for (int from = 0; from < limit; from += step)
                {
                    double sum = 0;
                    int to = Math.Min(data.Length, from + step);
                    for (int i = from; i < to; i++) sum += data[i] * data[i];
                    line.Append($" {Math.Sqrt(sum / Math.Max(1, to - from)):0.000}");
                }

                Debug.Log(line.ToString());
            }
        }

        private static (float[] Data, int Channels, int Rate) Load(string projectRelative)
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", projectRelative));
            if (!File.Exists(full)) throw new InvalidOperationException($"Loop source is missing: {full}");
            // AudioClips import only from inside Assets, so the source is copied in for the read and removed again.
            string temp = $"Assets/__LoopCutterSource{Path.GetExtension(full)}";
            File.Copy(full, temp, true);
            try
            {
                AssetDatabase.ImportAsset(temp, ImportAssetOptions.ForceSynchronousImport);
                if (AssetImporter.GetAtPath(temp) is AudioImporter importer)
                {
                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }

                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(temp);
                if (clip == null || !clip.LoadAudioData())
                    throw new InvalidOperationException($"Could not decode {full}.");
                float[] data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) throw new InvalidOperationException($"Could not read samples of {full}.");
                return (data, clip.channels, clip.frequency);
            }
            finally
            {
                AssetDatabase.DeleteAsset(temp);
            }
        }

        private static void CutOne(Cut cut)
        {
            (float[] data, int channels, int rate) = Load(cut.Source);
            int start = Mathf.RoundToInt(cut.Start * rate);
            int length = Mathf.RoundToInt(cut.Length * rate);
            int fade = Mathf.RoundToInt(cut.Crossfade * rate);
            int frames = data.Length / channels;
            if (fade <= 0)
            {
                if (length <= 0) length = frames - start;
                if (start < 0 || length <= 0 || start + length > frames)
                    throw new InvalidOperationException($"{cut.Output}: the trim does not fit in {frames / (float)rate:0.0}s.");
                int fadeIn = Mathf.Max(1, Mathf.RoundToInt(TrimFadeInSeconds * rate));
                float[] trimmed = new float[length * channels];
                for (int frame = 0; frame < length; frame++)
                for (int channel = 0; channel < channels; channel++)
                    trimmed[frame * channels + channel] = data[(start + frame) * channels + channel] *
                                                          Mathf.Clamp01(frame / (float)fadeIn);
                WriteWav(cut.Output, trimmed, channels, rate);
                return;
            }

            if (fade > length || start + length + fade > frames)
                throw new InvalidOperationException($"{cut.Output}: the cut does not fit in {frames / (float)rate:0.0}s.");

            // out[i] = seg[i] past the crossfade; within it, the segment's head fades in under the audio that follows
            // its end, so the last frame of the loop runs straight on into its first.
            float[] output = new float[length * channels];
            for (int frame = 0; frame < length; frame++)
            {
                float t = frame < fade ? frame / (float)fade : 1f;
                float fadeIn = Mathf.Sin(t * Mathf.PI * 0.5f), fadeOut = Mathf.Cos(t * Mathf.PI * 0.5f);
                for (int channel = 0; channel < channels; channel++)
                {
                    float head = data[(start + frame) * channels + channel];
                    float tail = frame < fade ? data[(start + length + frame) * channels + channel] : 0f;
                    output[frame * channels + channel] = head * fadeIn + tail * fadeOut;
                }
            }

            WriteWav(cut.Output, output, channels, rate);
        }

        private const float LimitThreshold = 0.7f;
        private const float LimitCeiling = 0.98f;

        private static float SoftLimit(float sample)
        {
            float size = Mathf.Abs(sample);
            if (size <= LimitThreshold) return sample;
            float room = LimitCeiling - LimitThreshold;
            float bent = LimitThreshold + room * (float)Math.Tanh((size - LimitThreshold) / room);
            return Mathf.Sign(sample) * bent;
        }

        private static void BlendOne(string output, float outputGain, Layer[] layers)
        {
            var sources = new (float[] Data, int Channels, int Rate)[layers.Length];
            for (int i = 0; i < layers.Length; i++) sources[i] = Load(layers[i].Source);
            int channels = sources[0].Channels, rate = sources[0].Rate;
            var spans = new (int From, int Count, int At)[layers.Length];
            int total = 0;
            for (int i = 0; i < layers.Length; i++)
            {
                if (sources[i].Rate != rate || sources[i].Channels != channels)
                    throw new InvalidOperationException($"{output}: every layer must share {rate} Hz, {channels} channels.");
                int frames = sources[i].Data.Length / channels;
                int from = Mathf.RoundToInt(layers[i].ClipStart * rate);
                int count = layers[i].Length > 0f ? Mathf.RoundToInt(layers[i].Length * rate) : frames - from;
                if (from < 0 || count <= 0 || from + count > frames)
                    throw new InvalidOperationException($"{output}: layer {i} does not fit in {frames / (float)rate:0.00}s.");
                spans[i] = (from, count, Mathf.RoundToInt(layers[i].At * rate));
                total = Math.Max(total, spans[i].At + count);
            }

            float[] mixed = new float[total * channels];
            for (int i = 0; i < layers.Length; i++)
            {
                (int from, int count, int at) = spans[i];
                float rise = layers[i].FadeIn * rate, fall = layers[i].FadeOut * rate;
                for (int frame = 0; frame < count; frame++)
                {
                    float gain = layers[i].Gain;
                    if (rise > 0f) gain *= Mathf.Clamp01(frame / rise);
                    if (fall > 0f) gain *= Mathf.Clamp01((count - frame) / fall);
                    for (int channel = 0; channel < channels; channel++)
                        mixed[(at + frame) * channels + channel] += sources[i].Data[(from + frame) * channels + channel] * gain;
                }
            }

            for (int i = 0; i < mixed.Length; i++) mixed[i] = SoftLimit(mixed[i] * outputGain);
            WriteWav(output, mixed, channels, rate);
        }

        internal static void WriteWav(string path, float[] samples, int channels, int rate)
        {
            using FileStream stream = File.Create(path);
            using BinaryWriter writer = new(stream);
            int bytes = samples.Length * 2;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + bytes);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(rate);
            writer.Write(rate * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(bytes);
            foreach (float sample in samples)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(sample * 32767f), short.MinValue, short.MaxValue));
        }
    }
}
