namespace DayZChatReader.Pipeline;

/// <summary>
/// Suppresses lines we've already seen recently. The same chat line lingers on screen
/// for several seconds across many frames — we want to emit it exactly once.
/// </summary>
public sealed class LineDeduplicator
{
    private readonly int _capacity;
    private readonly LinkedList<string> _order = new();
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);

    public LineDeduplicator(int capacity = 40)
    {
        _capacity = capacity;
    }

    public bool TryAdd(string normalized)
    {
        if (string.IsNullOrWhiteSpace(normalized)) return false;
        
        // Exact match check (fast path)
        if (_seen.Contains(normalized)) return false;

        // Fuzzy match check (OCR jitter)
        foreach (var pastLine in _order)
        {
            if (IsFuzzyMatch(normalized, pastLine))
            {
                return false; // Too similar to a recent line, treat as duplicate
            }
        }

        _seen.Add(normalized);
        _order.AddLast(normalized);
        if (_order.Count > _capacity)
        {
            var oldest = _order.First!.Value;
            _order.RemoveFirst();
            _seen.Remove(oldest);
        }
        return true;
    }

    public static string Normalize(string raw) =>
        string.Join(' ', raw.Trim().Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    private static bool IsFuzzyMatch(string a, string b)
    {
        // If length difference is huge, they aren't the same.
        if (Math.Abs(a.Length - b.Length) > 5) return false;

        int distance = ComputeLevenshtein(a, b);
        
        // Allow ~15% character difference due to OCR noise
        int maxAllowed = Math.Max(2, (int)(Math.Max(a.Length, b.Length) * 0.15));
        
        return distance <= maxAllowed;
    }

    private static int ComputeLevenshtein(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;

        var d = new int[a.Length + 1, b.Length + 1];

        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = (b[j - 1] == a[i - 1]) ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
            }
        }
        return d[a.Length, b.Length];
    }
}
