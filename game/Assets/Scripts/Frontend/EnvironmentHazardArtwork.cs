using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Presentation only. Integer source rectangles handle the non-divisible generated sheets without
    // resampling their pixels. A shared PPU and ground baseline prevent per-frame size/baseline pumping.
    public static class EnvironmentHazardArtwork
    {
        public const string Tree = "tree-burning-sheet";
        public const string Fire = "fire-trap-sheet";
        public const string FireMedium = "fire-hit-1-medium-sheet";
        public const string FireLow = "fire-hit-2-low-sheet";
        public const string FireExtinguish = "fire-hit-3-extinguish-sheet";
        public const float ExtinguishSeconds = 0.8f;
        public const string Gas = "poison-gas-sheet";
        public const string Spikes = "spikes-retracted";
        // Spike-Timing: the 주기 가시 warning drawing (one frame), optional until the artwork is added.
        public const string SpikesWarning = "spikes-warning";
        public const string Mushroom = "mushroom-hit-preburst";
        // Trap-2 진흙케이크: four burst frames in equal cells grounded on the cake's drawn bottom. The last frame is
        // the puddle and holds until the trap fades it.
        public const string MudCakeBurst = "mud-cake-burst-sheet";
        public const int MudCakeBurstFrames = 4;
        public const float MudCakeBurstFrameSeconds = 0.08f;
        public const string ResourceRoot = "EnvironmentHazards/";
        [Serializable] private struct Frame { public int x, y, width, height; }
        [Serializable] private sealed class Sheet
        {
            public int width, height, frameWidth;
            public Frame[] frames;
            [NonSerialized] public Texture2D texture;
        }
        private static readonly Dictionary<string, Sheet> Sheets = new();
        private static readonly Dictionary<string, Sprite> Sprites = new();
        // Optional sheets (the spike warning) that are not in Resources, so they are not loaded every frame.
        private static readonly HashSet<string> Missing = new();
        private static readonly Dictionary<string, (ResourceRequest manifest, ResourceRequest texture)> Pending = new();

        public static int FrameAt(string id, float elapsed) =>
            id == Spikes || id == SpikesWarning || id == Mushroom ? 0 :
            id == MudCakeBurst ? Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, elapsed) / MudCakeBurstFrameSeconds), 0,
                MudCakeBurstFrames - 1) :
            id == FireExtinguish ? Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, elapsed) * 10f), 0, 7) :
            Mathf.FloorToInt(Mathf.Repeat(Mathf.Max(0f, elapsed) * (id == Gas ? 6f : 10f), 8f));

        public static string FireStage(int hits) => hits <= 0 ? Fire : hits == 1 ? FireMedium : FireLow;

        // The sheets a trap of this kind can show. A burning tree only happens next to fire, so fire brings it.
        public static string[] SheetsFor(TrickalFanGame.Room.RoomTrapKind kind) => kind switch
        {
            TrickalFanGame.Room.RoomTrapKind.PeriodicSpikes => new[] { Spikes, SpikesWarning },
            TrickalFanGame.Room.RoomTrapKind.Fire => new[] { Fire, FireMedium, FireLow, FireExtinguish, Tree },
            TrickalFanGame.Room.RoomTrapKind.PoisonMushroom => new[] { Mushroom, Gas },
            TrickalFanGame.Room.RoomTrapKind.MudCake => new[] { MudCakeBurst },
            _ => Array.Empty<string>(),
        };

        // Starts loading the sheets in the background when a floor is built, so the first time a hazard shows does
        // not stall that frame on a large uncompressed texture. Fit still loads synchronously if it gets there first.
        public static void Preload(IEnumerable<string> ids)
        {
            if (!Application.isPlaying || ids == null) return;
            foreach (string id in ids)
            {
                if (string.IsNullOrEmpty(id) || Missing.Contains(id) || Sheets.ContainsKey(id) ||
                    Pending.ContainsKey(id))
                    continue;
                ResourceRequest manifest = Resources.LoadAsync<TextAsset>(ResourceRoot + id);
                ResourceRequest texture = Resources.LoadAsync<Texture2D>(ResourceRoot + id);
                Pending.Add(id, (manifest, texture));
                manifest.completed += _ => FinishPreload(id);
                texture.completed += _ => FinishPreload(id);
            }
        }

        public static bool IsLoaded(string id) => Sheets.ContainsKey(id);
        public static bool IsPreloading(string id) => Pending.ContainsKey(id);

        private static void FinishPreload(string id)
        {
            if (!Pending.TryGetValue(id, out (ResourceRequest manifest, ResourceRequest texture) request) ||
                !request.manifest.isDone || !request.texture.isDone)
                return;
            Pending.Remove(id);
            if (Sheets.ContainsKey(id) || Missing.Contains(id)) return;
            TryAddSheet(id, request.manifest.asset as TextAsset, request.texture.asset as Texture2D, out _);
        }

        private static bool TryAddSheet(string id, TextAsset manifest, Texture2D texture, out Sheet sheet)
        {
            if (manifest == null || texture == null)
            {
                Missing.Add(id);
                sheet = null;
                return false;
            }
            sheet = JsonUtility.FromJson<Sheet>(manifest.text);
            int count = id == Spikes || id == SpikesWarning || id == Mushroom ? 1 : id == MudCakeBurst ? MudCakeBurstFrames : 8;
            if (sheet == null || sheet.frames?.Length != count || sheet.frameWidth <= 0 ||
                sheet.width != texture.width || sheet.height != texture.height)
                throw new InvalidOperationException("Invalid environment hazard sheet: " + id);
            foreach (Frame frame in sheet.frames)
                if (frame.x < 0 || frame.y < 0 || frame.width <= 0 || frame.height <= 0 ||
                    frame.x + frame.width > sheet.width || frame.y + frame.height > sheet.height)
                    throw new InvalidOperationException("Invalid environment hazard frame: " + id);
            sheet.texture = texture;
            Sheets.Add(id, sheet);
            return true;
        }

        public static Sprite Fit(string id, float elapsed, float width)
        {
            if (Missing.Contains(id)) return null;
            // A Resources.Load of an asset that is still loading in the background finishes that load here.
            if (!Sheets.TryGetValue(id, out Sheet sheet) &&
                !TryAddSheet(id, Resources.Load<TextAsset>(ResourceRoot + id),
                    Resources.Load<Texture2D>(ResourceRoot + id), out sheet))
                return null;
            int index = FrameAt(id, elapsed);
            width = Mathf.Max(0.01f, width);
            string key = id + ":" + index + ":" + width.ToString("R", CultureInfo.InvariantCulture);
            if (Sprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Frame selected = sheet.frames[index];
            float ppu = sheet.frameWidth / width;
            string reference = id switch
            {
                Tree => "obstacle-tree", Fire or FireMedium or FireLow or FireExtinguish => "trap-fire",
                Spikes or SpikesWarning => "trap-periodic-spikes",
                Mushroom => "trap-poison-mushroom", MudCakeBurst => "trap-mud-cake", _ => null,
            };
            Sprite intact = reference != null ? FairyKingdomArtwork.Fit(reference, width) : null;
            float pivotY = intact != null ? -intact.bounds.min.y * ppu / selected.height : 0.5f;
            Sprite sprite = Sprite.Create(sheet.texture,
                new Rect(selected.x, selected.y, selected.width, selected.height),
                new Vector2(0.5f, pivotY), ppu, 0, SpriteMeshType.FullRect);
            sprite.name = id + "-" + index;
            Sprites[key] = sprite;
            return sprite;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearCache()
        {
            Missing.Clear();
            Pending.Clear();
            foreach (Sprite sprite in Sprites.Values)
                if (sprite != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(sprite);
                    else UnityEngine.Object.DestroyImmediate(sprite);
                }
            Sprites.Clear();
            Sheets.Clear();
        }
    }
}
