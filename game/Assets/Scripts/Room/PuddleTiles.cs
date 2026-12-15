using System.Collections.Generic;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // One mask per quadrant. Bit 0 joins horizontally, bit 1 vertically, bit 2 describes the far corner.
    // Isolated cells use the original E silhouette. Diagonal neighbours alone never make a bridge.
    public sealed class PuddleTiles
    {
        public const float Diameter = 0.84f;
        private const int Quarter = 62;
        private const int Pitch = Quarter + 4; // Two pixels of filtering margin on every side.
        private const int Columns = 16;
        private const int Single = 8;
        private static readonly Sprite[,] Sprites = new Sprite[Single + 1, Columns];
        private static Texture2D sheet;
        private readonly int[] masks = new int[4];

        public static void Connect(RoomTrap[] traps)
        {
            // Both integer and half-integer room grids occur. Work in half cells to keep them distinct.
            Dictionary<Vector2Int, RoomTrap> cells = new();
            foreach (RoomTrap trap in traps)
            {
                if (trap.Kind != RoomTrapKind.DamagePuddle) continue;
                Vector2Int key = Vector2Int.RoundToInt((Vector2)trap.transform.position * 2f);
                cells[key] = trap;
            }
            if (cells.Count == 0) return;

            HashSet<Vector2Int> visited = new();
            Queue<Vector2Int> queue = new();
            foreach (Vector2Int start in cells.Keys)
            {
                if (!visited.Add(start)) continue;
                Dictionary<Health, float> times = new();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    Vector2Int pos = queue.Dequeue();
                    RoomTrap trap = cells[pos];
                    PuddleTiles tile = new();
                    bool single = true;
                    for (int n = 0; n < 4; n++)
                    {
                        Vector2Int dx = (n & 1) == 0 ? Vector2Int.left * 2 : Vector2Int.right * 2;
                        Vector2Int dy = (n & 2) == 0 ? Vector2Int.up * 2 : Vector2Int.down * 2;
                        int mask = (cells.ContainsKey(pos + dx) ? 1 : 0) |
                                   (cells.ContainsKey(pos + dy) ? 2 : 0) |
                                   (cells.ContainsKey(pos + dx + dy) ? 4 : 0);
                        tile.masks[n] = mask;
                        if ((mask & 3) != 0) single = false;
                        if ((mask & 1) != 0 && visited.Add(pos + dx)) queue.Enqueue(pos + dx);
                        if ((mask & 2) != 0 && visited.Add(pos + dy)) queue.Enqueue(pos + dy);
                    }

                    trap.JoinPuddle(tile, times);
                    tile.Draw(trap, pos, single);
                }
            }
        }

        // The point on the vertical feet segment nearest the horizontal axis is sufficient:
        // every cross section extends inward to that axis. Fill a four-way junction only if all four cells exist.
        public bool Contains(Vector2 offset, float feetRadius)
        {
            float y = Mathf.Clamp(0f, offset.y - feetRadius, offset.y);
            float x = Mathf.Abs(offset.x);
            if (x > 0.5f || Mathf.Abs(y) > 0.5f) return false;
            int mask = masks[(offset.x < 0f ? 0 : 1) + (y < 0f ? 2 : 0)];
            const float radius = Diameter * 0.5f;
            return mask == 7 || ((mask & 1) != 0 && Mathf.Abs(y) <= radius) ||
                   ((mask & 2) != 0 && x <= radius) || x * x + y * y <= radius * radius;
        }

        private void Draw(RoomTrap trap, Vector2Int pos, bool single)
        {
            if (sheet == null) sheet = Resources.Load<Texture2D>("EnvironmentHazards/puddle-quarters");
            if (sheet == null || sheet.width != Columns * Pitch || sheet.height != (Single + 1) * Pitch)
                throw new System.InvalidOperationException("Missing or resized puddle quarter sheet.");

            // A 2x2 repeat keeps bubbles and rim highlights continuous across neighbouring cells.
            int variant = (pos.x & 2) * 2 + (pos.y & 2) * 4;
            SpriteRenderer source = trap.Visual;
            for (int n = 0; n < 4; n++)
            {
                int row = single ? Single : masks[n];
                int col = variant + n;
                if (Sprites[row, col] == null)
                {
                    Rect rect = new(col * Pitch + 2, sheet.height - (row + 1) * Pitch + 2, Quarter, Quarter);
                    Sprites[row, col] = Sprite.Create(sheet, rect, Vector2.one * 0.5f, Quarter * 2, 0,
                        SpriteMeshType.FullRect, Vector4.zero, false);
                }

                string name = $"Puddle Quarter {n}";
                Transform child = trap.transform.Find(name);
                if (child == null)
                {
                    child = new GameObject(name, typeof(SpriteRenderer)).transform;
                    child.SetParent(trap.transform, false);
                    child.localPosition = new Vector3((n & 1) == 0 ? -0.25f : 0.25f, (n & 2) == 0 ? 0.25f : -0.25f);
                }
                SpriteRenderer renderer = child.GetComponent<SpriteRenderer>();
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder;
                renderer.sharedMaterial = source.sharedMaterial;
                renderer.sprite = Sprites[row, col];
            }
            source.enabled = false;
        }
    }
}
