using System.Text;

namespace DragonAI.Brain.Nexo.Learning;
// Una regola appresa dall'esperienza.
public sealed class LearnedHeuristic
{
    public string TaskType { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public double Confidence { get; set; }
    public int Evidence { get; set; }
    public override string ToString() => $"[{TaskType}] {Recommendation} (conf {Confidence:P0}, n={Evidence})";
}

// ════════════════════════════════════════════════════════════════════════════
//  DISTILLATORE DI CONOSCENZA: guarda la storia degli episodi e ne estrae
//  EURISTICHE utili e leggibili — quale strategia rende meglio per ogni tipo di
//  compito, dove Dragon fa fatica, dove eccelle. Trasforma i dati grezzi
//  dell'apprendimento in conoscenza operativa che il cervello può usare e mostrare.
// ════════════════════════════════════════════════════════════════════════════
public sealed class KnowledgeDistiller
{
    private readonly EpisodeStore _store;
    public KnowledgeDistiller(EpisodeStore store) { _store = store; }

    // Estrae le euristiche dalle statistiche accumulate.
    public List<LearnedHeuristic> Distill(int minEvidence = 4)
    {
        var result = new List<LearnedHeuristic>();
        var byTask = _store.Stats.GroupBy(s => s.TaskType);

        foreach (var g in byTask)
        {
            var withData = g.Where(s => s.Count >= 1).ToList();
            int totalN = withData.Sum(s => s.Count);
            if (totalN < minEvidence) continue;

            // Migliore strategia per ricompensa
            var best = withData.OrderByDescending(s => s.AvgReward).First();
            var worst = withData.OrderBy(s => s.AvgReward).First();

            if (best.AvgReward - worst.AvgReward > 0.1 && best.Count >= 2)
                result.Add(new LearnedHeuristic
                {
                    TaskType = g.Key,
                    Recommendation = $"usa la strategia '{best.Strategy}' (rende {best.AvgReward:F2} contro {worst.AvgReward:F2} di '{worst.Strategy}')",
                    Confidence = Math.Min(1.0, 0.5 + (best.AvgReward - worst.AvgReward)),
                    Evidence = totalN
                });

            // Compito difficile
            double globalSucc = withData.Sum(s => s.Successes) / (double)totalN;
            if (globalSucc < 0.5)
                result.Add(new LearnedHeuristic
                {
                    TaskType = g.Key,
                    Recommendation = $"compito ostico (successo {globalSucc:P0}): conviene scomporlo o passare all'autonomia",
                    Confidence = 0.6,
                    Evidence = totalN
                });

            // Compito padroneggiato
            if (globalSucc > 0.85 && totalN >= minEvidence)
                result.Add(new LearnedHeuristic
                {
                    TaskType = g.Key,
                    Recommendation = $"padroneggiato (successo {globalSucc:P0}): rispondi diretto, niente sovrastruttura",
                    Confidence = 0.7,
                    Evidence = totalN
                });
        }

        return result.OrderByDescending(h => h.Confidence).ToList();
    }

    // Conoscenza appresa in forma testuale, pronta da iniettare nel contesto del cervello.
    public string ToContextBlock(int max = 6)
    {
        var hs = Distill();
        if (hs.Count == 0) return "";
        var sb = new StringBuilder("CONOSCENZA APPRESA DALL'ESPERIENZA:\n");
        foreach (var h in hs.Take(max)) sb.AppendLine("- " + h);
        return sb.ToString();
    }
}
