using TrickalFanGame.Audio;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEngine;
using Track = TrickalFanGame.Item.PoppinStarTiming.SoundTrack;

namespace TrickalFanGame.Editor
{
    public sealed class PowerTimingWindow : EditorWindow
    {
        internal const string AssetPath = "Assets/Resources/PoppinStarTiming.asset";
        internal const string OtherPowersAssetPath = "Assets/Resources/PowerSoundTiming.asset";
        private static readonly string[] PowerNames = { "팝핀스타", "급발진", "명치 꽂기", "찐짜천벌", "애착 담요", "날먹보호막" };
        internal static readonly CombatSfxCue[] OtherCues = {
            CombatSfxCue.PowerOverdrive, CombatSfxCue.PowerSolarPlexusHit, CombatSfxCue.PowerDivineStrike,
            CombatSfxCue.PowerBlanketCast, CombatSfxCue.PowerCast,
        };
        private static readonly Color FallColor = new(.37f, .74f, 1f);
        private static readonly Color ImpactColor = new(1f, .68f, .32f);
        private const int PixelsPerRow = 30;
        private const int Gutter = 82;

        [SerializeField] private float fallSeconds, time;
        [SerializeField] private Track fall, impact;
        [SerializeField] private int selected;
        [SerializeField] private PowerSoundTiming.Entry[] otherTracks;
        [SerializeField] private bool initialized, changed;
        private PowerTimingPreview preview;
        private PoppinStarPreviewSound fallAudio, impactAudio;
        private PoppinStarEditorPlayback playback;
        private string error, playbackError;
        private bool playing, renderPending = true;
        private float playFrom, dragFrom, dragEnd;
        private double playStarted;
        private Vector2 scroll;
        private int dragRow = -1;

        private bool IsPoppin => selected == 0;
        private CombatSfxCue SelectedCue => IsPoppin ? CombatSfxCue.PowerPoppinFall : OtherCues[selected - 1];
        private float PrimaryAnchor => IsPoppin ? 0f : PowerSoundTiming.Anchor(SelectedCue);
        private float Marker => IsPoppin ? fallSeconds : PrimaryAnchor;
        private string MarkerLabel => SelectedCue switch
        {
            CombatSfxCue.PowerPoppinFall => "착탄",
            CombatSfxCue.PowerSolarPlexusHit => "첫 타격",
            CombatSfxCue.PowerDivineStrike => "낙뢰",
            _ => "발동",
        };
        private Track PrimaryTrack
        {
            get => IsPoppin ? fall : otherTracks[selected - 1].track;
            set { if (IsPoppin) fall = value; else otherTracks[selected - 1].track = value; }
        }
        private float End => IsPoppin ? PoppinStarTiming.EndAt(fallSeconds, fall, impact) :
            Mathf.Max(Marker + 1.5f, PrimaryTrack.StartAt(PrimaryAnchor) + PrimaryTrack.LengthAt(fallAudio?.Length ?? 0f));

        [MenuItem("Trickal Fan Game/Audio/Power Timing Editor")]
        public static void Open()
        {
            var window = GetWindow<PowerTimingWindow>("권능 타이밍");
            window.minSize = new Vector2(510, 440);
            window.Show();
        }

        private void OnEnable()
        {
            saveChangesMessage = "권능 타이밍 변경을 게임에 저장할까요?";
            if (!initialized) Reload();
            else if (otherTracks == null || otherTracks.Length != OtherCues.Length) LoadOtherPowers();
            hasUnsavedChanges = changed;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Undo.undoRedoPerformed += OnUndo;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Undo.undoRedoPerformed -= OnUndo;
            ReleasePlayback();
            preview?.Dispose();
            preview = null;
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            ReleasePlayback();
            preview?.Dispose();
            preview = null;
            renderPending = true;
            Repaint();
        }

        private void OnUndo()
        {
            if (!changed) Reload();
        }

        private void Reload()
        {
            ReleasePlayback();
            PoppinStarTiming asset = AssetDatabase.LoadAssetAtPath<PoppinStarTiming>(AssetPath);
            fallSeconds = asset != null ? asset.FallSeconds : PlayerPowerEffects.MeteorFallSeconds;
            fall = asset != null ? asset.Falling : PoppinStarTiming.DefaultFalling;
            impact = asset != null ? asset.Impact : PoppinStarTiming.DefaultImpact;
            LoadOtherPowers();
            initialized = true;
            changed = hasUnsavedChanges = false;
            Seek(time);
        }

