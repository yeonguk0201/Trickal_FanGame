using System;
using TrickalFanGame.Combat;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEngine;

namespace TrickalFanGame.Player
{
    // Magic-1 (user decision 2026-12-02): when the wings vanish (롤렛의 마술도구) while the player hovers over a pit, the
    // player falls in. The player stands still, shrinks away over FallSeconds and the Run ends. The fall ignores
    // invulnerability, shields and 레비의 단도: nothing catches a fall. Walking players never reach a pit, so this is
    // the only way to fall.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class PlayerPitFall : MonoBehaviour
    {
        public const float FallSeconds = 0.7f;
        public const string DeathReason = "HAZARD";
        public const string DeathDisplayName = "구덩이 추락";

        private Health health;
        private Rigidbody2D body;
        private Vector3 startScale;
        private float elapsed;

        public bool IsFalling { get; private set; }
        public float Progress => IsFalling ? Mathf.Clamp01(elapsed / FallSeconds) : 0f;
        public event Action FallStarted;

        // True when the feet (or the body without feet) stand on a pit.
        public static bool IsOverPit(GameObject player)
        {
            if (player == null) return false;
            int pitLayer = RoomPit.Layer;
            if (pitLayer < 0) return false;
            Vector2 point = player.GetComponentInChildren<PlayerFeet>() is PlayerFeet feet
                ? feet.WorldCenter
                : (Vector2)player.transform.position;
            return Physics2D.OverlapPoint(point, 1 << pitLayer) != null;
        }

        // Returns false when already falling or dead.
        public bool TryStartFall()
        {
            if (health == null) health = GetComponent<Health>();
            if (IsFalling || health == null || health.IsDead) return false;
            IsFalling = true;
            elapsed = 0f;
            startScale = transform.localScale;
            body = GetComponent<Rigidbody2D>();
            if (body != null) body.linearVelocity = Vector2.zero;
            if (TryGetComponent(out PlayerActionState actionState)) actionState.SetFallBlocked(true);
            health.SetInvulnerable(true);
            GetComponent<PlayerDeathReason>()?.SetReason(DeathReason);
            FallStarted?.Invoke();
            Debug.Log("[PlayerPitFall] The wings vanished over a pit; the player falls.", this);
            return true;
        }

        private void Update()
        {
            if (!IsFalling) return;
            Advance(Time.deltaTime);
        }

        // Edit Mode checks advance the fall by hand.
        public void Advance(float deltaSeconds)
        {
            if (!IsFalling || deltaSeconds <= 0f) return;
            elapsed += deltaSeconds;
            if (body != null) body.linearVelocity = Vector2.zero;
            float t = Mathf.Clamp01(elapsed / FallSeconds);
            // Eases in, so the player tips over the edge and then drops away.
            transform.localScale = startScale * Mathf.Lerp(1f, 0f, t * t);
            if (t < 1f) return;

            IsFalling = false;
            transform.localScale = Vector3.zero;
            if (health == null || health.IsDead) return;
            health.DrainHealth(health.CurrentHealth,
                new DamageContext(gameObject, DamageSourceType.Environment, 0f, sourceDisplayName: DeathDisplayName));
        }
    }
}
