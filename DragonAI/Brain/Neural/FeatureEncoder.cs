namespace DragonAI.Brain.Neural;

// Istantanea dei segnali che le diverse regioni del cervello hanno raccolto in un certo
// istante: ciò che la corteccia sinaptica riceve in ingresso per produrre un giudizio
// unificato. Ogni campo è opzionale (default 0): nessuna regione è obbligata a sapere
// tutto, la rete impara comunque a pesare ciò che è presente.
public sealed class BrainSignal
{
    // Executive / Perception — urgenza, novità, fiducia nella comprensione attuale
    public double Urgency { get; set; }
    public double Novelty { get; set; }
    public double Confidence { get; set; }
    public double EstimatedSteps { get; set; }

    // Nexo — fiducia/salienza del contesto di memoria recuperato
    public double MemoryTrust { get; set; }
    public double MemorySalience { get; set; }

    // Limbic — valenza emotiva (-1 negativa .. +1 positiva), pressione dell'obiettivo
    public double EmotionalValence { get; set; }
    public double GoalPressure { get; set; }

    // Metacognition — rischio di allucinazione / incoerenza rilevato finora
    public double RiskScore { get; set; }

    // Perception/Vision — cosa "vedono" gli occhi in questo istante
    public double VisionMotionRatio { get; set; }
    public double VisionOpticalFlow { get; set; }
    public double VisionObjectCount { get; set; }
    public double VisionAvgConfidence { get; set; }

    // Antigravity — pressione esecutiva (quanti sotto-agenti/task attivi in parallelo)
    public double ActiveSubagents { get; set; }
    public double ScheduledTasksPending { get; set; }

    // Testo libero (es. il riassunto dell'obiettivo): contribuisce tramite hashing,
    // così anche il contenuto semantico grezzo entra nella rete senza un vero embedder.
    public string Text { get; set; } = "";
}

// ════════════════════════════════════════════════════════════════════════════
//  FEATURE ENCODER — traduce i segnali sparsi delle regioni del cervello in un
//  unico vettore di 256 numeri, l'ingresso della SynapticNetwork. Layout fisso
//  e documentato: i primi 16 slot sono segnali scalari noti, gli altri 240
//  sono un embedding del testo libero ottenuto con la "hashing trick"
//  (ogni parola viene proiettata in modo deterministico su alcune posizioni,
//  con il segno deciso da un secondo hash — la stessa tecnica usata da
//  Vowpal Wabbit e da molti sistemi di feature hashing su larga scala).
// ════════════════════════════════════════════════════════════════════════════
public static class FeatureEncoder
{
    private const int ScalarSlots = 16;
    public const int VectorSize = SynapticNetwork.InputSize; // 256

    public static float[] Encode(BrainSignal s)
    {
        var v = new float[VectorSize];

        v[0] = Norm(s.Urgency);
        v[1] = Norm(s.Novelty);
        v[2] = Norm(s.Confidence);
        v[3] = Norm(s.EstimatedSteps / 20.0);
        v[4] = Norm(s.MemoryTrust);
        v[5] = Norm(s.MemorySalience);
        v[6] = (float)Math.Clamp(s.EmotionalValence, -1, 1);
        v[7] = Norm(s.GoalPressure);
        v[8] = Norm(s.RiskScore);
        v[9] = Norm(s.VisionMotionRatio);
        v[10] = Norm(s.VisionOpticalFlow / 50.0);
        v[11] = Norm(s.VisionObjectCount / 20.0);
        v[12] = Norm(s.VisionAvgConfidence);
        v[13] = Norm(s.ActiveSubagents / 10.0);
        v[14] = Norm(s.ScheduledTasksPending / 20.0);
        v[15] = 1f; // bias/presenza: sempre 1, aiuta la rete a distinguere "assente" da "zero vero"

        HashTextInto(s.Text, v, ScalarSlots, VectorSize - ScalarSlots);

        return v;
    }

    private static float Norm(double x) => (float)Math.Clamp(x, 0.0, 1.0);

    private static void HashTextInto(string text, float[] target, int offset, int width)
    {
        if (string.IsNullOrWhiteSpace(text) || width <= 0) return;
        var tokens = text.ToLowerInvariant().Split(
            new[] { ' ', '\t', '\n', '\r', '.', ',', ';', ':', '!', '?', '"', '\'' },
            StringSplitOptions.RemoveEmptyEntries);

        foreach (var token in tokens)
        {
            int h = StableHash(token);
            int slot = offset + (int)((uint)h % (uint)width);
            float sign = (h & 1) == 0 ? 1f : -1f;
            target[slot] += sign / (float)Math.Sqrt(tokens.Length);
        }

        // satura dolcemente nel range [-1, 1] (tanh) così token molto ripetuti non dominano.
        for (int i = offset; i < offset + width; i++)
            target[i] = (float)Math.Tanh(target[i]);
    }

    // Hash deterministico stabile fra run/processi diversi (a differenza di string.GetHashCode,
    // che in .NET è randomizzato per sicurezza): essenziale perché i pesi addestrati restino
    // coerenti con le feature dopo un riavvio.
    private static int StableHash(string s)
    {
        unchecked
        {
            uint hash = 2166136261;
            foreach (char c in s)
            {
                hash ^= c;
                hash *= 16777619;
            }
            return (int)hash;
        }
    }
}
