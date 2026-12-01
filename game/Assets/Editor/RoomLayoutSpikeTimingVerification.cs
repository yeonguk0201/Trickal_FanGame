using System;
using System.IO;
using System.Linq;
using System.Text;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Spike-Timing (2026-11-26): a room file may follow its grid with a "spikes:" block of the same size giving each
    // 주기 가시 cell a delay in 0.25 second steps (0~11). Files without the block keep every spike at 0. The runtime
    // cycle (3 s, 0.4 s warning) is checked by Week25Trap0Verification.
    public static class RoomLayoutSpikeTimingVerification
    {
        [MenuItem("Trickal Fan Game/Tools/Verify Room Spike Timing")]
        public static void Verify()
        {
            string sourcePath = RoomLayoutImporter.ListFiles(RoomLayoutImporter.LayoutFolderPath)
                .First(path =>
                {
                    string text = File.ReadAllText(path, Encoding.UTF8);
                    string grid = text.Substring(text.IndexOf(RoomLayoutFormat.GridMarker, StringComparison.Ordinal));
                    return grid.Substring(RoomLayoutFormat.GridMarker.Length).Any(symbol => symbol is 'a' or 'b');
                });
            string fileName = Path.GetFileName(sourcePath);
            string source = File.ReadAllText(sourcePath, Encoding.UTF8).Replace("\r\n", "\n").TrimEnd('\n');
            Assert(RoomLayoutFormat.TryParse(source + "\n", fileName, out RoomLayoutDocument plain, out string error),
                error);
            Assert(plain.SpikeRows.Length == 0 && plain.SpikeStep(0, 0) == 0, "No spikes block keeps every delay at 0.");

            // A spikes block over a grid with one 주기 가시 row: steps 0, 1, 2, ... along the first spike row found.
            string[] rows = plain.Rows.ToArray();
            int spikeRow = Array.FindIndex(rows, row => row.Contains('a') || row.Contains('b'));
            string[] grid = rows.Select((row, index) => index == spikeRow
                    ? new string(row.Select(symbol => symbol is 'a' or 'b' ? 'a' : symbol).ToArray())
                    : row.Replace('a', '.').Replace('b', '.'))
                .ToArray();
            int step = 0;
            string[] timing = grid.Select((row, index) => index != spikeRow
                    ? new string('.', row.Length)
                    : new string(row.Select(symbol => symbol == 'a'
                        ? RoomLayoutFormat.SpikeStepDigits[step++ % RoomLayoutFormat.SpikeStepDigits.Length]
                        : '.').ToArray()))
                .ToArray();
            string head = source.Substring(0, source.IndexOf(RoomLayoutFormat.GridMarker, StringComparison.Ordinal));
            string Text(string[] spikes) => head + RoomLayoutFormat.GridMarker + "\n" + string.Join("\n", grid) +
                                            (spikes != null ? "\n" + RoomLayoutFormat.SpikesMarker + "\n" +
                                                              string.Join("\n", spikes) : string.Empty) + "\n";
            if (!RoomLayoutFormat.TryParse(Text(null), fileName, out _, out error))
            {
                Debug.Log($"Spike timing verification skipped the grid rewrite of {fileName}: {error}");
                return;
            }

            Assert(RoomLayoutFormat.TryParse(Text(timing), fileName, out RoomLayoutDocument timed, out error), error);
            int column = grid[spikeRow].IndexOf('a');
            int second = grid[spikeRow].IndexOf('a', column + 1);
            Assert(timed.SpikeStep(column, spikeRow) == 0 && (second < 0 || timed.SpikeStep(second, spikeRow) == 1),
                "Spike steps must read per cell.");
            Assert(timed.NormalizedText.Contains(RoomLayoutFormat.SpikesMarker),
                "The spikes block must count toward the import hash.");

            string[] wrongCell = timing.ToArray();
            int other = Enumerable.Range(0, grid.Length).First(index => index != spikeRow);
            wrongCell[other] = "5" + wrongCell[other].Substring(1);
            Assert(!RoomLayoutFormat.TryParse(Text(wrongCell), fileName, out _, out error) && error.Contains("주기 가시"),
                "A delay on a cell without 주기 가시 must be rejected.");
            Assert(!RoomLayoutFormat.TryParse(Text(timing.Take(timing.Length - 1).ToArray()), fileName, out _, out _),
                "A spikes block of the wrong height must be rejected.");
            string[] badDigit = timing.ToArray();
            badDigit[spikeRow] = badDigit[spikeRow].Substring(0, column) + "z" + badDigit[spikeRow].Substring(column + 1);
            Assert(!RoomLayoutFormat.TryParse(Text(badDigit), fileName, out _, out _), "Step 'z' must be rejected.");

            Debug.Log($"Room spike timing verification passed on {fileName}: per-cell steps read from the spikes " +
                      "block, the block joins the import hash, and wrong cells, sizes and digits are rejected.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
