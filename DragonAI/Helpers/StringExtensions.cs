namespace DragonAI.Helpers;
public static class StringExtensions
{
    // Ritorna 's' se valorizzata, altrimenti il fallback
    public static string Or(this string? s, string fallback) => string.IsNullOrWhiteSpace(s) ? fallback : s!;
}
