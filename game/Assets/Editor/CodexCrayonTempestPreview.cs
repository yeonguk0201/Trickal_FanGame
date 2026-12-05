using System;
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
    public sealed class CodexCrayonTempestPreview : EditorWindow
    {
        private const string MenuPath = "Trickal Fan Game/Effects/Preview Codex Crayon Tempest";
        private const float Duration = 5.1f;
        private const int Width = 1200;
        private const int Height = 650;
        private const string BossArt = "Assets/Art/Bosses/FairyKingdom/Movement/";
        private const string UnlitMaterialPath =
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        private Scene scene;
        private Camera previewCamera;
        private RenderTexture frame;
        private CodexCrayonTempest projectile, zone, orbit;
        private GameObject references;
        private Material artworkMaterial;
        private SpriteRenderer boss;
        private Sprite normalBoss, goldenBoss;
        private bool playing = true, golden, ground = true, body = true, debris = true, plasma = true, artwork = true;
        private float age = 1.55f, speed = 1f;
        private double lastTick;

        [MenuItem(MenuPath)]
        public static void Open()
        {
            var window = GetWindow<CodexCrayonTempestPreview>("Codex Crayon Tempest");
            window.minSize = new Vector2(560f, 430f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Release;
            lastTick = EditorApplication.timeSinceStartup;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Release;
            Release();
        }

        private void PlayModeChanged(PlayModeStateChange state)
        {
            Release();
            Repaint();
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float delta = (float)(now - lastTick);
            if (delta < 1f / 30f) return;
            lastTick = now;
            if (!playing || EditorApplication.isPlayingOrWillChangePlaymode) return;
            age = Mathf.Repeat(age + Mathf.Min(delta, 0.1f) * speed, Duration);
            Repaint();
        }

        private void OnGUI()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.LabelField("Edit Mode에서 독립 미리보기를 재생합니다.");
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "일시정지" : "재생", GUILayout.Width(75f))) playing = !playing;
                if (GUILayout.Button("처음부터", GUILayout.Width(75f))) age = 0f;
                speed = EditorGUILayout.Slider("속도", speed, 0.1f, 1f);
            }
            float scrubbed = EditorGUILayout.Slider("시간 (초)", age, 0f, Duration);
            if (scrubbed != age) { age = scrubbed; playing = false; }
            using (new EditorGUILayout.HorizontalScope())
            {
                golden = GUILayout.Toggle(golden, "황금");
                ground = GUILayout.Toggle(ground, "바닥");
                body = GUILayout.Toggle(body, "몸통");
                debris = GUILayout.Toggle(debris, "파편");
                plasma = GUILayout.Toggle(plasma, "발광 기류");
                artwork = GUILayout.Toggle(artwork, "배경과 캐릭터");
            }

            Rect area = GUILayoutUtility.GetAspectRect(Width / (float)Height, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                DrawFrame();
                GUI.DrawTexture(area, frame, ScaleMode.ScaleToFit, false);
            }
            EditorGUILayout.LabelField("왼쪽부터 발사형  ·  장판형  ·  회전형", EditorStyles.centeredGreyMiniLabel);
        }

        private void DrawFrame()
        {
            if (!scene.IsValid()) Build();
            DrawEffects();
            previewCamera.Render();
        }

        private void DrawEffects()
        {
            float launch = Mathf.Clamp01(age / Duration);
            projectile.Draw(new Vector2(Mathf.Lerp(-5.1f, -3.8f, launch), -2.63f + launch * 0.15f),
                age, 1f - Mathf.SmoothStep(0f, 1f, (age - 4.7f) / 0.4f), golden, ground, body, debris, plasma);
            zone.Draw(new Vector2(0.0f, -2.75f), age,
                1f - Mathf.SmoothStep(0f, 1f, (age - 4.6f) / 0.5f), golden, ground, body, debris, plasma);
            float orbitPhase = Mathf.Repeat(age, 1.1f);
            float orbitVisibility = Mathf.Min(Mathf.SmoothStep(0f, 1f, orbitPhase / 0.16f),
                1f - Mathf.SmoothStep(0f, 1f, (orbitPhase - 0.42f) / 0.28f));
            float orbitAngle = age * 1.75f;
            float orbitRadius = 0.37f + age * 0.15f;
            orbit.Draw(new Vector2(3.75f + Mathf.Cos(orbitAngle) * orbitRadius,
                -2.58f + Mathf.Sin(orbitAngle) * orbitRadius * 0.66f),
                age, orbitVisibility, golden, ground, body, debris, plasma);
            references.SetActive(artwork);
            boss.sprite = golden ? goldenBoss : normalBoss;
        }

        private void Build()
        {
            scene = EditorSceneManager.NewPreviewScene();
            projectile = MakeEffect(CodexCrayonTempest.Form.Projectile, 0.55f, 2.2f, 3.7f);
            zone = MakeEffect(CodexCrayonTempest.Form.Zone, 0.8f, 3f, 4.5f);
            orbit = MakeEffect(CodexCrayonTempest.Form.Orbit, 0.55f, 1.8f, 8.2f);

            references = MakeObject("Game artwork");
            artworkMaterial = AssetDatabase.LoadAssetAtPath<Material>(UnlitMaterialPath);
            var room = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Rooms/Prefabs/room-basic-tree-grove.prefab");
            foreach (SpriteRenderer source in room.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (source.sortingOrder != -100 || source.sprite == null || !source.enabled) continue;
                var copy = MakeObject("Room floor").AddComponent<SpriteRenderer>();
                copy.transform.SetParent(references.transform, false);
                copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                copy.transform.localScale = source.transform.lossyScale;
                copy.sprite = source.sprite;
                copy.sharedMaterial = artworkMaterial;
                copy.color = source.color;
                copy.drawMode = source.drawMode;
                copy.size = source.size;
                copy.sortingOrder = -100;
            }
            normalBoss = FindSprite(BossArt + "CrayonHero_WhirlwindHover_1.png");
            goldenBoss = FindSprite(BossArt + "CrayonHero_Golden_WhirlwindHoverV2_1.png");
            boss = AddCharacter("Crayon Hero", normalBoss, new Vector2(-3.65f, 1.15f), 1f);
            Sprite player = FindSprite("Assets/Resources/Characters/Erpin_Walking.png");
            float playerScale = player == null ? 1f : 0.95f / player.bounds.size.y;
            AddCharacter("Erpin", player, new Vector2(2.61f, -2.83f), playerScale);

            previewCamera = MakeObject("Tempest preview camera").AddComponent<Camera>();
            previewCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            previewCamera.enabled = false;
            previewCamera.scene = scene;
            previewCamera.orthographic = true;
            previewCamera.orthographicSize = 4.25f;
            previewCamera.transform.position = new Vector3(0f, -0.07f, -10f);
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = new Color(0.10f, 0.09f, 0.16f);
            frame = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            previewCamera.targetTexture = frame;
        }

        private static Sprite FindSprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();

        private SpriteRenderer AddCharacter(string name, Sprite sprite, Vector2 position, float scale)
        {
            var renderer = MakeObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(references.transform, false);
            renderer.transform.localPosition = position;
            renderer.transform.localScale = Vector3.one * scale;
            renderer.sprite = sprite;
            renderer.sharedMaterial = artworkMaterial;
            renderer.sortingOrder = 10;
            return renderer;
        }

        private CodexCrayonTempest MakeEffect(CodexCrayonTempest.Form form, float hit, float pull, float seed)
        {
            var effect = CodexCrayonTempest.Create(form, hit, pull, seed);
            SceneManager.MoveGameObjectToScene(effect.gameObject, scene);
            return effect;
        }

        private GameObject MakeObject(string name)
        {
            var item = new GameObject(name);
            SceneManager.MoveGameObjectToScene(item, scene);
            return item;
        }

        private void Release()
        {
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            if (frame != null) { frame.Release(); DestroyImmediate(frame); }
            scene = default;
            frame = null;
        }

        public static string VerifyAndCapture(bool captureMotion = false)
        {
            var preview = CreateInstance<CodexCrayonTempestPreview>();
            Texture2D image = null;
            RenderTexture previous = RenderTexture.active;
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/codex-crayon-tempest"));
            try
            {
                preview.Build();
                foreach (float time in new[] { 0f, 0.3f, 0.85f, 1.55f, 4.85f, Duration })
                {
                    preview.age = time;
                    preview.DrawEffects();
                    foreach (var mesh in new[] { preview.projectile, preview.zone, preview.orbit }
                                 .SelectMany(effect => effect.GetComponentsInChildren<MeshFilter>()))
                        if (mesh.sharedMesh.vertices.Any(vertex =>
                            !float.IsFinite(vertex.x) || !float.IsFinite(vertex.y) || !float.IsFinite(vertex.z)))
                            throw new InvalidOperationException($"Invalid tempest geometry at {time} seconds.");
                }
                if (preview.normalBoss == null || preview.goldenBoss == null)
                    throw new InvalidOperationException("Crayon Hero reference sprite is missing.");
                preview.age = 0.85f;
                preview.DrawEffects();
                if (preview.orbit.GetComponentsInChildren<MeshFilter>().Any(mesh =>
                    mesh.GetComponent<MeshRenderer>().enabled && mesh.sharedMesh.vertexCount != 0))
                    throw new InvalidOperationException("The orbit rendered during its hidden interval.");
                preview.age = 1.55f;
                preview.DrawEffects();
                if (new[] { preview.projectile, preview.zone, preview.orbit }.Any(effect =>
                    effect.GetComponentsInChildren<MeshFilter>().Any(mesh =>
                        !mesh.GetComponent<MeshRenderer>().enabled || mesh.sharedMesh.vertexCount == 0)))
                    throw new InvalidOperationException("A visible tempest layer has no geometry.");
                Mesh volume = preview.projectile.transform.Find("Vortex volume").GetComponent<MeshFilter>().sharedMesh;
                Vector3[] before = volume.vertices;
                preview.age = 1.66f;
                preview.DrawEffects();
                if (volume.bounds.size.z < 0.5f || before.SequenceEqual(volume.vertices))
                    throw new InvalidOperationException("The vortex has no depth or its volume did not move.");
                preview.age = Duration;
                preview.DrawEffects();
                if (volume.vertexCount != 0)
                    throw new InvalidOperationException("The launched vortex remained after dissipation.");

                Directory.CreateDirectory(output);
                image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                for (int i = 0; i < 3; i++)
                {
                    preview.golden = i == 1;
                    preview.age = i == 2 ? 0.32f : 1.55f;
                    preview.DrawFrame();
                    RenderTexture.active = preview.frame;
                    image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    image.Apply();
                    string name = i == 0 ? "normal.png" : i == 1 ? "golden.png" : "forming.png";
                    File.WriteAllBytes(Path.Combine(output, name), image.EncodeToPNG());
                }
                if (captureMotion) preview.CaptureMotion(output);
                return output;
            }
            finally
            {
                RenderTexture.active = previous;
                if (image != null) DestroyImmediate(image);
                DestroyImmediate(preview);
            }
        }

        private void CaptureMotion(string output)
        {
            const int width = 800;
            const int height = 434;
            const int fps = 20;
            string folder = Path.Combine(output, "motion-frames");
            Directory.CreateDirectory(folder);
            var texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                previewCamera.targetTexture = texture;
                golden = false;
                for (int count = 0; count <= Mathf.RoundToInt(Duration * fps); count++)
                {
                    age = count / (float)fps;
                    DrawEffects();
                    previewCamera.Render();
                    RenderTexture.active = texture;
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(folder, $"frame-{count:000}.png"), image.EncodeToPNG());
                }
            }
            finally
            {
                RenderTexture.active = null;
                previewCamera.targetTexture = frame;
                texture.Release();
                DestroyImmediate(texture);
                DestroyImmediate(image);
            }
        }
    }
}
