using System.Collections.Generic;
using System.Text;

namespace TrickalFanGame.Frontend
{
    // Help-0 (docs/42): the one list of play keys. The pause key strip and the default 조작 help topic are built from
    // it, so a changed key is fixed here once (AGENTS.md "도움말"). The keys themselves are read by PlayerAttack,
    // PlayerSkill, PlayerUltimate, PlayerSpellSlot, PlayerPowerSlot, PlayerBombController and the E interactions.
    public static class GameControls
    {
        public readonly struct Binding
        {
            public Binding(string key, string action, string shortAction = null)
            {
                Key = key;
                Action = action;
                ShortAction = shortAction ?? action;
            }

            public string Key { get; }
            public string Action { get; }
            // The word the one-line pause strip uses.
            public string ShortAction { get; }
        }

        public static readonly IReadOnlyList<Binding> Bindings = new[]
        {
            new Binding("WASD", "이동"),
            new Binding("방향키", "기본 공격", "공격"),
            new Binding("Space", "저학년 스킬", "저학년"),
            new Binding("Q", "고학년 스킬", "고학년"),
            new Binding("Shift", "스펠"),
            new Binding("R", "교주의 권능", "권능"),
            new Binding("F", "폭탄"),
            new Binding("E", "상호작용"),
            new Binding("Esc", "일시정지"),
        };

        public const string KeyColor = "#7B3FA0";

        // One line for the pause window: "WASD 이동   방향키 공격 ..." with the keys bold and tinted.
        public static string StripText()
        {
            var builder = new StringBuilder();
            foreach (Binding binding in Bindings)
            {
                if (builder.Length > 0) builder.Append("   ");
                builder.Append("<b><color=").Append(KeyColor).Append('>').Append(binding.Key).Append("</color></b> ")
                    .Append(binding.ShortAction);
            }
            return builder.ToString();
        }

        public const int ListColumns = 3;

        // The 조작 help topic: three keys per line, in columns.
        public static string ListText()
        {
            var builder = new StringBuilder();
            for (int i = 0; i < Bindings.Count; i++)
            {
                int column = i % ListColumns;
                if (column == 0 && i > 0) builder.Append('\n');
                if (column > 0) builder.Append("<pos=").Append(column * 100 / ListColumns).Append("%>");
                builder.Append("<b><color=#FFE9A8>").Append(Bindings[i].Key).Append("</color></b>  ")
                    .Append(Bindings[i].Action);
            }
            return builder.ToString();
        }
    }
}
