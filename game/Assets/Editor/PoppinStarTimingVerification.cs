using System;
using System.IO;
using System.Linq;
using TrickalFanGame.Audio;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class PoppinStarTimingVerification
    {
        [MenuItem("Trickal Fan Game/Audio/Verify Power Timing Editor")]
        public static void Verify()
        {
            PoppinStarTiming timing = Resources.Load<PoppinStarTiming>(PoppinStarTiming.ResourceName);
            Require(timing != null && AssetDatabase.GetAssetPath(timing) == PowerTimingWindow.AssetPath,
                "Game runtime and timing editor must read the same asset.");
            Require(timing.FallSeconds >= .1f && timing.FallSeconds <= 3f, "Invalid landing time.");
            Require(PoppinStarEditorPlayback.IsAvailable, "Could not find Unity's edit-mode audio transport.");
            var fall = new PoppinStarPreviewSound(CombatSfxCue.PowerPoppinFall);
            var impact = new PoppinStarPreviewSound(CombatSfxCue.PowerPoppinImpact);
            VerifyTrack(fall, timing.Falling, 0f);
            VerifyTrack(impact, timing.Impact, timing.FallSeconds);
            VerifyTrack(fall, PoppinStarTiming.DefaultFalling, 0f);
            VerifyTrack(impact, PoppinStarTiming.DefaultImpact, PlayerPowerEffects.MeteorFallSeconds);
            VerifyPlayback(impact);

            var activeScene = EditorSceneManager.GetActiveScene();
            bool wasDirty = activeScene.isDirty;
            int sceneCount = EditorSceneManager.previewSceneCount;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../tmp/poppin-timing-preview"));
            Directory.CreateDirectory(folder);
            using (var preview = new PowerTimingPreview())
            {
                float falling = timing.FallSeconds * .65f;
                Color32[] flight = Capture(preview, falling, timing.FallSeconds, Path.Combine(folder, "fall.png"));
                Color32[] landing = Capture(preview, timing.FallSeconds + .06f, timing.FallSeconds, Path.Combine(folder, "impact.png"));
                Color32[] rewind = Capture(preview, falling, timing.FallSeconds);
                Require(flight.Distinct().Take(25).Count() == 25, "The preview rendered no distinct visual artwork.");
                Require(!flight.SequenceEqual(landing), "The landing frame must show different art from the fall.");
                Require(flight.SequenceEqual(rewind), "Seeking back must restore the exact fall frame.");
            }
            PowerSoundTiming others = Resources.Load<PowerSoundTiming>(PowerSoundTiming.ResourceName);
            Require(others != null && AssetDatabase.GetAssetPath(others) == PowerTimingWindow.OtherPowersAssetPath,
                "The other power tracks must use the same settings in the game and editor.");
            foreach (CombatSfxCue cue in PowerTimingWindow.OtherCues)
            {
                float anchor = PowerSoundTiming.Anchor(cue);
                VerifyTrack(new PoppinStarPreviewSound(cue), others.Get(cue), anchor);
                using var preview = new PowerTimingPreview(cue);
                Color32[] initial = Capture(preview, 0f, timing.FallSeconds);
                Color32[] activated = Capture(preview, anchor + .08f, timing.FallSeconds, Path.Combine(folder, $"{cue}.png"));
                Require(!initial.SequenceEqual(activated), $"{cue} must show its activation or strike in the preview.");
            }
            Require(EditorSceneManager.previewSceneCount == sceneCount, "The isolated preview Scene was left open.");
            Require(EditorSceneManager.GetActiveScene() == activeScene && activeScene.isDirty == wasDirty,
                "Preview must preserve the active Scene and its dirty state.");
            Debug.Log("Power Timing Editor verification passed for all six powers.");
        }

        private static void VerifyTrack(PoppinStarPreviewSound sound, PoppinStarTiming.SoundTrack track, float anchor)
        {
            Require(track.length >= 0f || track.length == -1f, "Invalid track length sentinel.");
            track.length = track.LengthAt(sound.Length);
            Require(track.clipStart >= 0f && track.clipStart + track.length <= sound.Length + .001f,
                "Track trim must remain within the source audio.");
            Require(track.fadeIn >= 0f && track.fadeIn <= track.length && track.fadeOut >= 0f && track.fadeOut <= track.length,
                "Track fades must remain within the cut.");
            float start = track.StartAt(anchor);
            float[] data = PoppinStarPreviewSound.MixSamples(start + track.length + .1f,
                samples => sound.Mix(samples, start, track));
            int first = Mathf.RoundToInt(start * PoppinStarPreviewSound.OutputRate) * 2;
            int count = Mathf.RoundToInt(track.length * PoppinStarPreviewSound.OutputRate) * 2;
            Require(data.Take(first).All(sample => sample == 0f) && data.Skip(first + count).All(sample => sample == 0f),
                "A preview track played outside its assigned time span.");
            if (track.fadeIn > 0f) Require(data[first] == 0f, "Preview fade should start in silence.");
            if (track.muted) Require(data.All(sample => sample == 0f), "Muted track should stay silent.");
        }

        private static void VerifyPlayback(PoppinStarPreviewSound sound)
        {
            PoppinStarTiming.SoundTrack track = PoppinStarTiming.DefaultImpact;
            float[] samples = PoppinStarPreviewSound.MixSamples(track.length, data => sound.Mix(data, 0f, track));
            string path;
            using (var playback = new PoppinStarEditorPlayback(samples))
            {
                path = AssetDatabase.GetAssetPath(playback.Clip);
                Require(!string.IsNullOrEmpty(path), "Edit Mode playback requires an imported WAV asset.");
                var imported = new float[playback.Clip.samples * playback.Clip.channels];
                Require(playback.Clip.GetData(imported, 0) && imported.Any(sample => Mathf.Abs(sample) > .01f),
                    "The imported preview WAV must contain audible samples.");
                Require(playback.Play(.2f), "Unity did not start the imported preview WAV.");
            }
            Require(!File.Exists(path) && !File.Exists(path + ".meta"), "Preview WAV must be removed after use.");
        }

        private static Color32[] Capture(PowerTimingPreview preview, float time, float fallSeconds, string path = null)
        {
            preview.Render(time, fallSeconds);
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = preview.Texture;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
                image.Apply();
                if (path != null) File.WriteAllBytes(path, image.EncodeToPNG());
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static void Require(bool passed, string message)
        {
            if (!passed) throw new InvalidOperationException(message);
        }
    }
}
