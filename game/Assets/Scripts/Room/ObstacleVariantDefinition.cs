using System;
using System.Collections.Generic;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // Obstacle-5: how an obstacle kind breaks. A vault ignores attack and skill hits; a player bomb explosion or one
    // key spent on touch opens it.
    public enum ObstacleBreakRule
    {
        Hits = 0,
        BombOrKey = 1,
    }

    // One obstacle kind a candidate slot can become. Obstacle-5 adds the break rule, how many pickups a successful
    // drop roll leaves, a rare single item (a spell or an artifact) rolled separately from the drop table, and a
    // chance to explode like a player bomb instead of dropping anything. Bomb-Chain: a kind without a fuse explodes
    // at once, and when caught in another explosion waits only a short chain delay, so a row of them goes off in
    // sequence. A kind with a fuse (Shady's random box, whose explosion is a surprise) leaves a visible bomb instead.
    [CreateAssetMenu(fileName = "ObstacleVariant", menuName = "Trickal Fan Game/Obstacle Variant")]
    public sealed class ObstacleVariantDefinition : ScriptableObject
    {
        [SerializeField] private string variantId;
        [SerializeField, Min(1)] private int requiredHits = DestructibleObstacle.DefaultRequiredHits;
        [SerializeField] private ResourceDropTable dropTable;
        [SerializeField] private Color intactColor = new(0.62f, 0.45f, 0.3f);
        [SerializeField] private Color crackedColor = new(0.3f, 0.2f, 0.14f);
        [SerializeField] private ObstacleBreakRule breakRule = ObstacleBreakRule.Hits;
        [SerializeField, Min(1)] private int dropCount = 1;
        [SerializeField, Range(0f, 1f)] private float rareItemChance;
        [Tooltip("희귀 아이템이 나올 때 스펠 대신 아티팩트가 나오는 비율입니다.")]
        [SerializeField, Range(0f, 1f)] private float rareArtifactShare;
        [SerializeField] private ItemDefinition[] rareSpells = Array.Empty<ItemDefinition>();
        [SerializeField] private SingleUseItemPickup spellPickupPrefab;
        [SerializeField] private ItemPickup artifactPickupPrefab;
        [Tooltip("부서질 때 드롭 대신 폭발할 확률입니다. 폭발은 플레이어 폭탄과 같습니다.")]
        [SerializeField, Range(0f, 1f)] private float explosionChance;
        [Tooltip("0보다 크면 부서진 자리에 폭탄이 나타나 이 시간 뒤 터집니다. 0이면 부서지는 즉시 터집니다.")]
        [SerializeField, Min(0f)] private float explosionFuse;
        [Tooltip("도화선이 0인 종류가 다른 폭발에 휘말렸을 때 터지기까지의 짧은 간격입니다.")]
        [SerializeField, Min(0f)] private float explosionChainDelay = 0.12f;
        [SerializeField] private PlacedBomb explosionPrefab;
        [Tooltip("폭발하지 않았을 때 드롭 대신 적이 나올 확률입니다.")]
        [SerializeField, Range(0f, 1f)] private float enemyChance;
        [SerializeField, Min(1)] private int enemyCount = 1;
        [SerializeField] private GameObject enemyPrefab;
        [Tooltip("0보다 크면 플레이어에게 맞을 때마다(부서지는 타격 포함) 이 적이 이만큼 나옵니다. 행운과 무관합니다.")]
        [SerializeField, Min(0)] private int enemiesPerHit;
        [SerializeField] private GameObject hitEnemyPrefab;
        [Tooltip("부서질 때 드롭과 별도로 이 아티팩트가 나올 확률입니다. 행운이 적용됩니다. 아티팩트가 비어 있으면 나오지 않습니다.")]
        [SerializeField, Range(0f, 1f)] private float featuredArtifactChance;
        [SerializeField] private ItemDefinition featuredArtifact;

        public string VariantId => variantId;
        public int RequiredHits => Mathf.Max(1, requiredHits);
        public ResourceDropTable DropTable => dropTable;
        public Color IntactColor => intactColor;
        public Color CrackedColor => crackedColor;
        public ObstacleBreakRule BreakRule => breakRule;
        public int DropCount => Mathf.Max(1, dropCount);
        public float RareItemChance => rareItemChance;
        public float RareArtifactShare => rareArtifactShare;
        public IReadOnlyList<ItemDefinition> RareSpells => rareSpells ?? Array.Empty<ItemDefinition>();
        public SingleUseItemPickup SpellPickupPrefab => spellPickupPrefab;
        public ItemPickup ArtifactPickupPrefab => artifactPickupPrefab;
        public float ExplosionChance => explosionChance;
        public float ExplosionFuse => explosionFuse;
        public float ExplosionChainDelay => explosionChainDelay;
        public PlacedBomb ExplosionPrefab => explosionPrefab;
        public float EnemyChance => enemyChance;
        public int EnemyCount => Mathf.Max(1, enemyCount);
        public GameObject EnemyPrefab => enemyPrefab;
        public int EnemiesPerHit => hitEnemyPrefab != null ? enemiesPerHit : 0;
        public GameObject HitEnemyPrefab => hitEnemyPrefab;
        public float FeaturedArtifactChance => featuredArtifactChance;
        public ItemDefinition FeaturedArtifact => featuredArtifact;

        public void Configure(string configuredVariantId, int configuredRequiredHits,
            ResourceDropTable configuredDropTable, Color configuredIntactColor, Color configuredCrackedColor)
        {
            variantId = configuredVariantId;
            requiredHits = Mathf.Max(1, configuredRequiredHits);
            dropTable = configuredDropTable;
            intactColor = configuredIntactColor;
            crackedColor = configuredCrackedColor;
        }

        public void ConfigureBreakAndDrops(ObstacleBreakRule configuredBreakRule, int configuredDropCount)
        {
            breakRule = configuredBreakRule;
            dropCount = Mathf.Max(1, configuredDropCount);
        }

        public void ConfigureRareItems(float configuredChance, float configuredArtifactShare,
            ItemDefinition[] configuredSpells, SingleUseItemPickup configuredSpellPickupPrefab,
            ItemPickup configuredArtifactPickupPrefab)
        {
            rareItemChance = Mathf.Clamp01(configuredChance);
            rareArtifactShare = Mathf.Clamp01(configuredArtifactShare);
            rareSpells = configuredSpells ?? Array.Empty<ItemDefinition>();
            spellPickupPrefab = configuredSpellPickupPrefab;
            artifactPickupPrefab = configuredArtifactPickupPrefab;
        }

        public void ConfigureExplosion(float configuredChance, float configuredFuse, float configuredChainDelay,
            PlacedBomb configuredPrefab)
        {
            explosionChance = Mathf.Clamp01(configuredChance);
            explosionFuse = Mathf.Max(0f, configuredFuse);
            explosionChainDelay = Mathf.Max(0f, configuredChainDelay);
            explosionPrefab = configuredPrefab;
        }

        public void ConfigureEnemies(float configuredChance, int configuredCount, GameObject configuredPrefab)
        {
            enemyChance = Mathf.Clamp01(configuredChance);
            enemyCount = Mathf.Max(1, configuredCount);
            enemyPrefab = configuredPrefab;
        }

        // Honey-0: an obstacle that releases enemies on every hit while it still stands (the beehive's 쥬비).
        public void ConfigureHitEnemies(int configuredCount, GameObject configuredPrefab)
        {
            enemiesPerHit = Mathf.Max(0, configuredCount);
            hitEnemyPrefab = configuredPrefab;
        }

        // Honey-0: one specific artifact rolled on its own when the obstacle breaks (the beehive's 베니의 꿀단지).
        // It spawns through the artifact pickup Prefab.
        public void ConfigureFeaturedArtifact(float configuredChance, ItemDefinition configuredArtifact,
            ItemPickup configuredArtifactPickupPrefab)
        {
            featuredArtifactChance = Mathf.Clamp01(configuredChance);
            featuredArtifact = configuredArtifact;
            if (configuredArtifactPickupPrefab != null) artifactPickupPrefab = configuredArtifactPickupPrefab;
        }

        public bool TryValidate(out string error)
        {
            if (!StableRoomId.TryValidate(variantId, "Obstacle variant", out error)) return false;
            if (requiredHits < 1)
            {
                error = $"Obstacle variant '{variantId}' needs at least one hit.";
                return false;
            }

            // Only a kind that always explodes may go without a drop table.
            if (dropTable == null ? explosionChance < 1f : !dropTable.TryValidate(out error))
            {
                error = $"Obstacle variant '{variantId}' needs a valid drop table. {error}";
                return false;
            }

            if (explosionChance > 0f && explosionPrefab == null)
            {
                error = $"Obstacle variant '{variantId}' needs the bomb Prefab for its explosion.";
                return false;
            }

            if (enemyChance > 0f && (enemyPrefab == null || enemyPrefab.GetComponent<Combat.Health>() == null))
            {
                error = $"Obstacle variant '{variantId}' needs an enemy Prefab with Health for its enemies.";
                return false;
            }

            if (enemiesPerHit > 0 && (hitEnemyPrefab == null || hitEnemyPrefab.GetComponent<Combat.Health>() == null))
            {
                error = $"Obstacle variant '{variantId}' needs an enemy Prefab with Health for its per-hit enemies.";
                return false;
            }

            if (featuredArtifact != null &&
                (!featuredArtifact.IsValid || featuredArtifact.Kind != ItemKind.Artifact || artifactPickupPrefab == null))
            {
                error = $"Obstacle variant '{variantId}' featured item must be a valid artifact with the artifact " +
                        "pickup Prefab.";
                return false;
            }

            if (!Enum.IsDefined(typeof(ObstacleBreakRule), breakRule) || dropCount < 1)
            {
                error = $"Obstacle variant '{variantId}' needs a defined break rule and at least one drop.";
                return false;
            }

            if (rareItemChance > 0f)
            {
                HashSet<ItemDefinition> seenSpells = new();
                foreach (ItemDefinition spell in RareSpells)
                {
                    if (spell == null || !spell.IsValid || !spell.IsActive || spell.Kind != ItemKind.SingleUseSpell ||
                        !seenSpells.Add(spell))
                    {
                        error = $"Obstacle variant '{variantId}' rare spells must be distinct, active and valid " +
                                "single-use spells.";
                        return false;
                    }
                }

                // An artifact roll falls back to a spell when no artifact is available, so spells are always needed.
                if (seenSpells.Count == 0 || spellPickupPrefab == null)
                {
                    error = $"Obstacle variant '{variantId}' needs rare spells and the single-use item pickup Prefab.";
                    return false;
                }

                if (rareArtifactShare > 0f && artifactPickupPrefab == null)
                {
                    error = $"Obstacle variant '{variantId}' needs the artifact pickup Prefab.";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
