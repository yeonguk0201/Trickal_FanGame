using System.Collections.Generic;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Item
{
    internal sealed class PlayerPowerPresentation
    {
        // 급발진's last seconds blink the player scarlet so its end can be seen coming.
        private const float OverdriveWarningSeconds = 2f;
        private static readonly Color Red = new(1f, .39f, .31f);

        private readonly GameObject owner;
        private readonly SpriteRenderer body;
        private BlanketWarmthEffect blanket;
        private OverdriveEffect overdrive;
        private PoppinStarEffect meteor;
        private Vector3 previousPosition;
        private Color originalColor, lastTint;
        private bool tintApplied, hasPosition;

        public PlayerPowerPresentation(GameObject owner)
        {
            this.owner = owner;
            body = owner.GetComponentInChildren<SpriteRenderer>();
        }

        public void BeginBlanket()
        {
            if (body == null) return;
            if (blanket == null) blanket = BlanketWarmthEffect.Begin(owner, body);
            else blanket.Restart();
        }

        public void BeginOverdrive()
        {
            if (body == null) return;
            if (overdrive != null) CombatEffectArtwork.Release(overdrive.gameObject);
            overdrive = OverdriveEffect.Begin(owner, body);
        }

        public void BeginMeteor(Vector3 landing, Rect room)
        {
            CancelMeteor();
            meteor = PoppinStarEffect.Begin(owner, landing, room);
            meteor.RenderFall(0f);
        }

        public void RenderMeteorFall(float time)
        {
            if (meteor != null) meteor.RenderFall(time);
        }

        // The landing plays on by itself; a later cancel no longer cuts it short.
        public void MeteorImpact(IEnumerable<Vector3> targets)
        {
            if (meteor != null) meteor.Impact(targets);
            meteor = null;
        }

        public void CancelMeteor()
        {
            if (meteor != null) meteor.Cancel();
            meteor = null;
        }

        public void Update(float overdriveRemaining, float blanketRemaining)
        {
            if (body == null) return;

            Vector3 position = body.transform.position;
            Vector3 movement = hasPosition ? position - previousPosition : Vector3.zero;
            previousPosition = position;
            hasPosition = true;
            // A teleport (room change) is not movement and leaves no afterimage trail across the map.
            if (movement.sqrMagnitude > 4f) movement = Vector3.zero;
            UpdateOverdrive(overdriveRemaining, movement);
            UpdateBlanket(blanketRemaining);
        }

        private void UpdateOverdrive(float remaining, Vector3 movement)
        {
            if (remaining <= 0f)
            {
                RestoreTint();
                if (overdrive != null) CombatEffectArtwork.Release(overdrive.gameObject);
                overdrive = null;
                return;
            }

            if (overdrive == null) overdrive = OverdriveEffect.Begin(owner, body);
            if (overdrive != null) overdrive.Render(remaining, movement);

            if (remaining > OverdriveWarningSeconds)
            {
                RestoreTint();
                return;
            }
            Color current = body.color;
            if (!tintApplied || !SameRgb(current, lastTint))
                originalColor = current;
            float strength = Mathf.FloorToInt((OverdriveWarningSeconds - remaining) * 4f) % 2 == 0 ? .71f : 0f;
            lastTint = Color.Lerp(originalColor, originalColor * Red, strength);
            lastTint.a = current.a;
            body.color = lastTint;
            tintApplied = true;
        }

        private void UpdateBlanket(float remaining)
        {
            if (blanket == null) return;
            if (remaining <= 0f)
            {
                CombatEffectArtwork.Release(blanket.gameObject);
                blanket = null;
                return;
            }
            blanket.Render(remaining);
        }

        private void RestoreTint()
        {
            if (body != null && tintApplied && SameRgb(body.color, lastTint))
                body.color = new Color(originalColor.r, originalColor.g, originalColor.b, body.color.a);
            tintApplied = false;
        }

        private static bool SameRgb(Color a, Color b) => Mathf.Approximately(a.r, b.r) &&
            Mathf.Approximately(a.g, b.g) && Mathf.Approximately(a.b, b.b);

        public void Dispose()
        {
            RestoreTint();
            if (overdrive != null) CombatEffectArtwork.Release(overdrive.gameObject);
            if (blanket != null) CombatEffectArtwork.Release(blanket.gameObject);
            overdrive = null;
            blanket = null;
            CancelMeteor();
        }
    }
}
