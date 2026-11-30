using System;
using TrickalFanGame.Room;
using UnityEditor;

namespace TrickalFanGame.Editor
{
    // Boss-Room-0 (2026-11-30): 크레용사용 (the floor 3 boss) always fights in its large boss room. The shared
    // basic-standard room also allows boss rooms and drew as often as the large one (and won whenever the large room
    // overlapped a room placed before it); marking boss-floor-3-large exclusive makes the selector place that boss
    // room first, on its own template. Floors 1 and 2 keep drawing as before. Re-running changes nothing once set.
    public static class BossRoom0Setup
    {
        public static readonly string[] ExclusiveBossTemplatePaths = { Week14Room6Setup.BossFloor3TemplatePath };

        [MenuItem("Trickal Fan Game/Rooms/Setup Boss-Room-0 Large Crayon Boss Room")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Boss-Room-0 setup.");
            foreach (string path in ExclusiveBossTemplatePaths)
            {
                var template = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(path);
                if (template == null) throw new InvalidOperationException("Missing boss room template " + path);
                if (template.IsExclusiveBossRoom) continue;
                Undo.RecordObject(template, "Make boss room template exclusive");
                template.ConfigureExclusiveBossRoom(true);
                EditorUtility.SetDirty(template);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
