using UnityEngine;

namespace TrickalFanGame.Resource
{
    // Dynamite-0 (마리의 다이너마이트): while the player holds it, every bomb is the dynamite. The bomb count is not
    // touched: bombs already held, bombs picked up later and the floor drops all show and explode as dynamite. A
    // placed dynamite keeps the bomb's fuse and self damage, hits harder in a wider circle and throws sparks that
    // explode where they land (DynamiteSpark). Bombs from enemies and exploding obstacles stay ordinary bombs.
    [DisallowMultipleComponent]
    public sealed class PlayerDynamite : MonoBehaviour
    {
        public const string ArtworkKey = "artifact-mari-dynamite";
        // The id FairyKingdomArtworkView shows instead of "pickup-bomb" for a dynamite.
        public const string PickupArtworkId = "pickup-mari-dynamite";

        public static PlayerDynamite Active { get; private set; }
        public static bool IsHeld => Active != null && Active.IsConfigured;

        private float enemyDamage;
        private float explosionRadius;
        private int sparkCount;
        private float sparkDamage;

        public bool IsConfigured => enemyDamage > 0f && explosionRadius > 0f;
        public float EnemyDamage => enemyDamage;
        public float ExplosionRadius => explosionRadius;
        public int SparkCount => sparkCount;
        public float SparkDamage => sparkDamage;

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this) Active = null;
        }

        // Magic-1: the held artifacts are being replaced; bombs are ordinary again unless the dynamite stays.
        public void ClearArtifactConfiguration()
        {
            enemyDamage = 0f;
            explosionRadius = 0f;
            sparkCount = 0;
            sparkDamage = 0f;
        }

        // One stack: the first configuration wins, like the other single-stack artifact components.
        public void Configure(float configuredEnemyDamage, float configuredRadius, int configuredSparkCount,
            float configuredSparkDamage)
        {
            if (IsConfigured || configuredEnemyDamage <= 0f || configuredRadius <= 0f) return;
            enemyDamage = configuredEnemyDamage;
            explosionRadius = configuredRadius;
            sparkCount = Mathf.Max(0, configuredSparkCount);
            sparkDamage = Mathf.Max(0f, configuredSparkDamage);
            if (isActiveAndEnabled) Active = this;
        }

        public void ApplyTo(PlacedBomb bomb)
        {
            if (bomb != null && IsConfigured)
                bomb.ConfigureDynamite(enemyDamage, explosionRadius, sparkCount, sparkDamage);
        }
    }
}
