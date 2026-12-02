using System;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Charge-0 (doc 33 §3.2): sets each room size profile's 권능 charge for a combat room clear. Only the large profile
    // charges 2; the others keep 1. A new room shape gets its value here. Re-running changes nothing once set.
    public static class Charge0PowerChargeSetup
    {
        public const string ProfileFolder = "Assets/Rooms/Profiles";
        public const string LargeProfileId = "large";
        public const int LargeClearCharge = 2;

        public static readonly string[] SizeProfileIds = { "small", "basic", "wide", "tall", LargeProfileId };

        public static int ExpectedClearCharge(string profileId) =>
            profileId == LargeProfileId ? LargeClearCharge : RoomProfile.DefaultPowerClearCharge;

        [MenuItem("Trickal Fan Game/Power/Setup Charge-0 Room Clear Charge")]
        public static void Setup()
        {
            foreach (string profileId in SizeProfileIds)
            {
                string path = $"{ProfileFolder}/{profileId}.asset";
                RoomProfile profile = AssetDatabase.LoadAssetAtPath<RoomProfile>(path);
                if (profile == null) throw new InvalidOperationException($"Charge-0 setup: {path} is missing.");
                int expected = ExpectedClearCharge(profileId);
                if (profile.PowerClearCharge == expected) continue;
                Undo.RecordObject(profile, "Charge-0 room clear charge");
                profile.ConfigurePowerClearCharge(expected);
                EditorUtility.SetDirty(profile);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Charge-0 setup finished: the large room profile charges 2, the other sizes 1.");
        }
    }
}
