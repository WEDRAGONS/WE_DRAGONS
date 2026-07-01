namespace DragonAI.Brain.Nexo;

// ═══════════════════════════════════════════════════════════════════════════
//  FORGETTING CURVE — l'oblio naturale di Nexo Brain, in forma matematica.
//
//  Curva di Ebbinghaus continua: R(t) = e^(-t / S), dove S è la "stabilità"
//  del ricordo (giorni perché la salienza si dimezzi). Più un ricordo è
//  importante o viene richiamato con successo, più S cresce (come la
//  ripetizione dilazionata umana): i ricordi utili durano di più, quelli
//  inutilizzati svaniscono — ma non sparisce mai nulla del tutto, per
//  costruzione esiste sempre un pavimento minimo di salienza.
// ═══════════════════════════════════════════════════════════════════════════
public static class ForgettingCurve
{
    // Trasforma un half-life (giorni perché la retention scenda a 0.5) nella costante di stabilità S
    // della formula esponenziale: e^(-t/S) = 0.5 quando t = halfLife → S = halfLife / ln(2).
    public static double StabilityFromHalfLife(double halfLifeDays) => Math.Max(0.01, halfLifeDays) / Math.Log(2);

    // Retention residua (0..1) di un ricordo dopo `daysSinceAccess` giorni senza essere richiamato.
    public static double Retention(double daysSinceAccess, double halfLifeDays, double floor = 0.05)
    {
        if (daysSinceAccess <= 0) return 1.0;
        var s = StabilityFromHalfLife(halfLifeDays);
        var r = Math.Exp(-daysSinceAccess / s);
        return Math.Max(floor, Math.Min(1.0, r));
    }

    // Salienza effettiva = importanza dichiarata * retention residua. Usata per ordinare i
    // ricordi nel richiamo (ciò che conta davvero ORA, non solo ciò che era importante allora).
    public static double EffectiveSalience(double baseImportance, DateTime lastAccessedAt, double halfLifeDays, double floor = 0.05)
    {
        var days = Math.Max(0, (DateTime.Now - lastAccessedAt).TotalDays);
        return Math.Clamp(baseImportance, 0, 1) * Retention(days, halfLifeDays, floor);
    }

    // Ripetizione dilazionata: ogni richiamo riuscito di un ricordo ne rinforza la stabilità,
    // ogni richiamo che si rivela inutile/sbagliato la riduce. Pattern identico allo spaced
    // repetition usato nell'apprendimento umano (e in Anki/SuperMemo).
    public static double Reinforce(double currentHalfLifeDays, bool wasUseful)
        => wasUseful
            ? Math.Min(365, currentHalfLifeDays * 1.6)
            : Math.Max(1, currentHalfLifeDays * 0.6);

    // Quanti giorni mancano perché un ricordo scenda sotto una soglia di rilevanza minima
    // (utile per decidere cosa proporre per la consolidazione prima che svanisca).
    public static double DaysUntilBelowThreshold(double baseImportance, double halfLifeDays, double threshold = 0.2)
    {
        if (baseImportance <= threshold) return 0;
        var s = StabilityFromHalfLife(halfLifeDays);
        var ratio = threshold / Math.Clamp(baseImportance, 0.0001, 1.0);
        if (ratio >= 1) return 0;
        return -s * Math.Log(ratio);
    }
}
