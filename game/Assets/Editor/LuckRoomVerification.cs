using System;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class LuckRoomVerification
    {
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            ChapelVerification.VerifyWithRegressionsBatch();
        }

        private static void Capture(RoomPrefab room, LuckRoomKind kind)
        {
            var content = room.Node.ContentRoot;
            content.SetActive(true);
            var camera = new GameObject("Luck room preview").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = RoomLayout.Height / 2;
            camera.transform.position = content.transform.position + Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var old = RenderTexture.active;
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                System.IO.File.WriteAllBytes($"Logs/Field0-{kind}.png", pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
                content.SetActive(false);
            }
        }

        [MenuItem("Trickal Fan Game/Room/Verify Field-0 Luck Rooms")]
        public static void Verify()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath);
            var assembler = scene.GetRootGameObjects().SelectMany(o =>
                o.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            var player = assembler.Graph.Player;
            var inventory = player.GetComponent<PlayerInventory>();
            foreach (Component c in new Component[] { player.GetComponent<Health>(), player.GetComponent<PlayerStats>(), inventory })
                c.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(c, null);
            Check(LuckRoomKind.Pond, ArtifactUnlocks.CloverId);
            Check(LuckRoomKind.Wasteland, ArtifactUnlocks.FlowerId);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath);
            Debug.Log("Field-0 luck rooms verified.");

            void Check(LuckRoomKind kind, string id)
            {
                for (int seed = 1; seed <= 4096; seed++)
                {
                    if (!assembler.Generator.TryGenerateForSeed(seed, out var graph, out string error))
                        throw new Exception(error);
                    if (graph.FindFloor(1).Nodes.Any(n => n.LuckRoom != LuckRoomKind.None))
                        throw new Exception("Luck room on first floor.");
                    var node = graph.FindFloor(2).Nodes.SingleOrDefault(n => n.LuckRoom == kind);
                    if (node == null) continue;
                    if (node.IsChapel || node.IsGoldiShop || node.Role != GeneratedRoomRole.Secret)
                        throw new Exception("Conflicting special room.");
                    assembler.Progress.ResetProgress();
                    if (!assembler.TryApplyGeneratedGraphForVerification(seed, out error) ||
                        !assembler.TryLoadFloor(2, null, out error)) throw new Exception(error);
                    RewardRoom Reward() => assembler.CurrentFloorRoot.GetComponentsInChildren<RoomPrefab>(true)
                        .Single(r => r.Node.RoomId == node.RoomId).RewardRoom;
                    var reward = Reward();
                    var depth = reward.GetComponentInChildren<RewardAltarDepth>(true);
                    if (reward.FixedArtifact?.ItemId != id || reward.OffersPower || depth == null ||
                        depth.Footprint == null || depth.Footprint.isTrigger || !depth.BlocksFlight ||
                        depth.Footprint.enabled != (kind == LuckRoomKind.Pond) ||
                        depth.transform.Find("Altar").gameObject.activeSelf ||
                        ShaderUtil.ShaderHasError(Resources.Load<Shader>("LuckRooms/Atmosphere")))
                        throw new Exception("Invalid altar or atmosphere: " + id);
                    if (Application.isBatchMode) Capture(reward.GetComponentInParent<RoomPrefab>(true), kind);
                    int before = inventory.GetStackCount(id);
                    reward.SetPlayerPresenceForVerification(true, inventory);
                    if (!reward.TryInteract() || reward.TryInteract() || inventory.GetStackCount(id) != before + 1 ||
                        !assembler.Progress.GetRoomState(node.RoomId).HasClaimedArtifact || depth.BlocksFlight)
                        throw new Exception("Expected exactly one " + id);
                    if (!assembler.TryLoadFloor(1, null, out error) || !assembler.TryLoadFloor(2, null, out error))
                        throw new Exception(error);
                    if (!Reward().HasRewarded || Reward().InteractionMarker.activeSelf)
                        throw new Exception("Reward restored after floor rebuild.");
                    Debug.Log($"Field-0 {kind} F2 seed {seed}");
                    return;
                }
                throw new Exception("No seed for " + kind);
            }
        }
    }
}