        private void LoadOtherPowers()
        {
            PowerSoundTiming asset = AssetDatabase.LoadAssetAtPath<PowerSoundTiming>(OtherPowersAssetPath);
            otherTracks = new PowerSoundTiming.Entry[OtherCues.Length];
            for (int i = 0; i < OtherCues.Length; i++)
            {
                CombatSfxCue cue = OtherCues[i];
                otherTracks[i] = new PowerSoundTiming.Entry { cue = cue,
                    track = asset != null ? asset.Get(cue) : PowerSoundTiming.DefaultTrack };
            }
        }

        public override void SaveChanges()
        {
            PoppinStarTiming asset = AssetDatabase.LoadAssetAtPath<PoppinStarTiming>(AssetPath);
            if (asset == null)
            {
                asset = CreateInstance<PoppinStarTiming>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }
            if (asset.FallSeconds != fallSeconds || !asset.Falling.Equals(fall) || !asset.Impact.Equals(impact))
            {
                Undo.RecordObject(asset, "Edit Poppin Star timing");
                asset.SetTiming(fallSeconds, fall, impact);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            PowerSoundTiming others = AssetDatabase.LoadAssetAtPath<PowerSoundTiming>(OtherPowersAssetPath);
            bool saveOthers = others == null;
            if (others == null)
            {
                others = CreateInstance<PowerSoundTiming>();
                AssetDatabase.CreateAsset(others, OtherPowersAssetPath);
            }
            foreach (PowerSoundTiming.Entry entry in otherTracks)
                saveOthers |= !others.Get(entry.cue).Equals(entry.track);
            if (saveOthers)
            {
                Undo.RecordObject(others, "Edit power sound timing");
                others.SetSounds((PowerSoundTiming.Entry[])otherTracks.Clone());
                EditorUtility.SetDirty(others);
                AssetDatabase.SaveAssetIfDirty(others);
            }
            changed = false;
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            Reload();
            base.DiscardChanges();
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("타이밍은 Edit Mode에서 조절하고 저장할 수 있습니다.", MessageType.Info);
                return;
            }
            int next = EditorGUILayout.Popup("권능", selected, PowerNames);
            if (next != selected)
            {
                ReleasePlayback();
                preview?.Dispose();
                preview = null;
                fallAudio = impactAudio = null;
                error = null;
                selected = next;
                Seek(0f);
            }
            EnsurePreview();
            if (error != null)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            Rect viewport = GUILayoutUtility.GetRect(1f, Mathf.Clamp(position.height * .48f, 170f, 420f),
                GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                if (renderPending)
                {
                    preview.Render(time, fallSeconds);
                    renderPending = false;
                }
                GUI.DrawTexture(viewport, preview.Texture, ScaleMode.ScaleToFit, false);
            }

            DrawTransport();
            DrawTimeline();
            EditorGUILayout.LabelField($"파형을 좌우로 끌어 시작점을 옮깁니다. 주황색 선은 {MarkerLabel} 시점입니다.",
                EditorStyles.wordWrappedMiniLabel);

            EditorGUI.BeginChangeCheck();
            if (IsPoppin)
                fallSeconds = Mathf.Clamp(EditorGUILayout.FloatField("착탄까지 (초)", fallSeconds), .1f, 3f);
            PrimaryTrack = DrawTrack(IsPoppin ? "낙하음 · 시전 기준" : $"효과음 · {MarkerLabel} 기준",
                PrimaryTrack, fallAudio.Length, -PrimaryAnchor);
            if (IsPoppin) impact = DrawTrack("폭발음 · 착탄 기준", impact, impactAudio.Length, -fallSeconds);
            if (EditorGUI.EndChangeCheck()) MarkChanged();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!changed))
                {
                    if (GUILayout.Button("게임에 저장")) SaveChanges();
                    if (GUILayout.Button("저장값 불러오기")) Reload();
                }
                if (GUILayout.Button("기본값"))
                {
                    if (IsPoppin)
                    {
                        fallSeconds = PlayerPowerEffects.MeteorFallSeconds;
                        fall = PoppinStarTiming.DefaultFalling;
                        impact = PoppinStarTiming.DefaultImpact;
                    }
                    else PrimaryTrack = PowerSoundTiming.DefaultTrack;
                    MarkChanged();
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void EnsurePreview()
        {
            if (preview != null || error != null) return;
            try
            {
                fallAudio = new PoppinStarPreviewSound(SelectedCue);
                if (IsPoppin) impactAudio = new PoppinStarPreviewSound(CombatSfxCue.PowerPoppinImpact);
                preview = new PowerTimingPreview(SelectedCue);
                renderPending = true;
            }
            catch (System.Exception exception)
            {
                error = exception.Message;
                Debug.LogException(exception);
            }
        }

        private void DrawTransport()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("처음", GUILayout.Width(52))) Seek(0f);
                if (GUILayout.Button(playing ? "정지" : "재생", GUILayout.Width(55))) TogglePlayback();
                if (GUILayout.Button("◀ 1f", GUILayout.Width(48))) Seek(time - 1f / 60f);
                if (GUILayout.Button("1f ▶", GUILayout.Width(48))) Seek(time + 1f / 60f);
                if (GUILayout.Button(MarkerLabel, GUILayout.Width(64))) Seek(Marker);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"{time:0.000} / {End:0.000} 초", EditorStyles.miniLabel);
            }
            if (!PoppinStarEditorPlayback.IsAvailable)
                EditorGUILayout.HelpBox("이 Unity 버전에서는 Edit Mode에서 소리를 재생할 수 없습니다.", MessageType.Warning);
            else if (playbackError != null)
                EditorGUILayout.HelpBox(playbackError, MessageType.Warning);
        }

        private static Track DrawTrack(string label, Track track, float sourceLength, float earliestOffset)
        {
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            track.offset = Mathf.Clamp(EditorGUILayout.FloatField("시작 오프셋 (초)", track.offset), earliestOffset, 3f);
            track.clipStart = Mathf.Clamp(EditorGUILayout.FloatField("원본에서 시작 (초)", track.clipStart), 0f, sourceLength);
            float effectiveLength = track.LengthAt(sourceLength);
            float length = Mathf.Clamp(EditorGUILayout.FloatField("재생 길이 (초)", effectiveLength), 0f, sourceLength - track.clipStart);
            track.fadeIn = Mathf.Clamp(EditorGUILayout.FloatField("페이드 인 (초)", track.fadeIn), 0f, length);
            track.fadeOut = Mathf.Clamp(EditorGUILayout.FloatField("페이드아웃 (초)", track.fadeOut), 0f, length);
            if (track.length >= 0f || track.fadeOut > 0f || length == 0f || length != effectiveLength) track.length = length;
            track.volume = EditorGUILayout.Slider("볼륨 배율", track.volume, 0f, 2f);
            track.muted = EditorGUILayout.Toggle("음소거", track.muted);
            return track;
        }

        private void DrawTimeline()
        {
            int rows = IsPoppin ? 3 : 2;
            Rect rect = GUILayoutUtility.GetRect(1f, PixelsPerRow * rows, GUILayout.ExpandWidth(true));
            float left = rect.x + Gutter;
            float width = Mathf.Max(1f, rect.width - Gutter - 6f);
            float end = dragRow >= 0 ? dragEnd : Mathf.Max(End, Marker + 3f);
            if (Event.current.type == EventType.Repaint)
            {
                for (int row = 0; row < rows; row++)
                {
                    float top = rect.y + row * PixelsPerRow;
                    EditorGUI.DrawRect(new Rect(rect.x, top, rect.width, PixelsPerRow - 1), new Color(.18f, .18f, .19f));
                    string label = row == 0 ? "재생 위치" : !IsPoppin ? "효과음" : row == 1 ? "낙하음" : "폭발음";
                    GUI.Label(new Rect(rect.x + 5, top, Gutter - 8, PixelsPerRow), label, EditorStyles.miniLabel);
                }
                float step = end > 5f ? 1f : .25f;
                for (float seconds = 0f; seconds <= end; seconds += step)
                {
                    float x = left + seconds / end * width;
                    EditorGUI.DrawRect(new Rect(x, rect.y + 19f, 1f, rect.height - 19f), new Color(1f, 1f, 1f, .12f));
                    if (x + 28f < rect.xMax) GUI.Label(new Rect(x + 2, rect.y, 28, 18), $"{seconds:0.##}", EditorStyles.miniLabel);
                }
                DrawWave(fallAudio, PrimaryTrack, PrimaryAnchor, FallColor, rect.y + PixelsPerRow, left, width, end);
                if (IsPoppin) DrawWave(impactAudio, impact, fallSeconds, ImpactColor, rect.y + PixelsPerRow * 2, left, width, end);
                EditorGUI.DrawRect(new Rect(left + Marker / end * width, rect.y, 2, rect.height), ImpactColor);
                EditorGUI.DrawRect(new Rect(left + time / end * width, rect.y, 1, rect.height), Color.white);
            }
            HandleTimeline(rect, left, width, end);
        }

        private static void DrawWave(PoppinStarPreviewSound source, Track track, float anchor, Color ink, float top,
            float left, float width, float end)
        {
            float start = track.StartAt(anchor);
            track.length = track.LengthAt(source.Length);
            float xStart = left + start / end * width;
            float blockWidth = Mathf.Min(track.length, Mathf.Max(0f, end - start)) / end * width;
            EditorGUI.DrawRect(new Rect(xStart, top + 2f, Mathf.Max(2f, blockWidth), PixelsPerRow - 5f),
                new Color(ink.r, ink.g, ink.b, .22f));
            for (float x = 0; x < blockWidth; x += 2f)
            {
                float elapsed = x / width * end;
                float peak = source.PeakAt(track.clipStart + elapsed) * track.GainAt(elapsed);
                float height = Mathf.Max(1f, Mathf.Clamp01(peak) * (PixelsPerRow - 6f));
                EditorGUI.DrawRect(new Rect(xStart + x, top + (PixelsPerRow - height) / 2f, 1f, height), ink);
            }
        }

        private void HandleTimeline(Rect rect, float left, float width, float end)
        {
            Event input = Event.current;
            int control = GUIUtility.GetControlID(FocusType.Passive, rect);
            Rect scrubArea = new(left, rect.y, width, rect.height);
            float selected = Mathf.Clamp01((input.mousePosition.x - left) / width) * end;
            if (input.type == EventType.MouseDown && input.button == 0 && scrubArea.Contains(input.mousePosition))
            {
                Stop();
                dragEnd = end;
                dragRow = Mathf.Clamp((int)((input.mousePosition.y - rect.y) / PixelsPerRow), 0, 2);
                Track selectedTrack = dragRow == 2 ? impact : PrimaryTrack;
                float trackStart = selectedTrack.StartAt(dragRow == 2 ? fallSeconds : PrimaryAnchor);
                float trackLength = selectedTrack.LengthAt(dragRow == 2 ? impactAudio.Length : fallAudio.Length);
                if (dragRow == 0 || selected < trackStart || selected > trackStart + trackLength)
                {
                    dragRow = 0;
                    Seek(selected);
                }
                dragFrom = selected - trackStart;
                GUIUtility.hotControl = control;
                input.Use();
            }
            else if (GUIUtility.hotControl == control && input.type == EventType.MouseDrag)
            {
                if (dragRow == 0) Seek(selected);
                else
                {
                    float anchor = dragRow == 1 ? PrimaryAnchor : fallSeconds;
                    float start = selected - dragFrom;
                    if (!input.alt && Mathf.Abs(start - anchor) < .045f) start = anchor;
                    float offset = Mathf.Clamp(Mathf.Round((start - anchor) * 100f) / 100f, -anchor, 3f);
                    if (dragRow == 1)
                    {
                        Track track = PrimaryTrack;
                        track.offset = offset;
                        PrimaryTrack = track;
                    }
                    else impact.offset = offset;
                    MarkChanged();
                    Seek(anchor + offset);
                }
                input.Use();
            }
            else if (GUIUtility.hotControl == control && input.type == EventType.MouseUp)
            {
                dragRow = -1;
                GUIUtility.hotControl = 0;
                input.Use();
            }
        }

        private void MarkChanged()
        {
            changed = hasUnsavedChanges = true;
            ReleasePlayback();
            Seek(time);
        }

        private void Seek(float next)
        {
            Stop();
            time = Mathf.Clamp(next, 0f, End);
            renderPending = true;
            Repaint();
        }

        private void TogglePlayback()
        {
            if (playing) { Stop(); return; }
            if (time >= End) Seek(0f);
            if (PoppinStarEditorPlayback.IsAvailable)
            {
                try
                {
                    playback ??= new PoppinStarEditorPlayback(PoppinStarPreviewSound.MixSamples(End, output =>
                    {
                        Track track = PrimaryTrack;
                        fallAudio.Mix(output, track.StartAt(PrimaryAnchor), track);
                        if (IsPoppin) impactAudio.Mix(output, impact.StartAt(fallSeconds), impact);
                    }));
                    playbackError = playback.Play(time) ? null : "Unity가 미리보기 소리 재생을 시작하지 못했습니다.";
                }
                catch (System.Exception exception)
                {
                    playbackError = $"미리보기 소리 재생 오류: {exception.Message}";
                    Debug.LogException(exception);
                }
            }
            playFrom = time;
            playStarted = EditorApplication.timeSinceStartup;
            playing = true;
        }

        private void Tick()
        {
            if (!playing) return;
            time = Mathf.Min(End, playFrom + (float)(EditorApplication.timeSinceStartup - playStarted));
            if (time >= End) Stop();
            renderPending = true;
            Repaint();
        }

        private void Stop()
        {
            playing = false;
            playback?.Stop();
        }

        private void ReleasePlayback()
        {
            Stop();
            playback?.Dispose();
            playback = null;
            playbackError = null;
        }
    }
}
