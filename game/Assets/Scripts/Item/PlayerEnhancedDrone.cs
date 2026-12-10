using System.Collections.Generic;
using TrickalFanGame.Chapel;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // Drone-0 (엘레나의 강화드론, docs/plans/active/35 §2.2): drones circle the player and each fires one shot at the
    // nearest enemy in range every few seconds (shortened by attack speed), for a share of the attack power, with a weak knockback and a little
    // less range than the basic attack.
    //
    // The shot inherits what the basic attack shot carries (D11, D15): attack power and its bonuses, critical hits,
    // bonuses against burning/debuffed/shocked enemies, status effect chances, pierce, split, bounce, size, shot
    // speed, homing and execution (림의 낫). It never inherits a change of how the attack is fired (user decision
    // 2026-12-08): the drone always fires exactly one ordinary shot, so 다중 투사체, the water stream (샤샤의 항아리) and
    // any later artifact that replaces the shot stay out. Hits count on the drone's own counters for 날씨는 맑음 카드
    // and 폭발 머핀 (D13, PlayerCombatEvents.DroneHit), and a drone's kill gives no kill reward (D14).
    //
    // Stacks (user decision 2026-12-08): each stack adds one drone up to MaximumDrones (IntegerAmount); every stack
    // past that adds SecondaryMagnitude to each drone's damage ratio. The Elena-exclusive effect replaces the damage
    // ratio and the interval (D19); the per-stack growth still adds on top.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStats), typeof(Health))]
    public sealed class PlayerEnhancedDrone : MonoBehaviour
    {
        public const string DroneObjectName = "Enhanced Drone";
        // D16: the drone's range is a little shorter than the basic attack's (flight time × this share).
        public const float RangeShare = 0.85f;
        // D10: weak knockback, as a share of the basic attack formula.
        public const float KnockbackScale = 0.4f;
        // Drone shots are drawn a little smaller with dedicated laser artwork so they read apart from the player's own shots.
        public const float ShotScale = 0.8f;

        public const float OrbitRadius = 0.85f;
        public const float OrbitDegreesPerSecond = 110f;
        public const float FollowSharpness = 12f;
        public const float DroneWorldWidth = 0.5f;
        public const float BobAmplitude = 0.05f;
        public const float FirePulseSeconds = 0.15f;
        public const float FirePulseScale = 1.25f;
        // Below this horizontal offset (or walking speed) the drone keeps its facing instead of flickering.
        public const float MinimumFacingOffset = 0.05f;

        private const int EnemyLayerMask = 1 << 6;

        private readonly List<Drone> drones = new();
        private PlayerStats stats;
        private Health health;
        private PlayerActionState actionState;
        private PlayerMovement movement;
        private PlayerProjectileAttack projectileAttack;
        private SpriteRenderer body;
        private ItemEffectEntry baseEntry;
        private ItemEffectEntry exclusiveEntry;
        private ItemEffectEntry developmentExclusiveEntry;
        private string artworkKey;
        private float orbitAngle;

        private sealed class Drone
        {
            public Transform Root;
            public SpriteRenderer Renderer;
            public float NextFireTime;
            public float PulseStartTime = float.NegativeInfinity;
            public bool FacesRight = true;
            public bool Placed;
        }

        public int HeldStacks { get; private set; }
        public bool IsConfigured => baseEntry != null && HeldStacks > 0;
        public int MaximumDrones => baseEntry != null ? Mathf.Max(1, baseEntry.IntegerAmount) : 0;
        public int DroneCount => IsConfigured ? Mathf.Min(HeldStacks, MaximumDrones) : 0;
        public int ExtraStacks => IsConfigured ? Mathf.Max(0, HeldStacks - MaximumDrones) : 0;
        // The Run's character is Elena, or the development panel forces her exclusive effect on.
        public bool IsExclusiveActive => ActiveExclusive != null;
        public bool IsExclusiveForced => developmentExclusiveEntry != null;
        private ItemEffectEntry ActiveExclusive => exclusiveEntry ?? developmentExclusiveEntry;
        public float DamageRatio => !IsConfigured
            ? 0f
            : (ActiveExclusive != null ? ActiveExclusive.Magnitude : baseEntry.Magnitude) +
              baseEntry.SecondaryMagnitude * ExtraStacks;
        // The interval at attack speed 1; the player's attack speed shortens it like the basic attack cooldown.
        public float BaseFireInterval => !IsConfigured
            ? 0f
            : ActiveExclusive != null ? ActiveExclusive.IntervalSeconds : baseEntry.IntervalSeconds;
        public float FireInterval => !IsConfigured
            ? 0f
            : Mathf.Max(0.05f, BaseFireInterval / Mathf.Max(0.01f, DroneAttackSpeed));
        // Shotgun-0: the attack speed 엘프식 산탄총 gives up pays for its volley, which the drone never fires (D22).
        private float DroneAttackSpeed => stats != null ? stats.AttackSpeed / Mathf.Max(0.01f, stats.AttackSpeedFactor) : 1f;
        public float ShotSpeed => ResolveAttack() != null ? projectileAttack.ProjectileSpeed : 8f;
        public float ShotLifetime => (ResolveAttack() != null ? projectileAttack.ProjectileLifetime : 2f / 3f) *
                                     RangeShare;
        public float Range => ShotSpeed * ShotLifetime;
        public int ShotsFired { get; private set; }
        public Projectile LastShot { get; private set; }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnDisable()
        {
            SetDronesVisible(false);
        }

        private void OnEnable()
        {
            SetDronesVisible(true);
        }

        private void OnDestroy()
        {
            DestroyDrones();
        }

        // Each held stack calls this once (no stack rule: the entry repeats in full).
        public void AddStack(ItemEffectEntry entry, string itemId)
        {
            if (entry == null) return;
            baseEntry ??= entry;
            artworkKey = itemId;
            HeldStacks++;
            SyncDrones();
        }

        // D12/D19: the Elena-exclusive drone strength. Every stack applies it again with the same values.
        public void ConfigureExclusive(ItemEffectEntry entry)
        {
            if (entry != null) exclusiveEntry = entry;
        }

        // Development panel (F1): turns the exclusive strength on for any character, or off with null.
        public void SetDevelopmentExclusive(ItemEffectEntry entry)
        {
            developmentExclusiveEntry = entry;
        }

        // Magic-1: the held artifacts are being replaced; the stacks are applied again in order.
        public void ClearArtifactConfiguration()
        {
            baseEntry = null;
            exclusiveEntry = null;
            HeldStacks = 0;
            SyncDrones();
        }

        // The artwork looks left; a drone facing right is drawn flipped.
        public bool DroneFacesRight(int index) => index >= 0 && index < drones.Count && drones[index].FacesRight;

        public Vector2 DronePosition(int index) =>
            index >= 0 && index < drones.Count && drones[index].Root != null
                ? drones[index].Root.position
                : (Vector2)transform.position;

        private void Update()
        {
            if (!IsConfigured || Time.timeScale <= 0f) return;
            ResolveReferences();
            MoveDrones(Time.deltaTime, Time.time);
            if (health.IsDead || (actionState != null && !actionState.CanBasicAttack)) return;
            // With no enemy in range a drone stays ready and fires as soon as one comes near.
            for (int index = 0; index < drones.Count; index++)
                if (Time.time >= drones[index].NextFireTime) TryFire(index, Time.time);
        }

        // Fires drone `index` at the nearest enemy in range. Returns the shot, or null when nothing was in range.
        // Also the verifier's entry point outside Play Mode.
        public Projectile TryFire(int index, float now)
        {
            if (!IsConfigured || index < 0 || index >= drones.Count) return null;
            ResolveReferences();
            Projectile prefab = ResolveAttack() != null ? projectileAttack.ProjectilePrefab : null;
            if (prefab == null) return null;

            Drone drone = drones[index];
            if (!drone.Placed) PlaceDrone(drone, index, 0f);
            Vector2 droneOrigin = drone.Root.position;
            Health target = FindTarget(droneOrigin);
            if (target == null) return null;

            Vector2 origin = ShotOrigin(droneOrigin);
            Vector2 offset = (Vector2)target.transform.position - origin;
            Vector2 direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right;
            Projectile shot = Instantiate(prefab, origin, Quaternion.identity);
            shot.name = "Drone Shot";
            shot.transform.localScale = prefab.transform.localScale * (stats.ProjectileSizeMultiplier * ShotScale);
            if (shot.TryGetComponent(out SpriteRenderer shotRenderer) && DroneLaserImpact.Shot != null)
            {
                shotRenderer.sprite = DroneLaserImpact.Shot;
                shotRenderer.color = Color.white;
            }
            shot.PushOutOfWallsBeside(direction, origin);
            // One shot only (no 다중 투사체), but everything the basic shot carries.
            shot.Launch(
                direction * ShotSpeed,
                health,
                stats.CreateDirectDamageContext(gameObject, DamageSourceType.PlayerDrone, DamageRatio),
                stats.PierceCount,
                stats.ProjectileSplitSettings,
                configuredLifetime: ShotLifetime,
                configuredHitEffects: stats.BasicAttackHitEffects,
                configuredBounce: stats.ProjectileBounce,
                configuredHoming: stats.BasicAttackHoming,
                configuredKnockbackScale: KnockbackScale);
            shot.HitEnemiesBehindLaunch(origin);

            drone.NextFireTime = now + FireInterval;
            drone.PulseStartTime = now;
            drone.FacesRight = direction.x > 0f;
            ShotsFired++;
            LastShot = shot;
            return shot;
        }

        // The nearest living enemy within range that no wall hides from the drone.
        public Health FindTarget(Vector2 from)
        {
            float range = Range;
            Health nearest = null;
            float nearestDistance = float.PositiveInfinity;
            int environmentLayer = LayerMask.NameToLayer("Environment");
            int wallMask = environmentLayer >= 0 ? 1 << environmentLayer : 0;
            foreach (Collider2D hit in Physics2D.OverlapCircleAll(from, range, EnemyLayerMask))
            {
                Health candidate = hit.GetComponentInParent<Health>();
                if (candidate == null || candidate == health || candidate.IsDead ||
                    !candidate.gameObject.activeInHierarchy ||
                    candidate.GetComponent<PlayerCombatEvents>() != null ||
                    candidate.GetComponentInParent<ChapelKeeper>() != null)
                {
                    continue;
                }

                Vector2 position = candidate.transform.position;
                float distance = (position - from).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                if (wallMask != 0 && HasWallBetween(from, position, wallMask)) continue;
                nearestDistance = distance;
                nearest = candidate;
            }

            return nearest;
        }

        private static bool HasWallBetween(Vector2 from, Vector2 to, int wallMask)
        {
            foreach (RaycastHit2D hit in Physics2D.LinecastAll(from, to, wallMask))
                if (hit.collider != null && !hit.collider.isTrigger) return true;
            return false;
        }

        // The drone flies over walls; a shot is not started inside one, so behind a wall it leaves the player's body.
        private Vector2 ShotOrigin(Vector2 droneOrigin)
        {
            Vector2 center = BodyCenter();
            int environmentLayer = LayerMask.NameToLayer("Environment");
            if (environmentLayer < 0) return droneOrigin;
            return HasWallBetween(center, droneOrigin, 1 << environmentLayer) ||
                   Physics2D.OverlapPoint(droneOrigin, 1 << environmentLayer) != null
                ? center
                : droneOrigin;
        }

        private Vector2 BodyCenter()
        {
            if (body == null) body = GetComponent<SpriteRenderer>();
            return body != null && body.sprite != null ? (Vector2)body.bounds.center : (Vector2)transform.position;
        }

        private void MoveDrones(float deltaTime, float now)
        {
            orbitAngle = Mathf.Repeat(orbitAngle + OrbitDegreesPerSecond * deltaTime, 360f);
            float moveX = movement != null ? movement.CurrentVelocity.x : 0f;
            for (int index = 0; index < drones.Count; index++)
            {
                Drone drone = drones[index];
                PlaceDrone(drone, index, deltaTime, now);
                UpdateFacing(drone, moveX);
            }
        }

        // An enemy in range is faced, so a standing drone never shoots out of the back of its head. With none, the
        // drone faces the way the player walks; standing still it keeps its last facing.
        private void UpdateFacing(Drone drone, float moveX)
        {
            if (drone.Root == null) return;
            Vector2 position = drone.Root.position;
            Health target = FindTarget(position);
            float towards = target != null ? target.transform.position.x - position.x : moveX;
            if (Mathf.Abs(towards) > MinimumFacingOffset) drone.FacesRight = towards > 0f;
            if (drone.Renderer != null) drone.Renderer.flipX = drone.FacesRight;
        }

        private void PlaceDrone(Drone drone, int index, float deltaTime, float now = 0f)
        {
            if (drone.Root == null) return;
            float angle = (orbitAngle + 360f * index / Mathf.Max(1, drones.Count)) * Mathf.Deg2Rad;
            Vector2 slot = BodyCenter() + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f) * OrbitRadius +
                           Vector2.up * (BobAmplitude * Mathf.Sin(now * 3f + index));
            Vector2 current = drone.Root.position;
            // Snap after a teleport (room change) instead of flying across the map.
            bool snap = !drone.Placed || deltaTime <= 0f || (slot - current).sqrMagnitude > 9f;
            Vector2 next = snap ? slot : Vector2.Lerp(current, slot, 1f - Mathf.Exp(-FollowSharpness * deltaTime));
            drone.Root.position = next;
            drone.Placed = true;

            if (drone.Renderer == null) return;
            // The drone passes behind the player on the far (upper) half of its circle.
            int bodyOrder = body != null ? body.sortingOrder : PlayerMovement.BodySortingOrder;
            if (body != null) drone.Renderer.sortingLayerID = body.sortingLayerID;
            drone.Renderer.sortingOrder = Mathf.Sin(angle) > 0f ? bodyOrder - 1 : bodyOrder + 1;
            // The artwork looks left.
            drone.Renderer.flipX = drone.FacesRight;
            float pulse = Mathf.Clamp01((now - drone.PulseStartTime) / FirePulseSeconds);
            float scale = Mathf.Lerp(FirePulseScale, 1f, pulse);
            drone.Root.localScale = Vector3.one * scale;
        }

        private void SyncDrones()
        {
            ResolveReferences();
            int wanted = DroneCount;
            while (drones.Count > wanted)
            {
                Drone last = drones[^1];
                if (last.Root != null) DestroyObject(last.Root.gameObject);
                drones.RemoveAt(drones.Count - 1);
            }

            float now = Application.isPlaying ? Time.time : 0f;
            while (drones.Count < wanted) drones.Add(CreateDrone(drones.Count));
            // Spread the shots over the interval so the drones do not all fire together.
            for (int index = 0; index < drones.Count; index++)
                drones[index].NextFireTime = Mathf.Max(drones[index].NextFireTime,
                    now + FireInterval * index / Mathf.Max(1, drones.Count));
        }

        private Drone CreateDrone(int index)
        {
            GameObject root = new($"{DroneObjectName} {index + 1}");
            GameObject art = new("Artwork");
            art.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = art.AddComponent<SpriteRenderer>();
            Sprite sprite = string.IsNullOrEmpty(artworkKey) ? null : UserArtwork.Load(artworkKey);
            renderer.sprite = sprite;
            if (sprite != null && sprite.bounds.size.x > 0.0001f)
                art.transform.localScale = Vector3.one * (DroneWorldWidth / sprite.bounds.size.x);
            Drone drone = new() { Root = root.transform, Renderer = renderer };
            PlaceDrone(drone, index, 0f);
            return drone;
        }

        private void SetDronesVisible(bool visible)
        {
            foreach (Drone drone in drones)
                if (drone.Root != null) drone.Root.gameObject.SetActive(visible);
        }

        private void DestroyDrones()
        {
            foreach (Drone drone in drones)
                if (drone.Root != null) DestroyObject(drone.Root.gameObject);
            drones.Clear();
        }

        private static void DestroyObject(GameObject target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private PlayerProjectileAttack ResolveAttack()
        {
            if (projectileAttack == null) projectileAttack = GetComponent<PlayerProjectileAttack>();
            return projectileAttack;
        }

        private void ResolveReferences()
        {
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (health == null) health = GetComponent<Health>();
            if (actionState == null) actionState = GetComponent<PlayerActionState>();
            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (body == null) body = GetComponent<SpriteRenderer>();
            ResolveAttack();
        }
    }
}
