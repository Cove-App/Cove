namespace Cove.Core.Commands;

/// <summary>Tells a typo from a different word.</summary>
internal static class Spelling
{
    // In a word this short, two wrong letters make another word: "make" isn't "mute".
    private const int ShortWord = 4;

    /// <summary>Whether <paramref name="typed"/> is probably <paramref name="word"/> with a typo.</summary>
    public static bool IsClose(string typed, string word) =>
        Mistakes(typed, word) <= (Math.Min(typed.Length, word.Length) <= ShortWord ? 1 : 2);

    /// <summary>
    /// How many slips turn one word into the other: a letter missing, added, wrong, or swapped with its
    /// neighbour. This is the "optimal string alignment" distance.
    /// </summary>
    public static int Mistakes(string typed, string word)
    {
        // mistakes[i, j] is the answer for the first i letters of one word and the first j of the other.
        var mistakes = new int[typed.Length + 1, word.Length + 1];
        for (var i = 0; i <= typed.Length; i++)
        {
            for (var j = 0; j <= word.Length; j++)
            {
                if (i == 0 || j == 0)
                {
                    mistakes[i, j] = i + j;
                    continue;
                }

                var wrong = mistakes[i - 1, j - 1] + (IsSame(typed[i - 1], word[j - 1]) ? 0 : 1);
                var addedOrMissing = Math.Min(mistakes[i - 1, j], mistakes[i, j - 1]) + 1;
                mistakes[i, j] = Math.Min(wrong, addedOrMissing);

                if (i > 1 && j > 1 && IsSame(typed[i - 1], word[j - 2]) && IsSame(typed[i - 2], word[j - 1]))
                {
                    mistakes[i, j] = Math.Min(mistakes[i, j], mistakes[i - 2, j - 2] + 1);
                }
            }
        }

        return mistakes[typed.Length, word.Length];
    }

    private static bool IsSame(char a, char b) => char.ToLowerInvariant(a) == char.ToLowerInvariant(b);
}
