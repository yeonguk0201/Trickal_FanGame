using System;
using TrickalFanGame.Chapel;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Room
{
    public enum LuckRoomKind { None, Wasteland, Pond }

    public sealed class LuckRoomDecor : MonoBehaviour
    {
        private RoomPrefab room;
        private Material map, air;
        private Texture2D wallMask;
        private Vector4 openings = Vector4.one * -1;

        public static string Title(LuckRoomKind kind) =>
            kind == LuckRoomKind.Pond ? "행운의 연못" : "황무지";

        public static bool TryBuild(RoomPrefab room, LuckRoomKind kind, ItemDefinition[] pool, out string error)
        {
            bool pond = kind == LuckRoomKind.Pond;
            string key = pond ? ArtifactUnlocks.CloverId : ArtifactUnlocks.FlowerId;
            string path = "LuckRooms/" + (pond ? "Pond" : "Waste");
            ItemDefinition item = Array.Find(pool, x => x != null && x.ItemId == key);
            Sprite icon = UserArtwork.Load(key);
            Sprite closed = Resources.Load<Sprite>(path);
            Sprite open = Resources.Load<Sprite>(path + "Open");
            Shader shader = Resources.Load<Shader>("LuckRooms/Atmosphere");
            RewardRoom reward = room.RewardRoom;
            RewardAltarDepth depth = reward != null ? reward.GetComponentInChildren<RewardAltarDepth>(true) : null;
            SpriteRenderer altar = depth != null ? depth.transform.Find("Altar")?.GetComponent<SpriteRenderer>() : null;
            SpriteRenderer gift = reward != null ? reward.InteractionMarker?.GetComponent<SpriteRenderer>() : null;
            Transform content = room.Node.ContentRoot.transform;
            if (item == null || !item.IsValid || !icon || !closed || !open || !shader ||
                !altar || !gift || !depth.Footprint || !ShopRoomDecor.FitsRoom(content))
            {
                error = $"Missing {key} definition, art, room layout or altar in {room.name}.";
                return false;
            }

            ShopRoomDecor.HideVillageArt(content);
            ShopRoomDecor.FitSideDoors(room, 0.7f);
            if (!ChapelRoomDecor.TryMoveSideDoorGaps(content))
            {
                error = $"Missing secret room boundaries in {room.name}.";
                return false;
            }
            var decor = new GameObject(Title(kind)).AddComponent<LuckRoomDecor>();
            decor.transform.SetParent(content, false);
            decor.room = room;
            // Only these secret rooms need extra clearance along the painted side walls.
            Transform boundaries = content.Find(ChapelRoomDecor.SideBoundaryRootName);
            foreach (string part in new[] { "Left Upper", "Left Lower", "Right Upper", "Right Lower" })
            {
                Transform wall = boundaries.Find(part);
                Vector3 position = wall.localPosition;
                position.x = Mathf.MoveTowards(position.x, 0, .2f);
                wall.localPosition = position;
            }
            // Source rows 690..849, RGBA = closed/open wasteland, closed/open pond.
            // A 2D mask preserves the gaps between branches and individual leaf tips.
            decor.wallMask = new Texture2D(1670, 160, TextureFormat.RGBA32, false, true)
                { wrapMode = TextureWrapMode.Clamp };
            decor.wallMask.LoadRawTextureData(Resources.Load<TextAsset>("LuckRooms/WallMask").bytes);
            decor.wallMask.Apply(false, true);
            decor.map = Draw("Map", ShopRoomDecor.MapSortingOrder, 0);
            decor.air = Draw("Atmosphere", ShopRoomDecor.ForegroundSortingOrder + 1, 1);
            decor.LateUpdate();

            // The original pond painting includes the island. The flower floats over bare ground.
            altar.gameObject.SetActive(false);
            depth.Footprint.enabled = pond;
            if (pond && depth.Footprint is CapsuleCollider2D island)
            {
                island.size = new Vector2(2.14f, .82f);
                island.offset = new Vector2(-.05f, .22f);
            }
            depth.transform.Find("Altar Top").localPosition = new Vector3(0, pond ? .80f : .55f, 0);
            gift.sprite = icon;
            gift.transform.localScale = Vector3.one * (0.82f / Mathf.Max(icon.bounds.size.x, icon.bounds.size.y));
            gift.GetComponent<RewardGiftFloat>().Configure(pond ? 1.38f : 1.07f);
            reward.SetFixedArtifact(item);
            error = null;
            return true;

            Material Draw(string label, int order, float overlay)
            {
                var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(decor.transform, false);
                renderer.transform.localScale = new Vector3(RoomLayout.Width / closed.bounds.size.x,
                    RoomLayout.Height / closed.bounds.size.y, 1);
                renderer.sprite = closed;
                renderer.sortingOrder = order;
                var material = new Material(shader);
                material.SetTexture("_OpenMap", open.texture);
                material.SetTexture("_WallMask", decor.wallMask);
                material.SetFloat("_Pond", pond ? 1 : 0);
                material.SetFloat("_Air", overlay);
                renderer.sharedMaterial = material;
                return material;
            }
        }

        private void LateUpdate()
        {
            Vector4 next = Vector4.zero;
            foreach (RoomDoorSlot slot in room.DoorSlots)
                next[(int)slot.Direction] = slot.IsConnected ? 1 : 0;
            if (openings == next) return;
            openings = next;
            map.SetVector("_Doors", next);
            air.SetVector("_Doors", next);
        }

        private void OnDestroy()
        {
            Release(wallMask);
            Release(map);
            Release(air);
        }

        private static void Release(UnityEngine.Object material)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }
}
