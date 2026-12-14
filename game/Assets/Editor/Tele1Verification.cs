using System;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Tele-1 (docs/plans/active/42): the champion death volley shows one path line per direction during its warning,
    // and fires readable orbs (own sprite, glow, trail) at the unchanged speed, damage and warning time.
    public static class Tele1Verification
    {
        [MenuItem("Trickal Fan Game/Menu/Verify Tele-1 Champion Volley Visibility")]
        public static void Verify()
        {
            Assert(Mathf.Approximately(EnemyChampionVolley.TelegraphDuration, 0.3f) &&
                   Mathf.Approximately(EnemyChampionVolley.ProjectileSpeed, 5f) &&
                   Mathf.Approximately(EnemyChampionVolley.ProjectileLifetime, 1.2f) &&
                   EnemyChampionVolley.DamageTier == EnemyDamageTier.Light,
                "Tele-1 is a readability change: warning, speed, range and damage must stay as docs/28 §8.6.");
            VerifyVolley(EnemyChampionDeath.FourWays.ToArray(), "four-way");
            VerifyVolley(EnemyChampionDeath.EightWays.ToArray(), "eight-way");
            Debug.Log("Tele-1 verification passed: champion volley short chevron arrows per direction like the " +
                      "lively fairy's four-way warning that hide on firing; shots use the orb sprite with glow and trail.");
        }

        private static void VerifyVolley(Vector2[] directions, string label)
        {
            GameObject room = new("Tele-1 Verification Room");
            try
            {
                const float now = 100f;
                EnemyChampionVolley volley = EnemyChampionVolley.Spawn(new Vector3(2f, 1f, 0f), room.transform, 1,
                    directions, now);
                Assert(volley.Paths.Count == directions.Length && volley.Paths.All(path => path != null && path.enabled),
                    $"The {label} volley needs one visible arrow per direction.");
                Vector2 center = volley.transform.position;
                for (int index = 0; index < directions.Length; index++)
                {
                    LineRenderer path = volley.Paths[index];
                    Vector2 from = path.GetPosition(0), to = path.GetPosition(1);
                    // The lively fairy's four-way chevron arrow: from the body, its length and width.
                    Assert(path.useWorldSpace && Vector2.Distance(from, center) < 0.001f &&
                           Vector2.Angle(to - from, directions[index]) < 0.5f &&
                           Mathf.Abs((to - from).magnitude - FourWayShooterController.WarningLength) < 0.001f &&
                           Mathf.Approximately(EnemyChampionVolley.ArrowWidth, FourWayShooterController.WarningWidth),
                        $"A {label} arrow must match the lively fairy's four-way arrow along its shot's direction.");
                }

                volley.Tick(now + EnemyChampionVolley.TelegraphDuration);
                Assert(volley.HasFired && volley.Paths.All(path => !path.enabled),
                    $"The {label} path lines must hide when the shots fire.");
                Assert(volley.Shots.Count == directions.Length, $"The {label} volley fired the wrong shot count.");
                foreach (EnemyProjectile shot in volley.Shots)
                {
                    SpriteRenderer body = shot.GetComponent<SpriteRenderer>();
                    Assert(body != null && body.sprite == EnemyChampionVolley.ShotSprite && body.color == Color.white,
                        $"A {label} shot is not drawn with the volley orb sprite.");
                    Transform glow = shot.transform.Find(EnemyChampionVolley.GlowName);
                    Assert(glow != null && glow.GetComponent<SpriteRenderer>() != null &&
                           glow.GetComponent<SpriteRenderer>().sortingOrder < body.sortingOrder,
                        $"A {label} shot lacks its glow under the orb.");
                    Assert(shot.GetComponent<TrailRenderer>() != null, $"A {label} shot lacks its trail.");
                }

                foreach (EnemyProjectile shot in volley.Shots)
                    if (shot != null) UnityEngine.Object.DestroyImmediate(shot.gameObject);
                volley.End();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(room);
            }
        }

        // Line colours are stored at 8 bits a channel.
        internal static bool SameColor(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f &&
            Mathf.Abs(a.a - b.a) < 0.01f;

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
