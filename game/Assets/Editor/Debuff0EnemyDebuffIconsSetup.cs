using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    // Debuff-0: debuff icons right of the regular enemy world health bar (HUD-6 template) and right of the boss name on
    // the boss HUD (HUD-5) in the Game Scene.
    // Re-running reuses the same rows and slot templates.
    public static class Debuff0EnemyDebuffIconsSetup
    {
        public const string RowName = "Debuff Icons";
        public const string SlotTemplateName = "Debuff Icon Template";
        public const string StacksName = "Stacks";
        public const string StackMaterialPath = "Assets/Fonts/Debuff Stack Count.mat";
        public const float IconSize = 22f;
        public const float StackFontSize = 13f;
        public const float BossIconSize = 26f;
        public const float BossStackFontSize = 16f;

        public static string IconPath(DebuffKind kind) =>
            $"Assets/Resources/{EnemyDebuffIconsView.IconFolder}{EnemyStatusEffects.DebuffId(kind)}.png";

        [MenuItem("Trickal Fan Game/Debuff-0/Setup Enemy Debuff Icons")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Debuff-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ConfigureIconImporters();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Debuff-0 requires the Frontend TMP font.");
            EnsureGlyphs(font);
            Material stackMaterial = AssetDatabase.LoadAssetAtPath<Material>(StackMaterialPath);
            if (stackMaterial == null) throw new InvalidOperationException("Debuff-0 requires the stack count material.");

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Debuff-0 Enemy Debuff Icons");

            EnemyWorldHealthBarView healthBar = FindHealthBarTemplate(scene);
            RectTransform barRect = (RectTransform)healthBar.transform;
            // The row starts 4 px right of the bar and grows to the right, vertically centred on it.
            (RectTransform row, RectTransform slot) = BuildRow(barRect, new Vector2(1f, 0.5f), new Vector2(4f, 0f),
                IconSize, StackFontSize, font, stackMaterial);
            EnemyDebuffIconsView view = Component<EnemyDebuffIconsView>(healthBar.gameObject);
            view.Configure(healthBar, row, slot);
            EditorUtility.SetDirty(view);

            // Boss HUD: the row is placed after the name's last letter at runtime, so it starts at the name's pivot.
            GameBossHudView bossHud = FindBossHud(scene);
            RectTransform nameRect = bossHud.BossNameText.rectTransform;
            (RectTransform bossRow, RectTransform bossSlot) = BuildRow(nameRect, nameRect.pivot, Vector2.zero,
                BossIconSize, BossStackFontSize, font, stackMaterial);
            EnemyDebuffIconsView bossView = Component<EnemyDebuffIconsView>(bossHud.gameObject);
            bossView.ConfigureBoss(bossHud, bossHud.BossNameText, bossRow, bossSlot);
            EditorUtility.SetDirty(bossView);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Debuff-0 setup.");
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log("Debuff-0 setup complete: regular enemy health bars and the boss HUD name show debuff icons with stack counts.");
        }

        private static (RectTransform Row, RectTransform Slot) BuildRow(RectTransform parent, Vector2 anchor,
            Vector2 position, float iconSize, float stackFontSize, TMP_FontAsset font, Material stackMaterial)
        {
            RectTransform row = Rect(parent, RowName, anchor, new Vector2(0f, 0.5f), position, new Vector2(0f, iconSize));
            RectTransform slot = Rect(row, SlotTemplateName, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(iconSize, iconSize));
            Image icon = Component<Image>(slot.gameObject);
            icon.sprite = EnemyDebuffIconsView.LoadIcon(EnemyStatusEffects.DebuffKinds[0]);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = Color.white;

            // "×N" sits just right of the icon, a little low so it reads as the icon's count.
            RectTransform stacksRect = Rect(slot, StacksName, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(1f, -iconSize * 0.18f), new Vector2(stackFontSize * 2.4f, stackFontSize * 1.25f));
            TextMeshProUGUI stacks = Component<TextMeshProUGUI>(stacksRect.gameObject);
            stacks.font = font;
            stacks.fontSharedMaterial = stackMaterial;
            stacks.fontSize = stackFontSize;
            stacks.fontStyle = FontStyles.Bold;
            stacks.color = Color.white;
            stacks.alignment = TextAlignmentOptions.Left;
            stacks.textWrappingMode = TextWrappingModes.NoWrap;
            stacks.overflowMode = TextOverflowModes.Overflow;
            stacks.raycastTarget = false;
            stacks.text = "×2";
            slot.gameObject.SetActive(false);
            foreach (Component component in new Component[] { row, slot, icon, stacksRect, stacks })
                EditorUtility.SetDirty(component);
            return (row, slot);
        }

        public static GameBossHudView FindBossHud(Scene scene)
        {
            GameBossHudView[] views = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameBossHudView>(true)).ToArray();
            if (views.Length != 1 || views[0].BossNameText == null)
                throw new InvalidOperationException("Debuff-0 needs exactly one HUD-5 boss HUD with its name text.");
            return views[0];
        }

        public static EnemyWorldHealthBarView FindHealthBarTemplate(Scene scene)
        {
            GameObject root = scene.GetRootGameObjects().SingleOrDefault(candidate =>
                candidate.name == Week13Hud6Setup.RootName);
            Transform template = root != null ? root.transform.Find(Week13Hud6Setup.HealthBarTemplateName) : null;
            EnemyWorldHealthBarView view = template != null ? template.GetComponent<EnemyWorldHealthBarView>() : null;
            if (view == null)
                throw new InvalidOperationException("Debuff-0 needs the HUD-6 enemy health bar template in the Game Scene.");
            return view;
        }

        private static void ConfigureIconImporters()
        {
            foreach (DebuffKind kind in EnemyStatusEffects.DebuffKinds)
            {
                string path = IconPath(kind);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                    throw new InvalidOperationException(
                        $"Debuff icon missing: {path}.");
                if (importer.textureType == TextureImporterType.Sprite &&
                    importer.spriteImportMode == SpriteImportMode.Single && importer.alphaIsTransparency &&
                    !importer.mipmapEnabled) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        private static void EnsureGlyphs(TMP_FontAsset font)
        {
            const string required = "×0123456789";
            if (font.HasCharacters(required)) return;
            if (!font.TryAddCharacters(required, out string missing))
                throw new InvalidOperationException("Missing Debuff-0 glyphs: " + missing);
            EditorUtility.SetDirty(font);
            if (font.material != null) EditorUtility.SetDirty(font.material);
            foreach (Texture2D atlas in font.atlasTextures) EditorUtility.SetDirty(atlas);
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            Transform existing = parent.Find(name);
            RectTransform rect = existing as RectTransform;
            if (existing != null && rect == null) throw new InvalidOperationException(name + " requires RectTransform.");
            if (rect == null)
            {
                rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                Undo.RegisterCreatedObjectUndo(rect.gameObject, "Create " + name);
                rect.SetParent(parent, false);
            }

            Undo.RecordObject(rect, "Layout " + name);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
        }

        private static T Component<T>(GameObject owner) where T : Component
        {
            T component = owner.GetComponent<T>();
            if (component == null) component = Undo.AddComponent<T>(owner);
            else Undo.RecordObject(component, "Configure " + typeof(T).Name);
            return component;
        }
    }
}
