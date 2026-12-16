using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Enemy;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Review output only. Never saves changes to the gameplay scene, prefabs or item definitions.
    public static class GroundShadowPreviewExporter
    {
        [Serializable] public sealed class Entry
        {
            public int number;
            public string id, name, group, source;
            public float span, anchorX, anchorY, width, height;
            public float widthMultiplier, thickness, opacity, offsetX, offsetY;
        }
        [Serializable] private sealed class Manifest { public List<Entry> entries = new(); }
        private static Manifest manifest;
        private static string folder;
        private static Camera camera;
        private static GameObject floor;
        private static Scene review;

        public static void VerifyShadowsAndExportBatch()
        {
            GroundShadowVerification.Verify();
            ExportBatch();
        }

        public static void ExportBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this exporter in batch mode.");
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/ground-shadow-review"));
            Directory.CreateDirectory(folder);
            manifest = new Manifest();
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            PlayerMovement player = Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Include,
                FindObjectsSortMode.None).FirstOrDefault();
            if (player == null) throw new InvalidOperationException("Missing gameplay player.");
            foreach (Light2D existing in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                existing.enabled = false; // The isolated review uses one matching white/intensity-1 global light.
            review = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(review);
            try
            {
                camera = new GameObject("Shadow review camera").AddComponent<Camera>();
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camera.orthographic = true; camera.cullingMask = 1 << 30;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                Light2D light = new GameObject("Gameplay global light").AddComponent<Light2D>();
                light.gameObject.layer = 30; light.lightType = Light2D.LightType.Global;
                light.color = Color.white; light.intensity = 1f;
                floor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Rooms/Prefabs/room-basic-tree-grove.prefab"));
                floor.transform.position = Vector3.zero;
                Layer(floor);
                foreach (MonoBehaviour behaviour in floor.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (Collider2D collider in floor.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
                foreach (Renderer renderer in floor.GetComponentsInChildren<Renderer>(true))
                    renderer.enabled = renderer is SpriteRenderer && renderer.sortingOrder == -100;

                Capture(Object.Instantiate(player.gameObject), "player-erpin", "에르핀", "캐릭터", "SampleScene / Player");
                string[] enemies = { "ChargingEnemy", "RangedEnemy", "QuickRangedFairy", "HighBloodSugarFairy",
                    "JyubiEnemy", "SansamoEnemy", "BuseureogiCrumbMinion", "CrayonArcherMinion",
                    "CrayonAxeMinion", "CrayonMageMinion", "CrayonShieldMinion", "CrayonHeroBoss",
                    "SaemaeumVaultBoss", "TestBoss" };
                foreach (string name in enemies) Capture(Prefab(name), name, EnemyName(name), "적·보스", name + ".prefab");
                foreach (string color in new[] { "cream", "chocolate" })
                {
                    GameObject owner = Prefab("BuseureogiCrumbMinion");
                    owner.GetComponent<FairyKingdomArtworkView>().SetArtwork("crumb-minion-" + color);
                    // This mode selects the configured color rather than the prefab's default variant.
                    Capture(owner, "crumb-" + color, "부스러기 · " + color, "적·보스", "BuseureogiCrumbMinion.prefab");
                }
                GameObject grove = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Rooms/Prefabs/room-basic-tree-grove.prefab");
                DestructibleObstacle tree = grove.GetComponentsInChildren<DestructibleObstacle>(true)
                    .First(value => value.VariantId == "tree");
                Capture(Object.Instantiate(tree.gameObject), "tree", "나무 · 2칸", "장애물", "room-basic-tree-grove.prefab");
                Capture(Prefab("DestructibleObstacle"), "obstacle-rock", "돌", "장애물", "DestructibleObstacle.prefab");
                foreach (string guid in AssetDatabase.FindAssets("t:ObstacleVariantDefinition").OrderBy(value => value))
                {
                    var variant = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    // Layout-only kinds are appended at the end so the numbers reviewed before them stay stable.
                    if (Array.IndexOf(AppendedObstacleKinds, variant.VariantId) >= 0) continue;
                    if (FairyKingdomArtwork.Fit("obstacle-" + variant.VariantId, 1f) == null) continue;
                    GameObject owner = Prefab("DestructibleObstacle");
                    owner.GetComponent<DestructibleObstacle>().ApplyVariant(variant);
                    Capture(owner, "obstacle-" + variant.VariantId, variant.name, "장애물", AssetDatabase.GUIDToAssetPath(guid));
                }
                foreach (string name in new[] { "BuseureogiDoughObstacle", "BuseureogiCreamObstacle" })
                    Capture(Prefab(name), name, name == "BuseureogiDoughObstacle" ? "반죽 장애물" : "크림 장애물", "장애물", name + ".prefab");
                GameObject pillarRoom = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Rooms/Prefabs/room-large-central-pillar.prefab");
                var pillar = pillarRoom.GetComponentInChildren<RoomStaticObstacle>(true);
                if (pillar != null) Capture(Object.Instantiate(pillar.gameObject), "pillar", "중앙 기둥", "장애물", "room-large-central-pillar.prefab");
                foreach (ChestKind kind in Enum.GetValues(typeof(ChestKind)))
                foreach (bool open in new[] { false, true })
                {
                    GameObject owner = Prefab("TreasureChest");
                    TreasureChest chest = owner.GetComponent<TreasureChest>();
                    chest.Configure("shadow-review", kind);
                    RoomRunState state = new("shadow-review-room");
                    var record = state.RegisterChest(chest.ChestId, kind);
                    typeof(TreasureChest).GetField("record", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(chest, record);
                    if (open) state.TryOpenChest(chest.ChestId);
                    Capture(owner, "chest-" + kind + "-" + open, kind + (open ? " 상자 · 열림" : " 상자 · 닫힘"), "상자", "TreasureChest.prefab");
                }
                foreach (string name in new[] { "ElifPickup", "KeyPickup", "BombPickup", "HealthPickup", "SPPickup", "PlacedBomb" })
                {
                    GameObject owner = Prefab(name);
                    if (name == "HealthPickup" || name == "SPPickup")
                        UserArtwork.ApplyResourcePickup(owner.GetComponentInChildren<SpriteRenderer>(), name == "HealthPickup" ? "hp-pickup" : "sp-pickup");
                    else if (name == "ElifPickup")
                        UserArtwork.ApplyResourcePickup(owner.GetComponentInChildren<SpriteRenderer>(), TrickalFanGame.Resource.RunResourcePickup.GoldArtworkKey);
                    Capture(owner, name, name, "픽업·폭탄", name + ".prefab");
                }
                foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition").OrderBy(value => value))
                {
                    var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (UserArtwork.Load(item.ItemId) == null) continue;
                    // Appended at the end below, so the numbers reviewed before it stay stable.
                    if (item.ItemId == Battery0MagitechBatterySetup.ItemId) continue;
                    GameObject owner = Prefab(item.IsSingleUse ? "SingleUseItemPickup" : "ItemPickup");
                    if (item.IsSingleUse) owner.GetComponent<SingleUseItemPickup>().Configure(item, "shadow-review", false);
                    else owner.GetComponent<ItemPickup>().Configure(item);
                    Capture(owner, item.ItemId, item.DisplayName, "아이템", item.ItemId);
                }
                GameObject shop = Prefab("ShopRoom");
                ShopKeeper keeper = shop.GetComponentInChildren<ShopKeeper>(true);
                if (keeper == null) throw new InvalidOperationException("Missing shopkeeper.");
                foreach (string key in new[] { "sist", "goldi" })
                {
                    GameObject owner = Object.Instantiate(keeper.gameObject);
                    SpriteRenderer portrait = owner.GetComponent<ShopKeeper>().Portrait;
                    UserArtwork.ApplyPickup(portrait, key);
                    portrait.transform.localScale = Vector3.one * (ShopKeeper.PortraitWorldSize /
                        Mathf.Max(portrait.sprite.bounds.size.x, portrait.sprite.bounds.size.y));
                    foreach (Renderer extra in owner.GetComponentsInChildren<Renderer>(true)) if (extra != portrait) extra.enabled = false;
                    Capture(owner, "npc-" + key, key == "sist" ? "시스트" : "골디", "상점 NPC", "ShopRoom / Keeper");
                }
                Object.DestroyImmediate(shop);
                // Append new appearances so previously reviewed asset numbers stay stable.
                Capture(Prefab("LivelyLowBloodSugarFairy"), "LivelyLowBloodSugarFairy", "저혈당 요정 - 활발",
                    "적·보스", "LivelyLowBloodSugarFairy.prefab");
                string[] trapNames = { "바닥 가시", "주기 가시", "불", "피해 장판", "거미줄", "가시 돌", "독버섯" };
                // Only the first seven kinds here; later kinds are appended at the end so numbers stay stable.
                foreach (RoomTrapKind kind in Enum.GetValues(typeof(RoomTrapKind)))
                {
                    if ((int)kind >= trapNames.Length) continue;
                    string path = Week25Trap0Setup.PrefabPath(kind);
                    Capture(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path)),
                        RoomTrap.ArtworkIdOf(kind), trapNames[(int)kind], "함정", path);
                }
                // Enemies still on the default shadow (2026-11-04). Appended so earlier numbers stay stable.
                const string added = "적 · 그림자 추가";
                Capture(Prefab("TestEnemy"), "TestEnemy", "불효자손", added, "TestEnemy.prefab");
                Capture(Prefab("LobbingFairy"), "LobbingFairy", "곡사형 · 저혈당 요정-광기", added, "LobbingFairy.prefab");
                Capture(Prefab("SelfDestructFairy"), "SelfDestructFairy", "자폭형 · 산사모-광기", added, "SelfDestructFairy.prefab");
                Capture(Prefab("AmbushFairy"), "AmbushFairy", "잠복형 · 나온 모습", added, "AmbushFairy.prefab",
                    owner => AmbushPose(owner, AmbushEnemyMotion.SurfacedFrame));
                Capture(Prefab("AmbushFairy"), "AmbushFairy-burrowed", "잠복형 · 흙더미", added, "AmbushFairy.prefab",
                    owner => AmbushPose(owner, AmbushEnemyMotion.MoundFrame));
                Capture(Prefab("NururingFairyWarrior"), "NururingFairyWarrior", "누루링-요정전사", added,
                    "NururingFairyWarrior.prefab");
                Capture(Prefab("NururingSplit"), "NururingSplit", "누루링 분열체", added, "NururingSplit.prefab");
                // Reward altar (2026-11-11): the altar's floor shadow and the gift's shadow on the altar top.
                // The gift's review counts the altar as floor so the adjustable shadow draws on top of it.
                const string altarGroup = "보상 제단";
                string altarSource = "room prefab / " + InGamePresentationSetup.AltarVisualName;
                Capture(RewardAltar(), InGamePresentationSetup.AltarShadowProfileId, "보상 제단 · 바닥", altarGroup,
                    altarSource, null, owner => owner.transform.Find(InGamePresentationSetup.AltarSpriteName).gameObject);
                Capture(RewardAltar(), InGamePresentationSetup.GiftShadowProfileId, "보상 선물 · 제단 위", altarGroup,
                    altarSource, null, owner => owner.transform.Find(InGamePresentationSetup.GiftName).gameObject,
                    owner => new Renderer[] { owner.transform.Find(InGamePresentationSetup.AltarSpriteName)
                        .GetComponent<SpriteRenderer>() });
                // Trap-2 머드케이크, appended after the earlier reviewed numbers.
                string mudPath = Week25Trap0Setup.PrefabPath(RoomTrapKind.MudCake);
                Capture(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(mudPath)),
                    RoomTrap.ArtworkIdOf(RoomTrapKind.MudCake), "머드케이크", "함정", mudPath);
                // 새마음금고 황금 기둥 (2026-11-20): a boss summon with its own drawing, standing fully risen.
                Capture(GoldPillar(), SaemaeumGoldPillar.ShadowProfileId, "새마음금고 황금 기둥", "보스 소환물",
                    "SaemaeumGoldPillar.Create");
                // 상점·골디 상점 장식 (2026-11-26): one entry per kind of art, intact, unmirrored.
                ShopDecorDefinition decorDefinition = AssetDatabase.LoadAssetAtPath<ShopDecorDefinition>(
                    ShopDecorSetup.DefinitionPath);
                if (decorDefinition == null) throw new InvalidOperationException("Missing shop decor definition.");
                foreach (ShopDecorDefinition.Theme theme in decorDefinition.Themes)
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (ShopDecorDefinition.Piece piece in theme.pieces.OrderBy(value => value.flipX))
                    {
                        string art = ShopDecorPiece.ArtIdOf(piece.stages[0]);
                        if (!seen.Add(art)) continue;
                        DestructibleObstacle built = ShopRoomDecor.BuildPiece(piece, null,
                            new RoomRunState("shadow-review-shop"), 0, null, null);
                        string id = built.GetComponent<ShopDecorPiece>().ShadowProfileId;
                        Capture(built.gameObject, id, ShopDecorName(art), theme.kind == ShopKind.Goldi ? "골디 상점 장애물" : "상점 장애물",
                            ShopDecorSetup.DefinitionPath + " / " + art);
                    }
                }
                // Chapel-1 (2026-12-01): the 교단 keepers, appended so earlier numbers stay stable.
                GameObject chapel = Prefab("ChapelRoom");
                TrickalFanGame.Chapel.ChapelKeeper chapelKeeper =
                    chapel.GetComponentInChildren<TrickalFanGame.Chapel.ChapelKeeper>(true);
                if (chapelKeeper == null) throw new InvalidOperationException("Missing chapel keeper.");
                foreach (ChapelKeeperKind kind in new[] { ChapelKeeperKind.Nere, ChapelKeeperKind.Speaky })
                {
                    GameObject owner = Object.Instantiate(chapelKeeper.gameObject);
                    var preview = owner.GetComponent<TrickalFanGame.Chapel.ChapelKeeper>();
                    preview.ShowForPreview(kind);
                    foreach (Renderer extra in owner.GetComponentsInChildren<Renderer>(true))
                        if (extra != preview.Portrait) extra.enabled = false;
                    Capture(owner, GroundShadowProfiles.ResolveId(owner, null),
                        TrickalFanGame.Chapel.ChapelScript.KeeperName(kind) +
                        (kind == ChapelKeeperKind.Speaky ? " (네르 흉내)" : string.Empty),
                        "교단 NPC", "ChapelRoom / Chapel Keeper");
                }
                Object.DestroyImmediate(chapel);
                // Battery-0·Battery-1 (2026-12-02): 마도공학배터리 and the battery pack, appended.
                ItemDefinition magitech = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                    $"Assets/Items/{Battery0MagitechBatterySetup.ItemId}.asset");
                if (magitech == null) throw new InvalidOperationException("Missing 마도공학배터리.");
                GameObject magitechOwner = Prefab("ItemPickup");
                magitechOwner.GetComponent<ItemPickup>().Configure(magitech);
                Capture(magitechOwner, magitech.ItemId, magitech.DisplayName, "아이템", magitech.ItemId);
                GameObject batteryOwner = Prefab("PowerBatteryPickup");
                UserArtwork.ApplyResourcePickup(batteryOwner.GetComponentInChildren<SpriteRenderer>(),
                    PowerBatteryPickup.ArtworkKey);
                Capture(batteryOwner, "PowerBatteryPickup", Battery1PowerBatterySetup.ShopDisplayName, "픽업·폭탄",
                    "PowerBatteryPickup.prefab");
                // Honey-0 벌집 (159) and Drop-1 호박 (160): layout-only obstacles, appended in that order.
                foreach (string kind in AppendedObstacleKinds)
                {
                    string variantPath = $"{Week20Obstacle4Setup.VariantFolder}/{kind}.asset";
                    var variant = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(variantPath);
                    if (variant == null) throw new InvalidOperationException($"Missing obstacle kind {variantPath}.");
                    GameObject owner = Prefab("DestructibleObstacle");
                    owner.GetComponent<DestructibleObstacle>().ApplyVariant(variant);
                    Capture(owner, "obstacle-" + kind, kind == "beehive" ? "벌집" : Drop1ObstacleDropsSetup.PumpkinDisplayName,
                        "장애물", variantPath);
                }
                File.WriteAllText(Path.Combine(folder, "manifest.json"), JsonUtility.ToJson(manifest, true),
                    new System.Text.UTF8Encoding(false));
                Debug.Log($"Ground shadow review exported: {manifest.entries.Count} actual gameplay appearances, " +
                    "Unity composite/body/shadow/floor layers; gameplay assets unchanged.");
            }
            finally { EditorSceneManager.CloseScene(review, true); }
        }

        private static readonly string[] AppendedObstacleKinds = { "beehive", Drop1ObstacleDropsSetup.PumpkinVariantId };

        private static GameObject Prefab(string name)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab");
            if (prefab == null) throw new InvalidOperationException("Missing prefab: " + name);
            return Object.Instantiate(prefab);
        }
        private static GameObject GoldPillar()
        {
            SaemaeumGoldPillar pillar = SaemaeumGoldPillar.Create(Vector2.zero, 0f, 0f, 0.6f,
                TrickalFanGame.Combat.EnemyDamageTier.Light, 7f, 0.2f, 3, null, null, 0);
            pillar.Tick(0f);
            pillar.Tick(1f);
            pillar.RefreshArtwork();
            if (!pillar.HasEmerged) throw new InvalidOperationException("The review gold pillar did not rise.");
            return pillar.gameObject;
        }

        // The altar and gift as the room prefabs carry them, gift at its resting height.
        private static GameObject RewardAltar()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Rooms/Prefabs" }).OrderBy(value => value))
            {
                GameObject room = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                RewardRoom reward = room.GetComponentInChildren<RewardRoom>(true);
                Transform visual = reward != null ? reward.transform.Find(InGamePresentationSetup.AltarVisualName) : null;
                if (visual != null) return Object.Instantiate(visual.gameObject);
            }
            throw new InvalidOperationException("No room prefab has a reward altar.");
        }
        private static string ShopDecorName(string art) => art switch
        {
            "sist-stall" => "시스트 · 가판대", "sist-sign" => "시스트 · 간판",
            "sist-crates" => "시스트 · 상자 더미", "sist-crate-potion" => "시스트 · 물약 상자",
            "goldi-stall" => "골디 · 가판대", "goldi-treasure" => "골디 · 보물 더미",
            "goldi-pedestal" => "골디 · 받침대", "goldi-barrel" => "골디 · 통",
            "goldi-crate-gold" => "골디 · 금화 상자", _ => art,
        };
        private static void Layer(GameObject owner)
        {
            foreach (Transform node in owner.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 30;
        }
        // Enemy-7: the renamed enemies read their display name from one table.
        private static string EnemyName(string name) =>
            Week25Enemy7Setup.EnemyDisplayNames.TryGetValue(name, out string renamed) ? renamed : name switch
        {
            "RangedEnemy" => "원거리 요정",
            "HighBloodSugarFairy" => "고혈당 요정", "JyubiEnemy" => "쥬비",
            "BuseureogiCrumbMinion" => "부스러기 · 분홍", "CrayonHeroBoss" => "크레용사용",
            "SaemaeumVaultBoss" => "새마음금고", _ => name,
        };
        // 잠복형's drawn frame and state. Under the floor its root body circle is off, as in play
        // (AmbushEnemyController.SetHidden), so the shadow falls back to the drawn mound like in the game.
        private static void AmbushPose(GameObject owner, int frame)
        {
            AmbushEnemyController controller = owner.GetComponent<AmbushEnemyController>();
            foreach (Collider2D collider in owner.GetComponents<Collider2D>())
                collider.enabled = frame != AmbushEnemyMotion.MoundFrame;
            typeof(AmbushEnemyController).GetMethod("SetState", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(controller, new object[] { frame == AmbushEnemyMotion.MoundFrame
                    ? AmbushEnemyController.AmbushState.Burrowed : AmbushEnemyController.AmbushState.Surfaced, 0f });
            AmbushEnemyMotion motion = owner.GetComponent<AmbushEnemyMotion>();
            if (motion == null || !motion.HasFrames || motion.Frames[frame] == null)
                throw new InvalidOperationException("Missing 잠복형 frame: " + frame);
            FairyKingdomArtworkView view = owner.GetComponent<FairyKingdomArtworkView>();
            SpriteRenderer visual = view != null && view.Visual != null ? view.Visual : owner.GetComponentInChildren<SpriteRenderer>();
            visual.sprite = motion.Frames[frame];
            visual.color = Color.white;
        }
        // shadowOwner: the child that casts the reviewed shadow (default: the owner itself).
        // backdrop: renderers reviewed as part of the floor, so the shadow is drawn over them (the gift's altar).
        private static void Capture(GameObject owner, string id, string name, string group, string sourcePath,
            Action<GameObject> pose = null, Func<GameObject, GameObject> shadowOwner = null,
            Func<GameObject, Renderer[]> backdrop = null)
        {
            try
            {
                owner.transform.SetParent(null); owner.transform.position = Vector3.zero; owner.SetActive(true); Layer(owner);
                foreach (MonoBehaviour behaviour in owner.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                var art = owner.GetComponent<FairyKingdomArtworkView>();
                if (art != null) art.Refresh();
                pose?.Invoke(owner);
                var trap = owner.GetComponent<RoomTrap>();
                if (trap != null)
                {
                    trap.RestartCycle(0f);
                    trap.RefreshPeriodicArtwork(trap.StateAt(0f));
                }
                GameObject caster = shadowOwner != null ? shadowOwner(owner) : owner;
                GroundShadow shadow = GroundShadow.Ensure(caster); shadow.enabled = true;
                Physics2D.SyncTransforms(); shadow.Refresh();
                if (shadow.Visual == null || !shadow.Visual.enabled) throw new InvalidOperationException("Missing shadow: " + id);
                shadow.Visual.gameObject.layer = 30;
                Renderer[] under = backdrop != null ? backdrop(owner) : Array.Empty<Renderer>();
                Renderer[] bodies = owner.GetComponentsInChildren<Renderer>(true)
                    .Where(value => value != shadow.Visual && value.enabled && Array.IndexOf(under, value) < 0).ToArray();
                Bounds bounds = bodies[0].bounds;
                foreach (Renderer body in bodies) bounds.Encapsulate(body.bounds);
                foreach (Renderer body in under) bounds.Encapsulate(body.bounds);
                bounds.Encapsulate(shadow.Visual.bounds);
                float span = Mathf.Max(3.4f, Mathf.Max(bounds.size.x, bounds.size.y) + 0.9f);
                camera.orthographicSize = span * 0.5f;
                camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
                int number = manifest.entries.Count + 1;
                string prefix = number.ToString("D3");
                floor.SetActive(true); Render(prefix + "-game.png");
                foreach (Renderer body in under) body.enabled = false;
                floor.SetActive(false); shadow.Visual.enabled = false; Render(prefix + "-body.png");
                foreach (Renderer body in bodies) body.enabled = false;
                shadow.Visual.enabled = true; Render(prefix + "-shadow.png");
                // The floor layer keeps the backdrop; with none it is just the room floor, as before.
                shadow.Visual.enabled = false;
                foreach (Renderer body in under) body.enabled = true;
                if (under.Length == 0) owner.SetActive(false);
                floor.SetActive(true); Render(prefix + "-floor.png");
                Vector3 anchor = camera.WorldToViewportPoint(shadow.Visual.transform.position);
                SerializedObject settings = new(shadow);
                if (GroundShadowProfiles.TryGet(GroundShadowProfiles.ResolveId(caster, shadow.ProfileId), out var expected))
                {
                    foreach (string property in new[] { "widthMultiplier", "thickness", "opacity" })
                    {
                        float target = property == "widthMultiplier" ? expected.widthMultiplier :
                            property == "thickness" ? expected.thickness : expected.opacity;
                        if (Mathf.Abs(settings.FindProperty(property).floatValue - target) > 0.00001f)
                            throw new InvalidOperationException("Reviewed shadow setting mismatch: " + id + "/" + property);
                    }
                    if ((settings.FindProperty("offset").vector2Value - new Vector2(expected.offsetX, expected.offsetY)).sqrMagnitude > 0.00000001f)
                        throw new InvalidOperationException("Reviewed shadow offset mismatch: " + id);
                }
                manifest.entries.Add(new Entry
                {
                    number = number, id = id, name = name, group = group, source = sourcePath, span = span,
                    anchorX = anchor.x, anchorY = 1f - anchor.y,
                    width = shadow.Visual.bounds.size.x, height = shadow.Visual.bounds.size.y,
                    widthMultiplier = settings.FindProperty("widthMultiplier").floatValue,
                    thickness = settings.FindProperty("thickness").floatValue,
                    opacity = settings.FindProperty("opacity").floatValue,
                    offsetX = settings.FindProperty("offset").vector2Value.x,
                    offsetY = settings.FindProperty("offset").vector2Value.y,
                });
            }
            finally { Object.DestroyImmediate(owner); }
        }
        private static void Render(string filename)
        {
            const int size = 480;
            RenderTexture target = new(size, size, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Texture2D image = new(size, size, TextureFormat.RGBA32, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, size, size), 0, 0); image.Apply();
                File.WriteAllBytes(Path.Combine(folder, filename), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null; RenderTexture.active = previous;
                Object.DestroyImmediate(target); Object.DestroyImmediate(image);
            }
        }
    }
}
