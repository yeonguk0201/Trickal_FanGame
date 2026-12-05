using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrickalFanGame.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-4: the leap whirlwind's three whirlwinds in an isolated preview Scene (docs/25 §5.D), drawn by the
    // same CrayonWhirlwindEffect as the game with one clock. No gameplay: no damage, suction or asset saves.
    public sealed class CrayonWhirlwindPreview : EditorWindow
    {
        private const float Loop = 4f;
        private static readonly CrayonWhirlwindKind[] Kinds =
            { CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone, CrayonWhirlwindKind.Spinning };
        private static readonly Vector2[] Places = { new Vector2(-2.6f, -0.6f), new Vector2(0.4f, -0.9f), new Vector2(3f, -0.6f) };

        private Scene scene;
        private SceneView view;
        private readonly List<CrayonWhirlwindEffect> effects = new List<CrayonWhirlwindEffect>();
        private GameObject references;
        private float time = 1.2f, speed = 1f, visibility = 1f;
        private bool playing = true, golden, ground = true, funnel = true, showReferences = true, blink = true;
        private double lastTick;

        [MenuItem("Trickal Fan Game/Effects/Preview Crayon Whirlwind")]
        public static void Open() => GetWindow<CrayonWhirlwindPreview>("Crayon Whirlwind");

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Cleanup;
            lastTick = EditorApplication.timeSinceStartup;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= PlayChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Cleanup;
            Cleanup();
        }

        private void PlayChanged(PlayModeStateChange state)
        {
            playing = false;
            Cleanup();
        }

        private void CreatePreview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Cleanup();
            scene = EditorSceneManager.NewPreviewScene();
            Build(scene, golden, effects, out references);
            view = CreateInstance<SceneView>();
            var property = typeof(SceneView).GetProperty("customScene",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (property == null || !property.CanWrite)
            {
                Cleanup();
                Debug.LogError("This Unity Editor does not support an isolated whirlwind Scene preview.");
                return;
            }
            property.SetValue(view, scene);
            view.titleContent = new GUIContent("Crayon whirlwinds");
            view.in2DMode = true;
            view.Show();
            view.LookAt(new Vector3(0.2f, 0.3f, 0f), Quaternion.identity, 4.2f, true, true);
            RefreshFrame();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Left to right: launched (A), zone (B, with its 5.0 suction " +
                "spirals), spinning (C). Temporary isolated Scene; no gameplay, no asset saves. The zone forms over its " +
                "first 0.6s; the spinning one blinks 0.7s in / 0.4s out when blinking is on.", MessageType.Info);
            if (GUILayout.Button("Open / reset Scene preview")) CreatePreview();
            EditorGUI.BeginChangeCheck();
            bool wasGolden = golden;
            golden = EditorGUILayout.Toggle("Golden phase", golden);
            ground = EditorGUILayout.Toggle("Ground layer", ground);
            funnel = EditorGUILayout.Toggle("Funnel layer", funnel);
            blink = EditorGUILayout.Toggle("Spinning one blinks", blink);
            visibility = EditorGUILayout.Slider("Visibility (fade)", visibility, 0f, 1f);
            showReferences = EditorGUILayout.Toggle("Floor / hero / player", showReferences);
            time = EditorGUILayout.Slider("Age (seconds)", time, 0f, Loop);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Forming")) { time = 0.3f; playing = false; GUI.changed = true; }
                if (GUILayout.Button("Formed")) { time = 1.2f; playing = false; GUI.changed = true; }
                if (GUILayout.Button("Blinked out")) { time = 0.9f; playing = false; GUI.changed = true; }
            }
            if (EditorGUI.EndChangeCheck())
            {
                if (wasGolden != golden && effects.Count > 0) CreatePreview();
                RefreshFrame();
            }
            speed = EditorGUILayout.Slider("Playback speed", speed, 0.05f, 1f);
            playing = EditorGUILayout.Toggle("Loop playback", playing);
            if (GUILayout.Button("Restart")) { time = 0f; RefreshFrame(); }
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float delta = Mathf.Min(0.05f, (float)(now - lastTick));
            lastTick = now;
            if (effects.Count > 0 && view == null) { playing = false; Cleanup(); return; }
            if (!playing || effects.Count == 0) return;
            time = Mathf.Repeat(time + delta * speed, Loop);
            RefreshFrame();
            Repaint();
        }

        private void RefreshFrame()
        {
            if (effects.Count == 0) return;
            Render(effects, time, visibility, blink, ground, funnel);
            if (references != null) references.SetActive(showReferences);
            if (view != null) view.Repaint();
        }

        // The spinning one blinks as in the game (CrayonHeroBossPatternRuntime.TickWhirlwinds).
        private static void Render(List<CrayonWhirlwindEffect> items, float age, float visibility, bool blink,
            bool ground, bool funnel)
        {
            for (int index = 0; index < items.Count; index++)
            {
                CrayonWhirlwindEffect item = items[index];
                float shown = visibility;
                if (item.Kind == CrayonWhirlwindKind.Spinning && blink)
                {
                    float phase = Mathf.Repeat(age, 1.1f);
                    shown *= phase < 0.7f ? Mathf.Min(Mathf.Clamp01(phase / 0.08f), Mathf.Clamp01((0.7f - phase) / 0.08f)) : 0f;
                }
                item.SetState(Places[index], age, shown);
                foreach (MeshRenderer layer in item.GetComponentsInChildren<MeshRenderer>(true))
                    layer.enabled = layer.name.Contains("ground") ? ground : funnel;
            }
        }

        private static void Build(Scene target, bool golden, List<CrayonWhirlwindEffect> items, out GameObject references)
        {
            items.Clear();
            for (int index = 0; index < Kinds.Length; index++)
            {
                CrayonWhirlwindKind kind = Kinds[index];
                float hit = kind == CrayonWhirlwindKind.Zone ? 0.8f : 0f;
                float pull = kind == CrayonWhirlwindKind.Zone ? 5f : kind == CrayonWhirlwindKind.Launched ? 3.5f : 3f;
                float grow = kind == CrayonWhirlwindKind.Zone ? 0.6f : 0.25f;
                CrayonWhirlwindEffect effect = CrayonWhirlwindEffect.Create(Places[index], kind, golden, hit, pull, grow,
                    null, -2, 13, 3.7f + index);
                effect.gameObject.hideFlags = HideFlags.DontSave;
                SceneManager.MoveGameObjectToScene(effect.gameObject, target);
                items.Add(effect);
            }
            references = CreateReferences(target, golden);
        }

        private void Cleanup()
        {
            if (view != null) { view.Close(); view = null; }
            foreach (CrayonWhirlwindEffect effect in effects) Release(effect);
            effects.Clear();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            references = null;
            scene = default;
        }

        private static void Release(CrayonWhirlwindEffect effect)
        {
            if (effect == null) return;
            foreach (MeshFilter layer in effect.GetComponentsInChildren<MeshFilter>(true))
                if (layer.sharedMesh != null) DestroyImmediate(layer.sharedMesh);
            DestroyImmediate(effect.gameObject);
        }

        // Copy renderers only. Never instantiate boss/player gameplay components or change original assets.
        private static GameObject CreateReferences(Scene target, bool golden)
        {
            var root = new GameObject("Artwork references only");
            SceneManager.MoveGameObjectToScene(root, target);
            var lamp = new GameObject("Reference global light");
            lamp.transform.SetParent(root.transform, false);
            var lighting = lamp.AddComponent<Light2D>();
            lighting.lightType = Light2D.LightType.Global;
            lighting.intensity = 1f;
            GameObject floor = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Rooms/Prefabs/room-basic-tree-grove.prefab");
            if (floor != null)
                foreach (SpriteRenderer original in floor.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (!original.enabled || original.sortingOrder != -100 || original.sprite == null) continue;
                    var copy = new GameObject("Floor reference");
                    copy.transform.SetParent(root.transform, false);
                    copy.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
                    copy.transform.localScale = original.transform.lossyScale;
                    var sprite = copy.AddComponent<SpriteRenderer>();
                    sprite.sprite = original.sprite;
                    sprite.sharedMaterial = original.sharedMaterial;
                    sprite.color = original.color;
                    sprite.drawMode = original.drawMode;
                    sprite.size = original.size;
                    sprite.sortingOrder = -100;
                }
            string hover = golden ? "CrayonHero_Golden_WhirlwindHoverV2_1" : "CrayonHero_WhirlwindHover_1";
            AddArtwork(root, $"{BossMovementAnimationSetup.Folder}/{hover}.png", new Vector2(-0.6f, 1.2f), 1f);
            AddArtwork(root, "Assets/Resources/Characters/Erpin_Walking.png", new Vector2(1.6f, -1.6f), 0.95f, true);
            return root;
        }

        // `scale` keeps the frame's own world size; `height` fits the drawing to that many units.
        private static void AddArtwork(GameObject parent, string path, Vector2 position, float scale, bool fitHeight = false)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) return;
            var copy = new GameObject(Path.GetFileNameWithoutExtension(path));
            copy.transform.SetParent(parent.transform, false);
            copy.transform.localPosition = position;
            float size = fitHeight ? scale / Mathf.Max(0.01f, sprite.bounds.size.y) : scale;
            copy.transform.localScale = Vector3.one * size;
            var renderer = copy.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = 10;
        }

        // Renders the same effects and clock to PNGs (for review without Play): blue and golden, 0..2.4s.
        public static void ExportFramesBatch()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/crayon-whirlwind-v1"));
            string[] args = Environment.GetCommandLineArgs();
            int outputArgument = Array.IndexOf(args, "-whirlwindOutput");
            if (outputArgument >= 0 && outputArgument + 1 < args.Length) folder = Path.GetFullPath(args[outputArgument + 1]);
            Directory.CreateDirectory(folder);
            foreach (bool golden in new[] { false, true })
            {
                Scene target = EditorSceneManager.NewPreviewScene();
                var items = new List<CrayonWhirlwindEffect>();
                RenderTexture texture = null, previous = RenderTexture.active;
                Texture2D image = null;
                Camera camera = null;
                try
                {
                    Build(target, golden, items, out _);
                    var cameraObject = new GameObject("Whirlwind capture camera");
                    SceneManager.MoveGameObjectToScene(cameraObject, target);
                    camera = cameraObject.AddComponent<Camera>();
                    camera.scene = target;
                    cameraObject.AddComponent<UniversalAdditionalCameraData>();
                    camera.orthographic = true;
                    camera.orthographicSize = 2.6f;
                    camera.transform.position = new Vector3(0.2f, 0.4f, -10f);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.13f, 0.16f, 0.18f);
                    texture = new RenderTexture(1200, 640, 24, RenderTextureFormat.ARGB32);
                    image = new Texture2D(1200, 640, TextureFormat.RGBA32, false);
                    camera.targetTexture = texture;
                    foreach (float age in new[] { 0.1f, 0.3f, 0.6f, 0.9f, 1.2f, 1.5f, 1.8f, 2.4f })
                    {
                        Render(items, age, 1f, true, true, true);
                        camera.Render();
                        RenderTexture.active = texture;
                        image.ReadPixels(new Rect(0, 0, 1200, 640), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Path.Combine(folder, $"{(golden ? "golden" : "normal")}-{age:0.0}.png"),
                            image.EncodeToPNG());
                    }
                }
                finally
                {
                    RenderTexture.active = previous;
                    if (camera != null) camera.targetTexture = null;
                    foreach (CrayonWhirlwindEffect effect in items) Release(effect);
                    if (image != null) DestroyImmediate(image);
                    if (texture != null) { texture.Release(); DestroyImmediate(texture); }
                    EditorSceneManager.ClosePreviewScene(target);
                }
            }
            Debug.Log("Crayon whirlwind frames exported to " + folder);
        }
    }
}
