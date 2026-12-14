using System;
using System.Collections.Generic;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>One person's turn at "two truths and a lie". Authored, never generated.</summary>
    public sealed class IcebreakerTurn
    {
        public string NpcId { get; }
        public IReadOnlyList<string> Statements { get; }
        public int LieIndex { get; }

        public IcebreakerTurn(string npcId, string[] statements, int lieIndex)
        {
            if (statements == null || statements.Length != 3) throw new ArgumentException("Exactly three statements.", nameof(statements));
            if (lieIndex < 0 || lieIndex > 2) throw new ArgumentOutOfRangeException(nameof(lieIndex));
            NpcId = npcId;
            Statements = statements.ToList().AsReadOnly();
            LieIndex = lieIndex;
        }

        public bool IsLie(int index) => index == LieIndex;

        /// <summary>The player's guess as a short line the Director can score (it's said out loud at dinner).</summary>
        public string GuessLine(int index, string npcName) =>
            $"{npcName}, your lie is: \"{Statements[Math.Max(0, Math.Min(2, index))]}\"";
    }
}
