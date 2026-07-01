namespace DragonAI.Helpers;
public static class CosineSimilarity
{
    public static double Compute(List<double> a, List<double> b)
    {
        if (a == null || b == null || a.Count != b.Count || a.Count == 0) return 0;
        double dot = 0, normA = 0, normB = 0;
        for (int i = 0; i < a.Count; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        if (normA == 0 || normB == 0) return 0;
        return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }


    // ── Metodi aggiuntivi v5 ──────────────────────────────────────
    public static double ComputeList(List<double> a, List<double> b)
    {
        if (a.Count != b.Count || a.Count == 0) return 0;
        double dot = 0, normA = 0, normB = 0;
        for (int i = 0; i < a.Count; i++)
        {
            dot   += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom == 0 ? 0 : dot / denom;
    }

    public static double EuclideanDistance(float[] a, float[] b)
    {
        if (a.Length != b.Length) return double.MaxValue;
        return Math.Sqrt(a.Zip(b, (x, y) => Math.Pow(x - y, 2)).Sum());
    }

    public static double JaccardSimilarity(ISet<string> a, ISet<string> b)
    {
        if (a.Count == 0 && b.Count == 0) return 1.0;
        var intersection = a.Intersect(b).Count();
        var union = a.Union(b).Count();
        return union == 0 ? 0 : (double)intersection / union;
    }

    public static float[] Normalize(float[] v)
    {
        var norm = (float)Math.Sqrt(v.Sum(x => x * x));
        if (norm == 0) return v;
        return v.Select(x => x / norm).ToArray();
    }

    public static double TextSimilarity(string a, string b)
    {
        var wordsA = a.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var wordsB = b.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        return JaccardSimilarity(wordsA, wordsB);
    }

    public static int[] TopKIndices(double[] scores, int k)
    {
        return scores
            .Select((s, i) => (Score: s, Index: i))
            .OrderByDescending(x => x.Score)
            .Take(k)
            .Select(x => x.Index)
            .ToArray();
    }
}
