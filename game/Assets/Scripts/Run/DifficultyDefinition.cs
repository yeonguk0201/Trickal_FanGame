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
        [Tooltip("Boss movement, and the wait after a pattern and before it can repeat.")]
        [Min(.01f)] public float bossSpeed = 1, bossCooldown = 1;
        [Min(0)] public float currencyChance = 1, specialObstacleChance = 1;
        [Tooltip("Combat room clear chest chance.")]
        [Min(0)] public float chestChance = 1;
        [Tooltip("Weight of Rare and Epic artifacts and spells against the lower rarities.")]
        [Min(.01f)] public float highRarityWeight = 1;
        [Tooltip("0 keeps the authored waves and spawn slots. Boss encounters are preserved.")]
        [Min(0)] public int waveLimit, enemiesPerWaveLimit;
        [Tooltip("Chance (percent) that a room over the wave limit keeps one more wave.")]
        [Range(0, 100)] public int extraWavePercent;
        [Tooltip("0 disables. A wave with at least this many enemies loses one, nearest the entry door first.")]
        [Min(0)] public int trimOneFrom;
        [Tooltip("0 disables. A wave with at least this many enemies loses two, nearest the entry door first.")]
        [Min(0)] public int trimTwoFrom;
        [Tooltip("0 uses floor/tier damage. One unit is half a heart.")]
        [Min(0)] public int normalDamageUnits, eliteBossDamageUnits;
        [Tooltip("Every hit the player takes loses this many half hearts, never below half a heart.")]
        [Min(0)] public int incomingDamageReductionUnits;
        [Tooltip("Every hit the player takes gains this many half hearts. Applied after the reduction above.")]
        [Min(0)] public int incomingDamageIncreaseUnits;
        public bool stationaryMobileShooter;
        [Header("Diff-2: denser rooms")]
        [Tooltip("Chance (percent) that a combat room with at least bonusWaveFrom waves gains one more wave.")]
        [Range(0, 100)] public int bonusWavePercent;
        [Min(1)] public int bonusWaveFrom = 2;
        [Tooltip("A bonus wave never takes a room past this many waves.")]
        [Min(1)] public int bonusWaveCap = 4;
        [Tooltip("Percentage points added to the floor's elite and champion chance, by floor (1, 2, 3...). " +
                 "Floors past the list use its last value.")]
        public int[] eliteBonusPercent = System.Array.Empty<int>(), championBonusPercent = System.Array.Empty<int>();
        [Tooltip("0 keeps one elite roll per room. Otherwise each wave rolls an elite at the floor chance and, " +
                 "after every success, rolls again, up to this many elites in the wave.")]
        [Min(0)] public int elitesPerWave;

        public int Waves(int count) => waveLimit > 0 ? Mathf.Min(waveLimit, count) : count;

        // roll in [0, 100): the room's own seeded roll, so a replayed seed keeps the same waves.
        public int Waves(int count, int roll)
        {
            int limited = Waves(count);
            return limited < count && roll < extraWavePercent ? limited + 1 : limited;
        }

        public int Enemies(int count) => enemiesPerWaveLimit > 0 ? Mathf.Min(enemiesPerWaveLimit, count) : count;

        // How many enemies a crowded wave drops. A wave always keeps at least one.
        public int Trim(int count)
        {
            int trim = trimTwoFrom > 0 && count >= trimTwoFrom ? 2 : trimOneFrom > 0 && count >= trimOneFrom ? 1 : 0;
            return Mathf.Clamp(trim, 0, Mathf.Max(0, count - 1));
        }

        public int ReduceIncomingDamage(int units) => incomingDamageReductionUnits > 0 && units > 0
            ? Mathf.Max(1, units - incomingDamageReductionUnits) : units;

        // Diff-2: kanna adds half hearts to every hit after the reduction, so a hit never grows from nothing.
        public int AdjustIncomingDamage(int units)
        {
            int reduced = ReduceIncomingDamage(units);
            return reduced > 0 ? reduced + incomingDamageIncreaseUnits : reduced;
        }

        public bool AddsBonusWave(int count, int roll) =>
            bonusWavePercent > 0 && count >= bonusWaveFrom && count < bonusWaveCap && roll < bonusWavePercent;

        public int EliteBonus(int floorNumber) => FloorValue(eliteBonusPercent, floorNumber);
        public int ChampionBonus(int floorNumber) => FloorValue(championBonusPercent, floorNumber);

        private static int FloorValue(int[] values, int floorNumber) => values == null || values.Length == 0
            ? 0 : values[Mathf.Clamp(floorNumber, 1, values.Length) - 1];

        // Normal and butter leave room generation exactly as before for the same seed.
        public bool ChangesVariants => elitesPerWave > 0 || HasAny(eliteBonusPercent) || HasAny(championBonusPercent);

        private static bool HasAny(int[] values)
        {
            if (values == null) return false;
            foreach (int value in values) if (value != 0) return true;
            return false;
        }

        // Normal (1) leaves the weights untouched so seeded draws replay exactly as before.
        public int RarityWeight(int weight, TrickalFanGame.Item.ItemRarity rarity)
        {
            if (Mathf.Approximately(highRarityWeight, 1f) || weight <= 0) return weight;
            float factor = rarity >= TrickalFanGame.Item.ItemRarity.Rare ? highRarityWeight : 1f;
            return Mathf.Max(1, Mathf.RoundToInt(weight * 10f * factor));
        }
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
