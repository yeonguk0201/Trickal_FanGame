using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Shop
{
    // Shows a shop decoration's damage: intact, cracked after the first hit, wrecked after the second. The third hit
    // breaks the obstacle, which removes it.
    [DisallowMultipleComponent]
    public sealed class ShopDecorPiece : MonoBehaviour
    {
        private DestructibleObstacle obstacle;
        private SpriteRenderer visual;
        private Sprite[] stages;

        // One ground shadow per kind of art ("shop-decor-sist-stall"), so every placement of it shares the reviewed
        // shadow whatever its position or wall-stretched collider.
        public const string ShadowProfilePrefix = "shop-decor-";
        private const string FirstStageSuffix = "-1";

        public string ArtId { get; private set; }
        public string ShadowProfileId => string.IsNullOrEmpty(ArtId) ? null : ShadowProfilePrefix + ArtId;
        public bool IsFlipped => visual != null && visual.flipX;

        public static string ArtIdOf(Sprite firstStage)
        {
            if (firstStage == null) return null;
            string name = firstStage.name;
            return name.EndsWith(FirstStageSuffix, System.StringComparison.Ordinal)
                ? name.Substring(0, name.Length - FirstStageSuffix.Length) : name;
        }

        public void Configure(DestructibleObstacle configuredObstacle, SpriteRenderer configuredVisual,
            Sprite[] configuredStages)
        {
            if (obstacle != null) obstacle.Hit -= OnHit;
            obstacle = configuredObstacle;
            visual = configuredVisual;
            stages = configuredStages;
            ArtId = stages != null && stages.Length > 0 ? ArtIdOf(stages[0]) : null;
            obstacle.Hit += OnHit;
            Refresh();
        }

        private void OnDestroy()
        {
            if (obstacle != null) obstacle.Hit -= OnHit;
        }

        private void OnHit(DestructibleObstacle _) => Refresh();

        private void Refresh()
        {
            if (obstacle == null || visual == null || stages == null || stages.Length == 0) return;
            visual.sprite = stages[Mathf.Clamp(obstacle.HitsTaken, 0, stages.Length - 1)];
        }
    }
}
