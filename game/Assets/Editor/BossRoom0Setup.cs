using System;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;

namespace TrickalFanGame.Editor
{
    public static class BossRoom0Setup
    {
        [MenuItem("Trickal Fan Game/Rooms/Setup Boss-Room-0 Exclusive Boss Rooms")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Boss-Room-0 setup.");
            var floor3 = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(Week14Room6Setup.BossFloor3TemplatePath);
            var floor2 = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(Week14Room6Setup.BossFloor2TemplatePath);
            var floor2Profile = AssetDatabase.LoadAssetAtPath<RoomProfile>(Week14Room6Setup.BossFloor2ProfilePath);
            var wideTemplate = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(Week14Room3Setup.WideTemplatePath);
            if (floor3 == null || floor2 == null || floor2Profile == null || wideTemplate == null ||
                wideTemplate.Profile == null || wideTemplate.RoomPrefabAsset == null)
                throw new InvalidOperationException("Missing boss room assets or the source Wide room.");

            RoomProfile wide = wideTemplate.Profile;
            Undo.RecordObject(floor2Profile, "Configure floor 2 Wide boss profile");
            floor2Profile.Configure(Week14Room6Setup.BossFloor2ProfileId, wide.InteriorSize,
                wide.MovementBounds, wide.EncounterBounds, wide.CameraOrthographicSize,
                wide.CameraBounds, wide.MinimapSilhouette.ToArray());
            EditorUtility.SetDirty(floor2Profile);
            AssetDatabase.SaveAssetIfDirty(floor2Profile);

            Undo.RecordObject(floor2, "Configure floor 2 Wide boss template");
            floor2.Configure(Week14Room6Setup.BossFloor2TemplateId, floor2Profile, wideTemplate.RoomPrefabAsset,
                new[] { RoomType.Boss }, wideTemplate.DoorSlots.ToArray(), wideTemplate.SpawnPoints.ToArray(),
                2, 2, wideTemplate.SpawnPointRoles.ToArray());
            floor2.ConfigureExclusiveBossRoom(true);
            EditorUtility.SetDirty(floor2);
            AssetDatabase.SaveAssetIfDirty(floor2);

            if (floor3.IsExclusiveBossRoom) return;
            Undo.RecordObject(floor3, "Make floor 3 boss room template exclusive");
            floor3.ConfigureExclusiveBossRoom(true);
            EditorUtility.SetDirty(floor3);
            AssetDatabase.SaveAssetIfDirty(floor3);
        }
    }
}
