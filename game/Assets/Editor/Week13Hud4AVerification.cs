using System;
using System.Linq;
using TrickalFanGame.Frontend;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    public static class Week13Hud4AVerification
    {
        [MenuItem("Trickal Fan Game/Week 13/Verify HUD-4A Minimap Foundation")]
        public static void Verify()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            ValidateScene(scene);
            VerifyGeneratedSpatialState(scene);
            VerifyReadability(FindAll<GameMinimapView>(scene).Single());
            Debug.Log("Week 13 HUD-4A verification passed: current room and directional connections match the generated floor graph.");
        }

        public static void SetupAndVerifyBatch()
        {
            string sceneGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath);
            Week13Hud2Setup.Setup();
            Week13Hud3ASetup.Setup();
            Week13Hud3BSetup.Setup();
            Week13Hud3CSetup.Setup();
            Week13Hud4ASetup.Setup();
            int transformCount = CountTransforms(EditorSceneManager.GetActiveScene());
            Week13Hud4ASetup.Setup();
            Assert(transformCount == CountTransforms(EditorSceneManager.GetActiveScene()),
                "HUD-4A setup created duplicate hierarchy objects when run twice.");
            Assert(sceneGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath),
                "HUD-4A setup changed the Game Scene GUID.");
            Verify();
            Week13Flow4Verification.Verify();
            Debug.Log("Week 13 HUD-4A batch verification passed: setup twice, stable Scene GUID and HUD-3C/HUD-7A/Flow-4 regression.");
        }

        public static void ValidateScene(Scene scene)
        {
            GameMinimapView[] views = FindAll<GameMinimapView>(scene);
            Assert(views.Length == 1, "Game Scene requires exactly one GameMinimapView.");
            GameMinimapView view = views[0];
            RunProgress progress = FindAll<RunProgress>(scene).Single();
            Assert(view.Progress == progress, "HUD-4A must reference the Run's actual progress state.");
            Assert(view.MapRoot != null && view.MarkerTemplate != null && view.ConnectionTemplate != null,
                "HUD-4A visual references are missing.");
            Assert(!view.MarkerTemplate.gameObject.activeSelf && !view.ConnectionTemplate.gameObject.activeSelf,
                "HUD-4A requires inactive room and connection templates.");
            Assert(view.MarkerTemplate.RoomFill != null && view.MarkerTemplate.CurrentOutline != null &&
                view.MarkerTemplate.SymbolText != null,
                "HUD-4A room template must have fill, current outline, and non-color current marker visuals.");
            RectTransform panel = view.GetComponent<RectTransform>();
            Assert(panel.sizeDelta == Week27Ux1Setup.MinimapSize && panel.anchoredPosition == Week27Ux1Setup.MinimapPosition,
                "Minimap HUD must occupy the UX-1 top-right region.");
            Assert(Mathf.Approximately(view.RoomSpacing, 48f),
                "HUD-4A room spacing must match its verified directional layout.");
            Assert(!view.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.raycastTarget),
                "HUD-4A graphics must not intercept combat input.");
            Assert(FindAll<MinimapRoomMarkerView>(scene).Length == 1,
                "The saved Game Scene must contain only the inactive minimap room template.");
            Week13Hud3CVerification.ValidateScene(scene);
        }

        private static void VerifyReadability(GameMinimapView view)
        {
            Assert(Data.LocalSettings.DefaultMapTransparency == 4, "Default map transparency must be 4%.");
            foreach (var (role, symbol, ink, fill) in new[]
            {
                (GeneratedRoomRole.Shop, "$", "FBFF00", "364B68"),
                (GeneratedRoomRole.Boss, "B", "FF3333", "181B20"),
                (GeneratedRoomRole.Treasure, "T", "2E62FF", "FFFFFF")
            })
            {
                var marker = Object.Instantiate(view.MarkerTemplate);
                try
                {
                    var node = new GeneratedRoomNode("test", 1, 1, role, null);
                    foreach (bool current in new[] { false, true, false })
                    {
                        marker.Bind(node, null, current);
                        Assert(marker.SymbolText.text == symbol && ColorUtility.ToHtmlStringRGB(marker.SymbolText.color) == ink &&
                               ColorUtility.ToHtmlStringRGB(marker.RoomFill.color) ==
                               (current && symbol == "$" ? "3DABF2" : fill) &&
                               (marker.RoomFill.GetComponent<Outline>()?.enabled == true) == current,
                            $"Incorrect map style for {symbol}, current={current}.");
                    }
                }
                finally { Object.DestroyImmediate(marker.gameObject); }
            }

            foreach (bool current in new[] { false, true })
            {
                var marker = Object.Instantiate(view.MarkerTemplate);
                try
                {
                    marker.Bind(new GeneratedRoomNode("ell", 1, 1, RoomShapes.Origin, GeneratedRoomRole.Intermediate,
                        0, null, RoomShapeKind.EllGiyeok), null, current);
                    int borders = marker.GetComponentsInChildren<Image>(true).Count(image => image.name == "Ell Border");
                    Assert(borders == (current ? 2 : 0), "Only the current L-shaped room may outline its two arms.");
                }
                finally { Object.DestroyImmediate(marker.gameObject); }
            }
        }

        private static void VerifyGeneratedSpatialState(Scene scene)
        {
            FloorGenerator generator = FindAll<FloorGenerator>(scene).Single();
            Assert(generator.TryGenerateForSeed(20260910, out GeneratedFloorGraph graph, out string error),
                "HUD-4A test graph generation failed: " + error);

            GameObject progressObject = new("HUD-4A Verification Progress", typeof(RunProgress));
            GameObject minimapClone = Object.Instantiate(FindAll<GameMinimapView>(scene).Single().gameObject);
            try
            {
                RunProgress progress = progressObject.GetComponent<RunProgress>();
                Assert(progress.TrySetGeneratedGraph(graph, out error),
                    "HUD-4A test progress rejected the generated graph: " + error);
                GeneratedFloor floor = graph.FindFloor(1);
                GeneratedRoomNode current = floor.Nodes.First(node => node.RoomId == floor.StartingRoomId);

                GameMinimapView view = minimapClone.GetComponent<GameMinimapView>();
                view.Configure(progress, view.MapRoot, view.MarkerTemplate, view.ConnectionTemplate, 48f);
                progress.RecordRoomEntry(current.FloorNumber, current.RoomNumber);
                AssertSpatialMatch(view, floor, current);

                GeneratedRoomNode destination = FindRoom(floor, current.DirectionalConnections[0].DestinationRoomId);
                progress.RecordRoomEntry(destination.FloorNumber, destination.RoomNumber);
                AssertSpatialMatch(view, floor, destination);
            }
            finally
            {
                Object.DestroyImmediate(minimapClone);
                Object.DestroyImmediate(progressObject);
            }
        }

        private static void AssertSpatialMatch(GameMinimapView view, GeneratedFloor floor,
            GeneratedRoomNode current)
        {
            foreach (MinimapRoomMarkerView marker in view.VisibleMarkers)
            {
                bool outlined = marker.RoomFill.GetComponent<Outline>()?.enabled == true ||
                    marker.transform.Find("Ell Border") != null;
                Assert(outlined == marker.IsCurrent, "Only the current room may have a border.");
            }
            if (view.VisibleMarkers.Count(marker => marker.HasVisited) == 1)
            {
                var expected = view.VisibleMarkers.Where(marker => !marker.HasVisited)
                    .Select(marker => ColorUtility.ToHtmlStringRGB(marker.RoomFill.color)).OrderBy(color => color);
                var actual = view.VisibleConnections.Select(line => ColorUtility.ToHtmlStringRGB(line.color))
                    .OrderBy(color => color);
                Assert(actual.SequenceEqual(expected), "Unexplored passages must match their room fills.");
            }
            else
                Assert(view.VisibleConnections.Count(line => ColorUtility.ToHtmlStringRGB(line.color) == "D1E3FF") == 1,
                    "Only the passage between the two entered rooms should be bright.");
            Assert(view.CurrentRoomId == current.RoomId,
                "HUD-4A current room does not match RunProgress.");
            // Special-3 hidden passages stay off the map until opened.
            GeneratedRoomConnection[] knownConnections =
                current.DirectionalConnections.Where(connection => !connection.IsSecret).ToArray();
            Assert(view.VisibleMarkers.Count >= knownConnections.Length + 1 &&
                view.VisibleConnectionCount >= knownConnections.Length,
                "HUD-4A must retain the explored graph and include every direct connection of the current room.");
            MinimapRoomMarkerView currentMarker = view.VisibleMarkers.Single(marker => marker.IsCurrent);
            // Boss and treasure symbols retain their custom backgrounds on entry.
            Color currentFill = currentMarker.ShapeFills.Count > 0
                ? currentMarker.ShapeFills[0].color
                : currentMarker.RoomFill.color;
            Assert(currentMarker.RoomId == current.RoomId && currentFill ==
                MinimapRoomMarkerView.FillColor(currentMarker.SymbolText.text, true, currentMarker.IsCleared, true) &&
                !currentMarker.CurrentOutline.gameObject.activeSelf && currentMarker.SymbolText.text != "P",
                $"HUD-4A must use the current room palette. " +
                $"Room={currentMarker.RoomId}, Position={currentMarker.GetComponent<RectTransform>().anchoredPosition}, " +
                $"Outline={currentMarker.CurrentOutline.gameObject.activeSelf}, Symbol='{currentMarker.SymbolText.text}'.");

            foreach (GeneratedRoomConnection connection in knownConnections)
            {
                GeneratedRoomNode destination = FindRoom(floor, connection.DestinationRoomId);
                MinimapRoomMarkerView marker = view.VisibleMarkers.Single(candidate => candidate.RoomId == destination.RoomId);
                // Ell-1: a multi-cell room's marker sits at the middle of its 2x2 block, half a cell past its anchor.
                Vector2 Center(GeneratedRoomNode node) => new Vector2(node.GridPosition.X, node.GridPosition.Y) +
                                                          (node.IsMultiCell ? new Vector2(0.5f, 0.5f) : Vector2.zero);
                Vector2 expectedDelta = (Center(destination) - Center(current)) * view.EffectiveSpacing;
                Vector2 actualDelta = marker.GetComponent<RectTransform>().anchoredPosition -
                                      currentMarker.GetComponent<RectTransform>().anchoredPosition;
                Assert(!marker.IsCurrent && (actualDelta - expectedDelta).sqrMagnitude < 0.0001f &&
                    !marker.CurrentOutline.gameObject.activeSelf,
                    $"HUD-4A room {destination.RoomId} does not match generated grid position {destination.GridPosition}.");
            }
        }

        private static GeneratedRoomNode FindRoom(GeneratedFloor floor, string roomId) =>
            floor.Nodes.First(node => node.RoomId == roomId);

        private static T[] FindAll<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static int CountTransforms(Scene scene) => scene.GetRootGameObjects()
            .Sum(root => root.GetComponentsInChildren<Transform>(true).Length);

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
