using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Buff-0: the timing of the HUD status row, apart from the UI so it can be verified frame by frame.
    // Values are the ones confirmed in docs/ui-mockups/status-effects-v1 (2026-12-05): 70 px icons, six per row
    // 13 px apart, new rows stack upward; a dark sweep covers the elapsed time; the last 3 seconds blink faster and
    // faster; an ended effect fades out.
    public sealed class StatusEffectRowModel
    {
        public const float IconSize = 70f;
        public const float Gap = 13f;
        public const int PerRow = 6;
        public const float TileOpacity = 0.82f;
        public const float AppearSeconds = 0.15f;
        public const float FadeOutSeconds = 0.25f;
        public const float BlinkStartSeconds = 3f;
        public const float BlinkHzStart = 2f;
        public const float BlinkHzEnd = 6f;
        public const float BlinkMinimumOpacity = 0.2f;
        public const float PopSeconds = 0.18f;
        public const float PopScale = 0.15f;
        // A remaining time that rises by more than this is a renewal, not frame jitter.
        public const float RenewTolerance = 0.05f;

        public sealed class Tile
        {
            public string Key;
            public StatusEffectState State;
            public float TotalSeconds;
            public float Age;
            public float PopAge = -1f;
            public float EndAge = -1f;
            public float BlinkPhase;

            public bool IsEnding => EndAge >= 0f;
            public bool Timed => State.Timed;
            // 0 → 1 as the time runs out; room effects stay 0.
            public float Elapsed01 => Timed && TotalSeconds > 0f
                ? Mathf.Clamp01(1f - State.RemainingSeconds / TotalSeconds)
                : 0f;
            public float Opacity { get; internal set; }
            public float Scale { get; internal set; }
        }

        private readonly List<Tile> tiles = new();
        public IReadOnlyList<Tile> Tiles => tiles;

        // The tile's centre, measured from the row's bottom-left corner. Index 6 starts the row above.
        public static Vector2 SlotCenter(int index)
        {
            int column = index % PerRow, row = index / PerRow;
            return new Vector2(column * (IconSize + Gap) + IconSize * 0.5f, row * (IconSize + Gap) + IconSize * 0.5f);
        }

        public static Vector2 RowSize => new(PerRow * IconSize + (PerRow - 1) * Gap, IconSize);

        // states: what the player has now. deltaSeconds: game time (0 while paused freezes every animation).
        public void Step(IReadOnlyList<StatusEffectState> states, float deltaSeconds)
        {
            float dt = Mathf.Max(0f, deltaSeconds);
            foreach (Tile tile in tiles) tile.Age += dt;
            foreach (Tile tile in tiles)
            {
                if (tile.PopAge >= 0f) tile.PopAge += dt;
                if (tile.IsEnding) tile.EndAge += dt;
            }

            foreach (StatusEffectState state in states)
            {
                Tile tile = Find(state.Key);
                if (tile == null)
                {
                    tiles.Add(new Tile { Key = state.Key, State = state, TotalSeconds = state.RemainingSeconds });
                    continue;
                }

                bool renewed = state.Timed && state.RemainingSeconds > tile.State.RemainingSeconds + RenewTolerance;
                if (renewed || state.RemainingSeconds > tile.TotalSeconds) tile.TotalSeconds = state.RemainingSeconds;
                if (renewed || state.Stacks > tile.State.Stacks) tile.PopAge = 0f;
                tile.State = state;
            }

            foreach (Tile tile in tiles)
                if (!tile.IsEnding && !Contains(states, tile.Key)) tile.EndAge = 0f;
            tiles.RemoveAll(tile => tile.IsEnding && tile.EndAge >= FadeOutSeconds);

            foreach (Tile tile in tiles) UpdateLook(tile, dt);
        }

        private static void UpdateLook(Tile tile, float dt)
        {
            float opacity = 1f, scale = 1f;
            if (tile.Age < AppearSeconds)
            {
                float t = tile.Age / AppearSeconds;
                opacity *= t;
                scale *= 0.8f + 0.2f * t;
            }

            float remaining = tile.State.RemainingSeconds;
            if (tile.Timed && !tile.IsEnding && remaining <= BlinkStartSeconds)
            {
                float k = 1f - remaining / BlinkStartSeconds;
                tile.BlinkPhase += dt * Mathf.Lerp(BlinkHzStart, BlinkHzEnd, k);
                float wave = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * tile.BlinkPhase);
                opacity *= BlinkMinimumOpacity + (1f - BlinkMinimumOpacity) * wave;
            }
            else tile.BlinkPhase = 0f;

            if (tile.PopAge >= 0f && tile.PopAge < PopSeconds) scale *= 1f + PopScale * (1f - tile.PopAge / PopSeconds);
            if (tile.IsEnding)
            {
                float t = Mathf.Clamp01(tile.EndAge / FadeOutSeconds);
                opacity *= 1f - t;
                scale *= 1f - 0.1f * t;
            }

            tile.Opacity = TileOpacity * opacity;
            tile.Scale = scale;
        }

        private Tile Find(string key)
        {
            foreach (Tile tile in tiles)
                if (!tile.IsEnding && tile.Key == key) return tile;
            return null;
        }

        private static bool Contains(IReadOnlyList<StatusEffectState> states, string key)
        {
            foreach (StatusEffectState state in states)
                if (state.Key == key) return true;
            return false;
        }
    }
}
