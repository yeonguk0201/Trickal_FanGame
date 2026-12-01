using System;
using System.Collections.Generic;
using TrickalFanGame.Enemy;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class NururingMotionVerification
    {
        [MenuItem("Trickal Fan Game/Artwork/Verify Nururing Motion")]
        public static void Verify()
        {
            VerifyPrefab(Week25Enemy9Setup.PrefabPath, hasLunge: true);
            VerifyPrefab(Week25Enemy9Setup.SplitPrefabPath, hasLunge: false);
            Debug.Log("Nururing motion verification passed for the warrior and split prefabs.");
        }

        private static void VerifyPrefab(string path, bool hasLunge)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            HashSet<Sprite> temporaryFrames = new();
            try
            {
                var motion = root.GetComponent<NururingMotion>();
                var artwork = root.GetComponent<FairyKingdomArtworkView>();
                var melee = root.GetComponent<MeleeEnemyAttack>();
                var collider = root.GetComponent<Collider2D>();
                if (motion == null || artwork == null || artwork.Visual == null || collider == null ||
                    (melee != null) != hasLunge || !hasLunge && root.GetComponent<ContactDamage>() == null)
                    throw new InvalidOperationException($"{path}: movement artwork or expected attack driver is missing.");

                artwork.Refresh();
                Sprite idle = artwork.Visual.sprite;
                if (idle == null || idle.name != "nururing")
                    throw new InvalidOperationException($"{path}: fitted idle drawing is missing.");

                Vector3 position = root.transform.localPosition;
                Vector3 scale = root.transform.localScale;
                Bounds bounds = collider.bounds;

                void CheckFrame(string expected, MeleeEnemyAttackState state, float age, float cycle = 0f,
                    float contactAge = float.PositiveInfinity)
                {
                    motion.RenderPose(state, age, cycle, true, contactAge);
                    Sprite actual = artwork.Visual.sprite;
                    if (actual != null && actual != idle) temporaryFrames.Add(actual);
                    if (actual == null || actual.name != expected || actual.rect.size != new Vector2(352f, 288f))
                        throw new InvalidOperationException($"{path}: expected {expected}, got {actual?.name}.");
                }

                for (int i = 0; i < 8; i++)
                    CheckFrame($"Nururing_Wiggle_{i}", MeleeEnemyAttackState.Idle, 0f, i / 8f);

                if (hasLunge)
                {
                    CheckFrame("Nururing_BodySlam_0", MeleeEnemyAttackState.Telegraph, 0f);
                    CheckFrame("Nururing_BodySlam_1", MeleeEnemyAttackState.Telegraph, melee.TelegraphDuration * 0.5f);
                    CheckFrame("Nururing_BodySlam_2", MeleeEnemyAttackState.Telegraph, melee.TelegraphDuration * 0.9f);
                    CheckFrame("Nururing_BodySlam_3", MeleeEnemyAttackState.Active, 0f);
                    CheckFrame("Nururing_BodySlam_4", MeleeEnemyAttackState.Active, melee.ActiveDuration * 0.8f);
                    CheckFrame("Nururing_BodySlam_5", MeleeEnemyAttackState.Recovery, 0f);
                    CheckFrame("Nururing_BodySlam_6", MeleeEnemyAttackState.Recovery, 0.11f);
                    CheckFrame("Nururing_BodySlam_7", MeleeEnemyAttackState.Recovery, 0.20f);
                    motion.RenderPose(MeleeEnemyAttackState.Recovery, 0.3f, 0f, true);
                    if (artwork.Visual.sprite != idle)
                        throw new InvalidOperationException($"{path}: the drawing must settle before recovery ends.");
                }
                else
                {
                    CheckFrame("Nururing_BodySlam_3", MeleeEnemyAttackState.Idle, 0f, contactAge: 0f);
                    CheckFrame("Nururing_BodySlam_4", MeleeEnemyAttackState.Idle, 0f, contactAge: 0.09f);
                    CheckFrame("Nururing_BodySlam_7", MeleeEnemyAttackState.Idle, 0f, contactAge: 0.32f);
                    CheckFrame("Nururing_Wiggle_0", MeleeEnemyAttackState.Idle, 0f, contactAge: 0.4f);
                }

                motion.RenderPose(MeleeEnemyAttackState.Idle, 0f, 0.5f, false);
                if (artwork.Visual.sprite != idle || root.transform.localPosition != position ||
                    root.transform.localScale != scale || collider.bounds != bounds)
                    throw new InvalidOperationException($"{path}: motion must restore idle and preserve physics geometry.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
                foreach (Sprite frame in temporaryFrames)
                    if (frame != null) UnityEngine.Object.DestroyImmediate(frame);
            }
        }
    }
}
