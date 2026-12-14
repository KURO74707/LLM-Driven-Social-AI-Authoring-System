using System;
using System.Linq;

namespace TeamBuilding.Social
{
    /// <summary>The 15-word rule: short lines keep the game fast and keep the local model quick.</summary>
    public static class PlayerLine
    {
        private static readonly char[] Separators = { ' ', '\t', '\r', '\n' };

        public static int CountWords(string text) =>
            string.IsNullOrWhiteSpace(text) ? 0 : text.Split(Separators, StringSplitOptions.RemoveEmptyEntries)
                .Count(word => word.Any(char.IsLetterOrDigit));

        public static bool IsValid(string text, int maxWords) => CountWords(text) > 0 && CountWords(text) <= maxWords;
    }

    /// <summary>How many lines the player has left in the current scene.</summary>
    public sealed class LineBudget
    {
        public int Total { get; }
        public int Remaining { get; private set; }
        public bool IsExhausted => Remaining <= 0;

        public LineBudget(int total)
        {
            Total = Math.Max(0, total);
            Remaining = Total;
        }

        public bool TrySpend()
        {
            if (Remaining <= 0) return false;
            Remaining--;
            return true;
        }

        public void Reset() => Remaining = Total;
    }
}
