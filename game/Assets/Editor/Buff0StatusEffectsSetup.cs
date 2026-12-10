using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    // Buff-0: the status effect row at the bottom-left of the Game Scene HUD (docs/plans/done/36-status-effect-hud-plan.md).
    // It keeps the 20 px margin the top-left HUD keeps from the screen edge. Re-running reuses the row and template.
    public static class Buff0StatusEffectsSetup
    {
        public const string RowName = "Status Effects";
        public const string TemplateName = "Status Effect Template";
        public const float ScreenMargin = 20f;
        public const float StackFontSize = 26f;
        // The outlined number material Debuff-0 made for its stack counts.
        public const string StackMaterialPath = Debuff0EnemyDebuffIconsSetup.StackMaterialPath;

        // The row's bottom-left corner relative to the 1920×1080 ReferenceFrame centre.
        public static Vector2 RowPosition => new(-960f + ScreenMargin, -540f + ScreenMargin);

        [MenuItem("Trickal Fan Game/Buff-0/Setup Status Effect Row")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Buff-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Buff-0 requires the Frontend TMP font.");
            Material stackMaterial = AssetDatabase.LoadAssetAtPath<Material>(StackMaterialPath);
            if (stackMaterial == null)
                throw new InvalidOperationException("Buff-0 requires the Debuff-0 stack count material: " +
                                                    StackMaterialPath);
            Sprite rounded = Week13FrontendUiAssets.LoadOrCreateRoundedSquareSprite();

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RectTransform frame = FindReferenceFrame(scene);
            GameObject player = FindPlayer(scene);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Buff-0 Status Effect Row");

            RectTransform row = Rect(frame, RowName, new Vector2(0.5f, 0.5f), Vector2.zero, RowPosition,
                StatusEffectRowModel.RowSize);
            RectTransform template = BuildTemplate(row, rounded, font, stackMaterial);
            GameStatusEffectsView view = Component<GameStatusEffectsView>(row.gameObject);
            view.Configure(player, row, template);
            EditorUtility.SetDirty(view);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Buff-0 setup.");
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log("Buff-0 setup complete: the HUD shows the player's timed and room effects at the bottom-left.");
        }

        private static RectTransform BuildTemplate(RectTransform row, Sprite rounded, TMP_FontAsset font,
            Material stackMaterial)
        {
            float size = StatusEffectRowModel.IconSize;
            RectTransform template = Rect(row, TemplateName, Vector2.zero, new Vector2(0.5f, 0.5f),
                StatusEffectRowModel.SlotCenter(0), Vector2.one * size);
            Image background = Component<Image>(template.gameObject);
            background.sprite = rounded;
            background.type = Image.Type.Simple;
            background.color = GameStatusEffectsView.BackgroundColor;
            background.raycastTarget = false;
            // The rounded background is also the mask that rounds the art and the sweep.
            Mask mask = Component<Mask>(template.gameObject);
            mask.showMaskGraphic = true;
            CanvasGroup canvasGroup = Component<CanvasGroup>(template.gameObject);
            canvasGroup.alpha = StatusEffectRowModel.TileOpacity;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            Image rarity = Component<Image>(Stretch(template, GameStatusEffectsView.RarityName).gameObject);
            rarity.sprite = null;
            rarity.color = Color.white;
            rarity.raycastTarget = false;
            rarity.enabled = false;

            RectTransform artRect = Rect(template, GameStatusEffectsView.ArtName, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size);
            Image art = Component<Image>(artRect.gameObject);
            art.sprite = null;
            art.color = Color.white;
            art.raycastTarget = false;

            Image sweep = Component<Image>(Stretch(template, GameStatusEffectsView.SweepName).gameObject);
            sweep.sprite = rounded;
            sweep.color = GameStatusEffectsView.SweepColor;
            sweep.type = Image.Type.Filled;
            sweep.fillMethod = Image.FillMethod.Radial360;
            sweep.fillOrigin = (int)Image.Origin360.Top;
            sweep.fillClockwise = true;
            sweep.fillAmount = 0f;
            sweep.raycastTarget = false;

            RectTransform stacksRect = Rect(template, GameStatusEffectsView.StacksName, new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-5f, 1f), new Vector2(size * 0.6f, StackFontSize * 1.2f));
            TextMeshProUGUI stacks = Component<TextMeshProUGUI>(stacksRect.gameObject);
            stacks.font = font;
            stacks.fontSharedMaterial = stackMaterial;
            stacks.fontSize = StackFontSize;
            stacks.color = Color.white;
            stacks.alignment = TextAlignmentOptions.BottomRight;
            stacks.textWrappingMode = TextWrappingModes.NoWrap;
            stacks.overflowMode = TextOverflowModes.Overflow;
            stacks.raycastTarget = false;
            stacks.text = string.Empty;

            // Draw order: background, rarity gradient, art, sweep, stack count.
            rarity.transform.SetSiblingIndex(0);
            art.transform.SetSiblingIndex(1);
            sweep.transform.SetSiblingIndex(2);
            stacks.transform.SetSiblingIndex(3);
            template.gameObject.SetActive(false);
            foreach (Component component in template.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            return template;
        }

        public static RectTransform FindReferenceFrame(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects().Where(root => root.name == Week13Hud1Setup.HudRootName)
                .ToArray();
            Transform frame = roots.Length == 1 ? roots[0].transform.Find("ReferenceFrame") : null;
            if (!(frame is RectTransform rect))
                throw new InvalidOperationException("Buff-0 needs exactly one HUD canvas with its ReferenceFrame.");
            return rect;
        }

        public static GameObject FindPlayer(Scene scene)
        {
            PlayerSP[] players = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayerSP>(true)).ToArray();
            if (players.Length != 1)
                throw new InvalidOperationException($"Buff-0 needs exactly one player; found {players.Length}.");
            return players[0].gameObject;
        }

        private static RectTransform Stretch(Transform parent, string name)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            return rect;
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
