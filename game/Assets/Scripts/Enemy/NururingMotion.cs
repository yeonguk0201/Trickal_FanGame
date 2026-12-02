using TrickalFanGame.Frontend;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    // Changes the fitted drawing after ArtworkView refreshes it. The body follows its existing chase and lunge.
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    [RequireComponent(typeof(FairyKingdomArtworkView), typeof(Rigidbody2D), typeof(EnemyBehaviorContext))]
    public sealed class NururingMotion : MonoBehaviour
    {
        private const int Columns = 4;
        private const int Rows = 2;
        private const float VisibleWidthInCell = 256f / 352f;
        private const float StrideLength = 0.95f;
        private const float SettleDuration = 0.22f;
        private const float ContactImpactDuration = 0.12f;

        [SerializeField] private Texture2D movementAtlas;
        [SerializeField] private Texture2D attackAtlas;

        private readonly Sprite[] movementFrames = new Sprite[Columns * Rows];
        private readonly Sprite[] attackFrames = new Sprite[Columns * Rows];
        private FairyKingdomArtworkView artwork;
        private Rigidbody2D body;
        private EnemyBehaviorContext behavior;
        private MeleeEnemyAttack melee;
        private ContactDamage contact;
        private Vector2 previousPosition;
        private float travelCycle;
        private bool moving;
        private float phaseStartedAt;
        private Sprite renderedFrame;
        private SpriteRenderer hiddenSplitVisual;
        private float splitRevealAt;

        public bool IsAwaitingSplitReveal => hiddenSplitVisual != null;

        public void DeferSplitReveal(float revealAt)
        {
            SpriteRenderer visual = GetComponent<FairyKingdomArtworkView>().Visual;
            if (!isActiveAndEnabled || visual == null || !visual.enabled) return;
            hiddenSplitVisual = visual;
            splitRevealAt = revealAt;
            visual.enabled = false;
        }

        public void UpdateSplitReveal(float currentTime)
        {
            if (IsAwaitingSplitReveal && currentTime >= splitRevealAt) RestoreSplitVisual();
        }

        private void OnEnable()
        {
            artwork = GetComponent<FairyKingdomArtworkView>();
            body = GetComponent<Rigidbody2D>();
            behavior = GetComponent<EnemyBehaviorContext>();
            melee = GetComponent<MeleeEnemyAttack>();
            contact = GetComponent<ContactDamage>();
            previousPosition = body.position;
            travelCycle = 0f;
            moving = false;
            phaseStartedAt = Time.time;
            if (melee != null) melee.StateChanged += OnAttackStateChanged;
        }

        private void OnAttackStateChanged(MeleeEnemyAttackState _) => phaseStartedAt = Time.time;

        private void FixedUpdate()
        {
            Vector2 position = body.position;
            float distance = Vector2.Distance(position, previousPosition);
            previousPosition = position;
            float speed = body.linearVelocity.magnitude;
            moving = !behavior.IsMovementSuppressed && speed > 0.05f && distance > 0.0001f &&
                     distance < Mathf.Max(0.5f, speed * Time.fixedDeltaTime * 3f);
            travelCycle = moving ? Mathf.Repeat(travelCycle + distance / StrideLength, 1f) : 0f;
        }

        private void LateUpdate()
        {
            UpdateSplitReveal(Time.time);
            if (artwork.Visual == null || behavior.IsActionSuppressed) return;

            MeleeEnemyAttackState state = melee != null ? melee.State : MeleeEnemyAttackState.Idle;
            float phaseAge = Time.time - phaseStartedAt;
            float contactAge = melee == null && contact != null && contact.NextDamageTime > 0f
                ? Time.time - (contact.NextDamageTime - contact.Cooldown)
                : float.PositiveInfinity;
            RenderPose(state, phaseAge, travelCycle, moving, contactAge);

            if (state != MeleeEnemyAttackState.Idle || contactAge < ContactImpactDuration)
            {
                Vector2 direction = melee != null ? melee.LockedDirection : Vector2.zero;
                if (direction == Vector2.zero && behavior.HasLivingTarget)
                    direction = (Vector2)behavior.Target.position - body.position;
                if (Mathf.Abs(direction.x) > 0.001f) artwork.Visual.flipX = direction.x > 0f;
            }
        }

        public void RenderPose(MeleeEnemyAttackState state, float phaseAge, float cycle, bool isMoving,
            float contactAge = float.PositiveInfinity)
        {
            if (artwork == null)
            {
                artwork = GetComponent<FairyKingdomArtworkView>();
                melee = GetComponent<MeleeEnemyAttack>();
            }
            if (artwork.Visual == null) return;

            int attackFrame = state switch
            {
                MeleeEnemyAttackState.Telegraph when melee != null => FrameAt(phaseAge, melee.TelegraphDuration, 0, 3),
                MeleeEnemyAttackState.Active when melee != null => FrameAt(phaseAge, melee.ActiveDuration, 3, 2),
                MeleeEnemyAttackState.Recovery when phaseAge < SettleDuration => FrameAt(phaseAge, SettleDuration, 5, 3),
                MeleeEnemyAttackState.Idle when contactAge >= 0f && contactAge < ContactImpactDuration =>
                    FrameAt(contactAge, ContactImpactDuration, 3, 2),
                MeleeEnemyAttackState.Idle when contactAge >= ContactImpactDuration &&
                    contactAge < ContactImpactDuration + SettleDuration =>
                    FrameAt(contactAge - ContactImpactDuration, SettleDuration, 5, 3),
                _ => -1,
            };

            Sprite frame = null;
            if (attackFrame >= 0)
                frame = GetFrame(attackAtlas, attackFrames, attackFrame);
            else if (state == MeleeEnemyAttackState.Idle && isMoving)
                frame = GetFrame(movementAtlas, movementFrames, (int)(Mathf.Repeat(cycle, 1f) * movementFrames.Length));

            if (frame != null) artwork.Visual.sprite = frame;
            else RestoreArtwork();
            renderedFrame = frame;
        }

        private static int FrameAt(float age, float duration, int first, int count) =>
            first + Mathf.Min(count - 1, Mathf.FloorToInt(Mathf.Clamp01(age / duration) * count));

        private Sprite GetFrame(Texture2D atlas, Sprite[] cache, int index)
        {
            if (atlas == null) return null;
            if (cache[index] != null) return cache[index];

            int width = atlas.width / Columns;
            int height = atlas.height / Rows;
            Rect rect = new(index % Columns * width, (Rows - 1 - index / Columns) * height, width, height);
            Sprite frame = Sprite.Create(atlas, rect, Vector2.one * 0.5f,
                width * VisibleWidthInCell / artwork.LocalWidth, 0, SpriteMeshType.FullRect, new Vector4(), false);
            frame.name = $"{atlas.name}_{index}";
            cache[index] = frame;
            return frame;
        }

        private void OnDisable()
        {
            if (melee != null) melee.StateChanged -= OnAttackStateChanged;
            RestoreSplitVisual();
            RestoreArtwork();
        }

        private void RestoreSplitVisual()
        {
            if (hiddenSplitVisual != null) hiddenSplitVisual.enabled = true;
            hiddenSplitVisual = null;
        }

        private void RestoreArtwork()
        {
            if (renderedFrame != null && artwork != null && artwork.Visual != null && artwork.Visual.sprite == renderedFrame)
                artwork.Refresh();
            renderedFrame = null;
        }

        private void OnDestroy()
        {
            DestroyFrames(movementFrames);
            DestroyFrames(attackFrames);
        }

        private static void DestroyFrames(Sprite[] frames)
        {
            foreach (Sprite frame in frames)
            {
                if (frame == null) continue;
                if (Application.isPlaying) Destroy(frame);
                else DestroyImmediate(frame);
            }
        }
    }
}
