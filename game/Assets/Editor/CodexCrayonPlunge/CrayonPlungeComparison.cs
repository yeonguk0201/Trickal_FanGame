using System;
using System.Collections.Generic;
using System.IO;
using TrickalFanGame.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    public sealed class CrayonPlungeComparison : EditorWindow
    {
        private const string Folder = "Assets/Editor/CodexCrayonPlunge/";
        private const string Movement = "Assets/Art/Bosses/FairyKingdom/Movement/";
        private const string Menu = "Trickal Fan Game/Effects/Preview Codex Crayon Plunge";
        private const float ContactTime = 0.24f;
        private const float Duration = 1.48f;
        private const float ImpactX = -0.39f;
        private static readonly Color ArenaColor = new(0.192f, 0.302f, 0.475f);

        private PreviewRenderUtility preview;
        private readonly List<Object> temporaryAssets = new();
        private readonly List<FlyingPiece> debris = new();
        private readonly List<SpriteRenderer> cracks = new();
        private SpriteRenderer boss;
        private SpriteRenderer blade;
        private SpriteRenderer contact;
        private SpriteRenderer shadow;
        private CrayonPlungeInk inkEffect;
        private CrayonPlungeImpactEffect claudeImpact;
        private bool claudeGolden;
        private bool claudeHybrid;
        private Sprite[] normalPoses;
        private Sprite[] goldenPoses;
        private Sprite[] blades;
        private Sprite[] contacts;
        private float time;
        private double lastTick;
        private bool playing = true;
        private bool golden;
        private bool gameScale;
        private PreviewEffect effect = PreviewEffect.Codex;
        private bool useWideFraming;
        private bool showBoss = true;
        private bool showBlade = true;
        private bool showContact = true;

        private enum PreviewEffect { Codex, Claude, Hybrid, Painted }

        private struct FlyingPiece
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float Delay;
            public float Life;
            public float Spin;
            public Vector2 Size;
            public bool Spark;
        }

        [MenuItem(Menu)]
        public static void Open() => GetWindow<CrayonPlungeComparison>("Codex Crayon Plunge");

        private void OnEnable()
        {
            lastTick = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            Release();
        }

        private void OnPlayMode(PlayModeStateChange state) => Release();

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (playing)
            {
                time = (time + Mathf.Min(0.05f, (float)(now - lastTick))) % Duration;
                Repaint();
            }
            lastTick = now;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play")) playing = !playing;
                if (GUILayout.Button("Replay")) time = 0f;
                golden = GUILayout.Toggle(golden, "Golden", EditorStyles.miniButton);
                gameScale = GUILayout.Toggle(gameScale, "Game scale", EditorStyles.miniButton);
            }
            effect = (PreviewEffect)EditorGUILayout.EnumPopup("Effect", effect);
            if (UsesClaude && !Application.isPlaying)
                EditorGUILayout.HelpBox("Enter Play Mode to preview the runtime impact.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            time = EditorGUILayout.Slider("Time (contact at 0.24 s)", time, 0f, Duration);
            if (EditorGUI.EndChangeCheck()) playing = false;
            using (new EditorGUILayout.HorizontalScope())
            {
                showBoss = GUILayout.Toggle(showBoss, "Boss");
                showBlade = GUILayout.Toggle(showBlade, "Blade");
                showContact = GUILayout.Toggle(showContact, "Contact / debris");
            }

            Rect area = GUILayoutUtility.GetRect(120f, 10000f, 120f, 10000f);
            if (Event.current.type != EventType.Repaint) return;
            EnsurePreview();
            Evaluate(time, golden);
            preview.BeginPreview(area, GUIStyle.none);
            preview.camera.Render();
            GUI.DrawTexture(area, preview.EndPreview(), ScaleMode.StretchToFill, false);
        }

        private bool UsesClaude => effect == PreviewEffect.Claude || effect == PreviewEffect.Hybrid;

        private void EnsurePreview()
        {
            if (preview != null) return;
            try
            {
                preview = new PreviewRenderUtility();
                preview.camera.orthographic = true;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = ArenaColor;

                blades = LoadEffect("Blade", new Rect(232, 0, 228, 2172), new Vector2(0.56f, 0.015f));
                contacts = LoadEffect("Contact", new Rect(48, 82, 2090, 452), new Vector2(0.49f, 0.056f));
                normalPoses = LoadPoses("CrayonHero_SwordPlunge_");
                goldenPoses = LoadPoses("CrayonHero_Golden_SwordPlungeV2_");
                Sprite stone = MakeParticleSprite(false);
                Sprite solid = MakeSolid();
                shadow = Create("Ground shadow", MakeParticleSprite(true), -4);
                for (int branch = 0; branch < 6; branch++)
                for (int segment = 0; segment < 3; segment++)
                    cracks.Add(Create($"Crack {branch}.{segment}", solid, -3));
                blade = Create("Descending blade", blades[0], -2);
                contact = Create("Contact flash", contacts[0], -1);
                boss = Create("Boss pose", normalPoses[0], 0);
                BuildDebris(stone);
                var inkRoot = new GameObject("Plunge ink preview") { hideFlags = HideFlags.HideAndDontSave };
                preview.AddSingleGO(inkRoot);
                inkEffect = new CrayonPlungeInk(inkRoot.transform, boss);
            }
            catch
            {
                Release();
                throw;
            }
        }

        private Sprite[] LoadEffect(string name, Rect rect, Vector2 pivot)
        {
            var source = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
            var warm = new Texture2D((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp };
            temporaryAssets.Add(warm);
            Color[] pixels = source.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color original = pixels[i];
                Color.RGBToHSV(original, out float hue, out float saturation, out float value);
                float amberHue = Mathf.Lerp(0.145f, 0.055f, Mathf.InverseLerp(0.45f, 0.70f, hue));
                pixels[i] = Color.HSVToRGB(amberHue, saturation, value);
                pixels[i].a = original.a;
            }
            warm.SetPixels(pixels);
            warm.Apply(false, true);
            return new[] { MakeSprite(source, rect, pivot),
                MakeSprite(warm, new Rect(0, 0, warm.width, warm.height), pivot) };
        }

        private static Sprite[] LoadPoses(string prefix)
        {
            var poses = new Sprite[3];
            for (int i = 0; i < poses.Length; i++)
            {
                poses[i] = AssetDatabase.LoadAssetAtPath<Sprite>(Movement + prefix + i + ".png");
                if (poses[i] == null) throw new InvalidOperationException("Missing plunge pose " + prefix + i);
            }
            return poses;
        }

        private Sprite MakeSprite(Texture2D tex, Rect rect, Vector2 pivot)
        {
            Sprite sprite = Sprite.Create(tex, rect, pivot, 100f, 0, SpriteMeshType.FullRect);
            temporaryAssets.Add(sprite);
            return sprite;
        }

        private Sprite MakeSolid()
        {
            Texture2D texture = Texture2D.whiteTexture;
            return MakeSprite(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0, 0.5f));
        }

        private Sprite MakeParticleSprite(bool softDisc)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            temporaryAssets.Add(texture);
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 point = new((x - 15.5f) / 16f, (y - 15.5f) / 16f);
                float shade = softDisc || y > 13 ? 1f : 0.56f;
                float alpha = softDisc ? 1f - point.sqrMagnitude
                    : (1f - Mathf.Abs(point.x) - Mathf.Abs(point.y + point.x * 0.27f)) * 9f;
                colors[y * size + x] = new Color(shade, shade, shade, Mathf.Clamp01(alpha));
            }
            texture.SetPixels(colors);
            texture.Apply(false, true);
            return MakeSprite(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        private SpriteRenderer Create(string name, Sprite sprite, int order)
        {
            var obj = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            preview.AddSingleGO(obj);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void BuildDebris(Sprite stone)
        {
            var random = new System.Random(3103);
            for (int i = 0; i < 30; i++)
            {
                bool spark = i < 18;
                float side = i % 2 == 0 ? -1f : 1f;
                float width = Range(random, 0.07f, spark ? 0.13f : 0.24f);
                debris.Add(new FlyingPiece
                {
                    Renderer = Create(spark ? $"Spark {i}" : $"Rock {i}", stone, i % 3 == 0 ? 1 : -1),
                    Velocity = new Vector2(side * Range(random, 1.1f, spark ? 6f : 4.6f), Range(random, 2.8f, 7.4f)),
                    Delay = Range(random, 0.004f, spark ? 0.064f : 0.11f),
                    Life = Range(random, spark ? 0.16f : 0.37f, spark ? 0.36f : 0.65f),
                    Spin = side * Range(random, 180f, 640f),
                    Size = new Vector2(width, spark ? Range(random, 0.18f, 0.44f) : width * 0.92f),
                    Spark = spark
                });
            }
        }

        private static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        private void Evaluate(float clock, bool warm)
        {
            float age = clock - ContactTime;
            int phase = warm ? 1 : 0;
            Color light = warm ? new Color(1f, 0.77f, 0.31f) : new Color(0.45f, 0.92f, 1f);
            bool wide = useWideFraming || UsesClaude;
            preview.camera.orthographicSize = gameScale ? 7f : wide ? 4.4f : 3.45f;
            preview.camera.transform.position = new Vector3(0f, gameScale ? 0f : wide ? 2f : 1.7f, -10f);

            float fall = Mathf.Clamp01(clock / ContactTime);
            float altitude = CrayonPlungeInk.DescentHeight(age, ContactTime);
            boss.enabled = showBoss;
            boss.sprite = (warm ? goldenPoses : normalPoses)[age >= 0f ? 2 : clock >= 0.16f ? 1 : 0];
            const float poseScale = 0.84f;
            boss.transform.localScale = Vector3.one * poseScale;
            float footFromCenter = 220f / boss.sprite.pixelsPerUnit * poseScale;
            boss.transform.localPosition = new Vector3(ImpactX, altitude + footFromCenter);
            Draw(shadow, new Vector2(-0.22f, -0.07f), new Vector2(1.88f, 0.49f), 0f,
                new Color(0.064f, 0.105f, 0.2f, 0.56f * (0.45f + 0.55f * fall)));

            bool hybrid = effect == PreviewEffect.Hybrid;
            bool codex = effect == PreviewEffect.Codex;
            inkEffect.Evaluate(new Vector2(ImpactX, 0f), age, altitude, warm, showBlade && codex,
                showContact && codex, false);
            blade.enabled = false;
            contact.enabled = false;
            if (effect == PreviewEffect.Painted) EvaluatePreviousArt(clock, altitude, age, phase);
            EvaluateCracks(UsesClaude ? -1f : age, light);
            EvaluateClaudeImpact(age, warm, hybrid);
            foreach (FlyingPiece piece in debris)
            {
                float elapsed = age - piece.Delay;
                Vector2 velocity = piece.Velocity + Vector2.down * (13f * elapsed);
                Vector2 offset = piece.Velocity * elapsed + Vector2.down * (6.5f * elapsed * elapsed);
                bool active = !UsesClaude && showContact && elapsed >= 0f && elapsed < piece.Life && offset.y >= 0f;
                Color tint = piece.Spark ? Color.Lerp(Color.white, light, Mathf.Clamp01(elapsed * 5f))
                    : new Color(0.60f, 0.56f, 0.68f);
                tint.a = active ? Fade(elapsed, piece.Life * 0.45f, piece.Life) : 0f;
                float angle = piece.Spark ? Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f
                    : 25f + elapsed * piece.Spin;
                Draw(piece.Renderer, offset + new Vector2(ImpactX, 0.04f), piece.Size, angle, tint);
            }
        }

        private void EvaluateClaudeImpact(float age, bool warm, bool hybrid)
        {
            float start = hybrid ? -CrayonPlungeInk.DescentLead : 0f;
            bool visible = UsesClaude && (showContact || hybrid && showBlade) &&
                age >= start && age < CrayonPlungeImpactEffect.Lifetime;
            if (!Application.isPlaying || !visible)
            {
                if (claudeImpact != null) claudeImpact.gameObject.SetActive(false);
                return;
            }

            if (claudeImpact != null && (claudeGolden != warm || claudeHybrid != hybrid))
            {
                DestroyImmediate(claudeImpact.gameObject);
                claudeImpact = null;
            }
            if (claudeImpact == null)
            {
                var point = new Vector2(ImpactX, 0f);
                float radius = warm ? 2.6f : 2.2f;
                claudeImpact = hybrid
                    ? CrayonPlungeImpactEffect.BeginDescent(point, radius, warm, boss, -2, ContactTime, seed: 3103)
                    : CrayonPlungeImpactEffect.Play(point, radius, warm, boss, -2, seed: 3103, shake: false);
                claudeImpact.Frozen = true;
                claudeGolden = warm;
                claudeHybrid = hybrid;
                preview.AddSingleGO(claudeImpact.gameObject);
            }

            claudeImpact.gameObject.SetActive(true);
            claudeImpact.SetAge(age, showBlade, showContact);
        }

        private void EvaluatePreviousArt(float clock, float altitude, float age, int phase)
        {
            blade.sprite = blades[phase];
            float descent = Mathf.Clamp01((clock - 0.07f) / (ContactTime - 0.07f));
            float bladeHeight = Mathf.Lerp(1.9f, 4.5f, descent);
            float bladeAlpha = Mathf.Clamp01((clock - 0.07f) / 0.04f) * Fade(age, 0f, 0.12f);
            Draw(blade, new Vector2(ImpactX, altitude), new Vector2(0.98f, bladeHeight),
                -4f, new Color(1f, 1f, 1f, showBlade ? bladeAlpha : 0f));

            contact.sprite = contacts[phase];
            float expansion = 1f - Mathf.Pow(1f - Mathf.Clamp01((age + 0.014f) / 0.085f), 3f);
            float flashAlpha = age >= 0f && showContact ? Fade(age, 0.035f, 0.19f) : 0f;
            Draw(contact, new Vector2(ImpactX, 0f), new Vector2(Mathf.Lerp(0.8f, 4.25f, expansion),
                Mathf.Lerp(0.21f, 1.05f, expansion)), 0f, new Color(1f, 1f, 1f, flashAlpha));
        }

        private void EvaluateCracks(float age, Color light)
        {
            float alpha = showContact && age >= 0f ? Fade(age, 0.57f, 1.12f) : 0f;
            Color tint = Color.Lerp(light, new Color(0.12f, 0.17f, 0.25f), Mathf.Clamp01(age / 0.2f));
            tint.a = alpha * 0.77f;
            int index = 0;
            for (int branch = 0; branch < 6; branch++)
            {
                float angle = (branch * 60f + (branch % 2 == 0 ? 10f : -12f)) * Mathf.Deg2Rad;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle) * 0.32f);
                Vector2 start = new(ImpactX, -0.04f);
                for (int segment = 0; segment < 3; segment++)
                {
                    Vector2 step = direction * (0.55f - 0.075f * segment);
                    step.y += (segment % 2 == 0 ? 0.07f : -0.10f);
                    float grow = Mathf.Clamp01((age - 0.017f * segment) / 0.07f);
                    Draw(cracks[index++], start, new Vector2(step.magnitude * grow, 0.045f - 0.01f * segment),
                        Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg, tint);
                    start += step;
                }
            }
        }

        private static float Fade(float t, float start, float end) => 1f - Mathf.InverseLerp(start, end, t);

        private static void Draw(SpriteRenderer renderer, Vector2 pos, Vector2 size, float angle, Color color)
        {
            renderer.enabled = color.a > 0f && size.x > 0f;
            if (!renderer.enabled) return;
            Vector3 bounds = renderer.sprite.bounds.size;
            renderer.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0f, 0f, angle));
            renderer.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1f);
            renderer.color = color;
        }

        private void Release()
        {
            preview?.Cleanup();
            preview = null;
            inkEffect?.Dispose();
            inkEffect = null;
            claudeImpact = null;
            for (int i = temporaryAssets.Count - 1; i >= 0; i--) DestroyImmediate(temporaryAssets[i]);
            temporaryAssets.Clear();
            cracks.Clear();
            debris.Clear();
        }

        public static string CaptureComparison(bool warm)
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/CodexCrayonPlungeInkV3"));
            Directory.CreateDirectory(path);
            string phase = warm ? "golden" : "normal";
            var window = CreateInstance<CrayonPlungeComparison>();
            try
            {
                window.EnsurePreview();
                for (int variant = 0; variant < 2; variant++)
                {
                    window.effect = variant == 0 ? PreviewEffect.Painted : PreviewEffect.Codex;
                    for (int frame = 0; frame < 36; frame++)
                    {
                        window.Evaluate(frame / 30f, warm);
                        window.WriteFrame(Path.Combine(path, $"{phase}-{variant}-{frame:00}.png"));
                    }
                }
                window.gameScale = true;
                window.Evaluate(ContactTime + 0.065f, warm);
                window.WriteFrame(Path.Combine(path, $"{phase}-game-scale.png"));
                return path;
            }
            finally { DestroyImmediate(window); }
        }

        public static string CaptureHybrid(bool warm)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Enter Play Mode before capturing the runtime impact.");
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/CodexCrayonPlungeHybrid"));
            Directory.CreateDirectory(path);
            string phase = warm ? "golden" : "normal";
            var window = CreateInstance<CrayonPlungeComparison>();
            try
            {
                window.EnsurePreview();
                window.useWideFraming = true;
                for (int variant = 0; variant < 3; variant++)
                {
                    window.effect = (PreviewEffect)variant;
                    for (int frame = 0; frame < 39; frame++)
                    {
                        window.Evaluate(frame / 30f, warm);
                        window.WriteFrame(Path.Combine(path, $"{phase}-{variant}-{frame:00}.png"));
                    }
                }
                return path;
            }
            finally { DestroyImmediate(window); }
        }

        private void WriteFrame(string path)
        {
            preview.BeginStaticPreview(new Rect(0f, 0f, 480f, 360f));
            preview.camera.Render();
            Texture2D image = preview.EndStaticPreview();
            try { File.WriteAllBytes(path, image.EncodeToPNG()); }
            finally { DestroyImmediate(image); }
        }
    }
}
