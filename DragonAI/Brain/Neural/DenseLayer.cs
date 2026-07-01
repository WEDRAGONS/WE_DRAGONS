namespace DragonAI.Brain.Neural;

public enum Activation { ReLU, Tanh, Sigmoid, Linear }

// ════════════════════════════════════════════════════════════════════════════
//  DENSE LAYER — uno strato di neuroni artificiali completamente connesso.
//  Ogni neurone è una sinapsi: un peso per ogni ingresso più un bias, una
//  funzione di attivazione che decide se e quanto il neurone "si accende".
//  Implementa sia la propagazione in avanti (Forward) sia la retropropagazione
//  dell'errore (Backward) — la vera plasticità sinaptica: i pesi cambiano in
//  proporzione a quanto hanno contribuito all'errore commesso.
// ════════════════════════════════════════════════════════════════════════════
public sealed class DenseLayer
{
    public int InputSize { get; }
    public int OutputSize { get; }
    public Activation Activation { get; }

    // Pesi[i, o] = sinapsi dal neurone di ingresso i al neurone di uscita o.
    public float[,] Weights;
    public float[] Biases;

    // Cache della passata in avanti, necessaria per la retropropagazione.
    private float[] _lastInput = Array.Empty<float>();
    private float[] _lastPreActivation = Array.Empty<float>();
    private float[] _lastOutput = Array.Empty<float>();

    public long ParameterCount => (long)InputSize * OutputSize + OutputSize;

    public DenseLayer(int inputSize, int outputSize, Activation activation, Random rng)
    {
        InputSize = inputSize; OutputSize = outputSize; Activation = activation;
        Weights = new float[inputSize, outputSize];
        Biases = new float[outputSize];

        // Inizializzazione He: adatta a ReLU, evita che i segnali esplodano o svaniscano
        // attraversando molti strati — la stessa euristica usata nelle reti profonde reali.
        double stddev = Math.Sqrt(2.0 / Math.Max(1, inputSize));
        for (int i = 0; i < inputSize; i++)
            for (int o = 0; o < outputSize; o++)
                Weights[i, o] = (float)(NextGaussian(rng) * stddev);
    }

    private static double NextGaussian(Random rng)
    {
        // Trasformata di Box-Muller: due numeri uniformi -> uno gaussiano standard.
        double u1 = 1.0 - rng.NextDouble();
        double u2 = rng.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    public float[] Forward(float[] input)
    {
        _lastInput = input;
        var pre = new float[OutputSize];
        for (int o = 0; o < OutputSize; o++)
        {
            float sum = Biases[o];
            for (int i = 0; i < InputSize; i++)
                sum += input[i] * Weights[i, o];
            pre[o] = sum;
        }
        _lastPreActivation = pre;

        var outp = new float[OutputSize];
        for (int o = 0; o < OutputSize; o++)
            outp[o] = Apply(pre[o]);
        _lastOutput = outp;
        return outp;
    }

    // Retropropaga il gradiente della perdita rispetto all'uscita di questo strato;
    // aggiorna pesi e bias (discesa del gradiente) e ritorna il gradiente rispetto
    // all'ingresso, da passare allo strato precedente (regola della catena).
    public float[] Backward(float[] gradOutput, float learningRate)
    {
        var gradPre = new float[OutputSize];
        for (int o = 0; o < OutputSize; o++)
            gradPre[o] = gradOutput[o] * ApplyDerivative(_lastPreActivation[o], _lastOutput[o]);

        var gradInput = new float[InputSize];
        for (int i = 0; i < InputSize; i++)
        {
            float sum = 0;
            for (int o = 0; o < OutputSize; o++)
                sum += gradPre[o] * Weights[i, o];
            gradInput[i] = sum;
        }

        for (int o = 0; o < OutputSize; o++)
        {
            for (int i = 0; i < InputSize; i++)
                Weights[i, o] -= learningRate * gradPre[o] * _lastInput[i];
            Biases[o] -= learningRate * gradPre[o];
        }

        return gradInput;
    }

    private float Apply(float x) => Activation switch
    {
        Activation.ReLU => Math.Max(0f, x),
        Activation.Tanh => (float)Math.Tanh(x),
        Activation.Sigmoid => 1f / (1f + (float)Math.Exp(-x)),
        _ => x
    };

    private float ApplyDerivative(float pre, float post) => Activation switch
    {
        Activation.ReLU => pre > 0 ? 1f : 0f,
        Activation.Tanh => 1f - post * post,
        Activation.Sigmoid => post * (1f - post),
        _ => 1f
    };

    public void WriteTo(BinaryWriter w)
    {
        for (int i = 0; i < InputSize; i++)
            for (int o = 0; o < OutputSize; o++)
                w.Write(Weights[i, o]);
        foreach (var b in Biases) w.Write(b);
    }

    public void ReadFrom(BinaryReader r)
    {
        for (int i = 0; i < InputSize; i++)
            for (int o = 0; o < OutputSize; o++)
                Weights[i, o] = r.ReadSingle();
        for (int o = 0; o < OutputSize; o++)
            Biases[o] = r.ReadSingle();
    }
}
