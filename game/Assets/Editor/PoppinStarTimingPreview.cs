using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    internal sealed class PowerTimingPreview : IDisposable
    {
        private static readonly Vector3[] Targets = { new(-4f, -1.4f), new(3.9f, -1.9f), new(5.7f, 2.3f) };
        private readonly Scene scene;
        private readonly Camera camera;
        private readonly Action<float, float> draw;
        public RenderTexture Texture { get; }

        public PowerTimingPreview(CombatSfxCue cue = CombatSfxCue.PowerPoppinFall)
        {
            scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var owner = new GameObject("Poppin Star preview");
                SceneManager.MoveGameObjectToScene(owner, scene);
                var cameraObject = new GameObject("Power preview camera");
                cameraObject.transform.SetParent(owner.transform, false);
                camera = cameraObject.AddComponent<Camera>();
                camera.scene = scene;
                cameraObject.AddComponent<UniversalAdditionalCameraData>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 5.6f;
                camera.transform.position = new Vector3(0f, 0.5f, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.19f, .17f, .24f);
                Texture = new RenderTexture(960, 540, 24);
                camera.targetTexture = Texture;

                Sprite targetSprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/Art/Enemies/FairyKingdom/Walking/LowBloodSugarFairy_Walk_2.png");
                if (cue is CombatSfxCue.PowerOverdrive or CombatSfxCue.PowerBlanketCast or CombatSfxCue.PowerCast)
                {
                    Sprite erpin = AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Characters/Erpin_Walking.png")
                        .OfType<Sprite>().FirstOrDefault();
                    SpriteRenderer player = CreateActor(owner, Vector3.zero, erpin ?? targetSprite, "Erpin", 2f);
                    draw = CreatePlayerEffect(cue, player);
                }
                else
                {
                    var enemies = new Health[Targets.Length];
                    for (int i = 0; i < Targets.Length; i++)
                        enemies[i] = CreateActor(owner, Targets[i], targetSprite, "Target", 1.6f).gameObject.AddComponent<Health>();
                    draw = CreateRoomEffect(cue, owner, enemies);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Render(float time, float fallSeconds)
        {
            draw(time, fallSeconds);
            camera.Render();
        }

        private static SpriteRenderer CreateActor(GameObject owner, Vector3 position, Sprite sprite, string label, float height)
        {
            var actor = new GameObject(label);
            actor.transform.SetParent(owner.transform, false);
            actor.transform.position = position;
            SpriteRenderer renderer = actor.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 10;
            if (sprite != null) actor.transform.localScale = Vector3.one * (height / sprite.bounds.size.y);
            return renderer;
        }

        private static Action<float, float> CreatePlayerEffect(CombatSfxCue cue, SpriteRenderer player)
        {
            if (cue == CombatSfxCue.PowerOverdrive)
            {
                OverdriveEffect effect = OverdriveEffect.Begin(player.gameObject, player);
                float duration = DurationOf(Week27Power1Setup.SuddenAccelerationId, ItemEffectType.PowerOverdrive);
                return (at, _) => effect.RenderPreviewAt(at, duration);
            }
            if (cue == CombatSfxCue.PowerBlanketCast)
            {
                BlanketWarmthEffect effect = BlanketWarmthEffect.Begin(player.gameObject, player);
                float duration = DurationOf(Week27Power1Setup.SecurityBlanketId, ItemEffectType.PowerProtectiveBlanket);
                return (at, _) => effect.RenderPreviewAt(at, duration);
            }
            ShieldBubble bubble = ShieldBubble.Create(player);
            return (at, _) => bubble.RenderShield(at, at, false, float.NegativeInfinity);
        }

        private Action<float, float> CreateRoomEffect(CombatSfxCue cue, GameObject owner, Health[] enemies)
        {
            if (cue == CombatSfxCue.PowerSolarPlexusHit)
            {
                SolarPlexusEffect effect = SolarPlexusEffect.Play(owner, enemies.Select((enemy, index) =>
                    (enemy, PlayerPowerEffects.PunchWindupSeconds + index * PlayerPowerEffects.PunchStaggerSeconds)));
                return (at, _) => effect.RenderPreviewAt(at);
            }
            if (cue == CombatSfxCue.PowerDivineStrike)
            {
                DivinePunishmentEffect effect = DivinePunishmentEffect.Play(enemies[0], owner);
                float cameraTop = camera.transform.position.y + camera.orthographicSize;
                return (at, _) => effect.RenderPreviewAt(at, cameraTop);
            }
            PoppinStarEffect meteor = PoppinStarEffect.BeginPreview(owner, new Rect(-9f, -4.5f, 18f, 9f),
                camera.orthographicSize * 2f);
            return (at, fallSeconds) => meteor.RenderPreviewAt(at, fallSeconds, Targets);
        }

        private static float DurationOf(string itemId, ItemEffectType type)
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Items/{itemId}.asset");
            return item.Effects.First(effect => effect.EffectType == type).DurationSeconds;
        }

        public void Dispose()
        {
            if (camera != null) camera.targetTexture = null;
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (Texture != null) UnityEngine.Object.DestroyImmediate(Texture);
        }
    }

    internal sealed class PoppinStarPreviewSound
    {
        public const int OutputRate = 48000;
        private const int PeaksPerSecond = 150;
        private readonly float[] samples, peaks;
        private readonly int channels, frequency;
        private readonly float cueVolume;
        public float Length { get; }

        public PoppinStarPreviewSound(CombatSfxCue cue)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CombatSfxSetup.PathFor(cue));
            if (clip == null) throw new InvalidOperationException($"Audio clip is missing for {cue}.");
            channels = clip.channels;
            frequency = clip.frequency;
            Length = clip.length;
            foreach (var entry in CombatSfxSetup.Cues)
                if (entry.Cue == cue) cueVolume = entry.Volume;

            samples = new float[clip.samples * channels];
            if (!clip.GetData(samples, 0)) throw new InvalidOperationException($"Could not read {clip.name} samples.");
            peaks = new float[Mathf.CeilToInt(Length * PeaksPerSecond) + 1];
            for (int frame = 0; frame < clip.samples; frame++)
            {
                int bin = frame * PeaksPerSecond / frequency;
                for (int channel = 0; channel < channels; channel++)
                    peaks[bin] = Mathf.Max(peaks[bin], Mathf.Abs(samples[frame * channels + channel]));
            }
        }

        public float PeakAt(float time) => peaks[Mathf.Clamp((int)(time * PeaksPerSecond), 0, peaks.Length - 1)];

        public void Mix(float[] output, float start, PoppinStarTiming.SoundTrack track)
        {
            track.length = track.LengthAt(Length);
            int first = Mathf.RoundToInt(start * OutputRate);
            int count = Mathf.Min(output.Length / 2 - first, Mathf.RoundToInt(track.length * OutputRate));
            for (int frame = 0; frame < count; frame++)
            {
                float elapsed = frame / (float)OutputRate;
                int source = Mathf.FloorToInt((track.clipStart + elapsed) * frequency) * channels;
                if (source + channels > samples.Length) break;
                float gain = cueVolume * track.GainAt(elapsed);
                int destination = (first + frame) * 2;
                output[destination] += samples[source] * gain;
                output[destination + 1] += samples[source + Mathf.Min(1, channels - 1)] * gain;
            }
        }

        public static float[] MixSamples(float end, Action<float[]> mix)
        {
            int frames = Mathf.Max(1, Mathf.CeilToInt(end * OutputRate));
            var output = new float[frames * 2];
            mix(output);
            for (int i = 0; i < output.Length; i++) output[i] = Mathf.Clamp(output[i], -1f, 1f);
            return output;
        }
    }

    internal sealed class PoppinStarEditorPlayback : IDisposable
    {
        // Unity provides the Inspector's edit-mode audio transport through AudioUtil.
        private static readonly Type AudioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo PlayMethod = AudioUtil?.GetMethod("PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        private static readonly MethodInfo StopMethod = AudioUtil?.GetMethod("StopAllPreviewClips",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo PlayingMethod = AudioUtil?.GetMethod("IsPreviewClipPlaying",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private readonly string path;
        private bool playing;
        public AudioClip Clip { get; }
        public static bool IsAvailable => PlayMethod != null && StopMethod != null && PlayingMethod != null;

        public PoppinStarEditorPlayback(float[] samples)
        {
            // The Inspector transport expects an imported clip. Its start sample then also works when scrubbing.
            path = AssetDatabase.GenerateUniqueAssetPath("Assets/Editor/__PoppinStarPreview.wav");
            try
            {
                AudioLoopCutter.WriteWav(path, samples, 2, PoppinStarPreviewSound.OutputRate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                Clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (Clip == null) throw new InvalidOperationException("미리보기용 WAV를 불러오지 못했습니다.");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public bool Play(float from)
        {
            Stop();
            if (!IsAvailable) return false;
            int start = Mathf.Clamp(Mathf.RoundToInt(from * Clip.frequency), 0, Clip.samples - 1);
            PlayMethod.Invoke(null, new object[] { Clip, start, false });
            playing = (bool)PlayingMethod.Invoke(null, null);
            return playing;
        }

        public void Stop()
        {
            if (!playing) return;
            playing = false;
            StopMethod.Invoke(null, null);
        }

        public void Dispose()
        {
            Stop();
            if (AssetDatabase.DeleteAsset(path)) return;
            File.Delete(path);
            File.Delete(path + ".meta");
        }
    }
}
