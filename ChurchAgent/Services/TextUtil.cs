using System.Text;

namespace ChurchAgent;

/// <summary>تطبيع النص العربي/الإنجليزي وتقطيعه لكلمات للبحث.</summary>
public static class TextUtil
{
    private static readonly HashSet<string> Stop = new()
    {
        "في","من","علي","الي","عن","ان","هذا","هذه","ذلك","التي","الذي","هو","هي","ما","ماذا",
        "كيف","لماذا","هل","كان","كانت","مع","او","ثم","قد","لا","لم","لن","كل","بعد","قبل",
        "the","an","of","and","or","to","in","on","is","are","was","were","what","how","why",
        "who","does","do","did","for","with","about","this","that","it","be","as","at","by"
    };

    private static readonly string[] Prefixes = { "وال", "بال", "كال", "فال", "لل", "ال" };
    private static readonly string[] Suffixes = { "ات", "ون", "ين", "ها", "ان", "ه" };

    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s)
        {
            // تشكيل + تطويل
            if ((ch >= '\u064B' && ch <= '\u065F') || ch == '\u0670' || ch == '\u0640' ||
                (ch >= '\u06D6' && ch <= '\u06ED')) continue;

            sb.Append(ch switch
            {
                'أ' or 'إ' or 'آ' or 'ٱ' => 'ا',
                'ى' => 'ي',
                'ة' => 'ه',
                _ => char.ToLowerInvariant(ch)
            });
        }
        return sb.ToString();
    }

    public static List<string> Tokenize(string s)
    {
        var result = new List<string>();
        var text = Normalize(s);
        var cur = new StringBuilder();

        void Flush()
        {
            if (cur.Length >= 2)
            {
                var w = cur.ToString();
                if (!Stop.Contains(w)) result.Add(Stem(w));
            }
            cur.Clear();
        }

        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch)) cur.Append(ch);
            else Flush();
        }
        Flush();
        return result;
    }

    private static string Stem(string w)
    {
        if (w.Length == 0) return w;

        if (w[0] >= '\u0600' && w[0] <= '\u06FF')
        {
            foreach (var p in Prefixes)
                if (w.StartsWith(p, StringComparison.Ordinal) && w.Length - p.Length >= 3)
                {
                    w = w[p.Length..];
                    break;
                }
            foreach (var sfx in Suffixes)
                if (w.EndsWith(sfx, StringComparison.Ordinal) && w.Length - sfx.Length >= 3)
                {
                    w = w[..^sfx.Length];
                    break;
                }
            return w;
        }

        if (w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss", StringComparison.Ordinal))
            w = w[..^1];
        return w;
    }
}
