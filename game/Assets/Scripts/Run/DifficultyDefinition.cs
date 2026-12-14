using TrickalFanGame.Data;
using UnityEngine;

namespace TrickalFanGame.Run
{
    public sealed class DifficultyDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public Texture2D portrait;
        [TextArea] public string description;
        [Min(.01f)] public float playerSpeed = 1, startingHealth = 1, hitProtection = 1;
        [Min(.01f)] public float enemySpeed = 1, enemyHealth = 1, enemyAttack = 1;
        [Min(.01f)] public float telegraph = 1, projectileSpeed = 1, rangedDistance = 1;
        [Min(.01f)] public float bossHealth = 1, bossTelegraph = 1;
        [Min(0)] public float currencyChance = 1, specialObstacleChance = 1;
        [Tooltip("0 keeps the authored waves and spawn slots. Boss encounters are preserved.")]
        [Min(0)] public int waveLimit, enemiesPerWaveLimit;
        [Tooltip("0 uses floor/tier damage. One unit is half a heart.")]
        [Min(0)] public int normalDamageUnits, eliteBossDamageUnits;
        public bool stationaryMobileShooter;

        public int Waves(int count) => waveLimit > 0 ? Mathf.Min(waveLimit, count) : count;
        public int Enemies(int count) => enemiesPerWaveLimit > 0 ? Mathf.Min(enemiesPerWaveLimit, count) : count;
    }

    public static class RunDifficulty
    {
        public const int Normal = 1;
        private static readonly string[] Keys = { "butter", "normal", "kanna" };
        private static readonly DifficultyDefinition[] Cache = new DifficultyDefinition[3];
        private static RunSession owner;
        public static DifficultyDefinition Current => owner != null && owner.Difficulty != null
            ? owner.Difficulty : Get(Normal);

        public static DifficultyDefinition Get(int index)
        {
            if (Cache[index] == null)
                Cache[index] = Resources.Load<DifficultyDefinition>("Difficulty/difficulty-" + Keys[index]);
            return Cache[index];
        }

        private static string Preference => "difficulty.v1." + LocalProfile.OwnerId;
        public static int Selected
        {
            get
            {
                string saved = PlayerPrefs.GetString(Preference, "");
                for (int i = 0; i < Keys.Length; i++)
                    if (Get(i).id == saved) return i;
                return Normal;
            }
            set
            {
                PlayerPrefs.SetString(Preference, Get(value).id);
                PlayerPrefs.Save();
            }
        }

        internal static void Attach(RunSession session) => owner = session;
        internal static void Detach(RunSession session)
        {
            if (owner == session) owner = null;
        }
    }
}
