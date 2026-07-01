namespace DragonAI.Models;
public record DragonConfig
{
    // === CERVELLO / Ollama ===
    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string BrainModel { get; set; } = "mistral";
    public string VisionModel { get; set; } = "llava";
    public string EmbeddingModel { get; set; } = "nomic-embed-text";
    public string ReasoningModel { get; set; } = "mixtral";
    public string CodingModel { get; set; } = "codellama";
    public string IntentModel { get; set; } = "phi3";
    public int BrainMaxTokens { get; set; } = 4096;
    public float BrainTemperature { get; set; } = 0.3f;
    public TimeSpan BrainTimeout { get; set; } = TimeSpan.FromSeconds(90);
    public bool UseStreamingResponse { get; set; } = true;
    public bool EnableOllamaWarmup { get; set; } = true;   // riscalda il modello locale all'avvio


    // === OPENCLAW ===
    public bool EnableOpenClaw { get; set; } = true;
    public bool AutoApplySelfPatches { get; set; } = false; // tier 3: auto-modifica reale del codice (default OFF)
    public string OpenClawCliPath { get; set; } = "openclaw";
    public string OpenClawGatewayUrl { get; set; } = "";
    public TimeSpan OpenClawTimeout { get; set; } = TimeSpan.FromSeconds(60);
    public int OpenClawQueueSize { get; set; } = 50;
    public bool EnableInternalFallback { get; set; } = true;


    // === PARALLEL AI ===
    public bool EnableParallelEngine { get; set; } = true;
    public string OpenAIKey { get; set; } = "";
    public string ClaudeKey { get; set; } = "";
    public string DeepSeekKey { get; set; } = "";
    public string GrokKey { get; set; } = "";
    public string GeminiKey { get; set; } = "";
    // ── Modelli dei 5 IA (configurabili: metti i piu potenti) ──
    public string OpenAIModel { get; set; } = "gpt-4o";
    public string ClaudeModel { get; set; } = "claude-3-5-sonnet-20241022";
    public string GeminiModel { get; set; } = "gemini-1.5-flash";
    public string DeepSeekModel { get; set; } = "deepseek-chat";
    public string GrokModel { get; set; } = "grok-2-latest";
    public int ParallelTimeoutMs { get; set; } = 25000;
    public int ParallelRetryAttempts { get; set; } = 2;
    public Dictionary<string, double> ApiWeights { get; set; } = new()
    {
        {"OpenAI",0.30},{"Claude",0.25},{"DeepSeek",0.20},{"Grok",0.15},{"Gemini",0.10}
    };


    // === MEMORIA COGNITIVA ===
    public string MemoryDbPath { get; set; } = "";
    public int MaxMemoryItems { get; set; } = 10000;
    public int ContextWindowSize { get; set; } = 20;
    public bool EnableFactExtraction { get; set; } = true;
    public bool EnableEmbeddingSearch { get; set; } = true;
    public bool EnableSemanticMemory { get; set; } = true;


    // === AGENTE & AUTONOMIA ===
    public bool EnableAgentLoop { get; set; } = true;
    public int MaxAgentSteps { get; set; } = 25;
    public bool EnableFullAutonomy360 { get; set; } = true;
    public bool EnableUserSimulation { get; set; } = true;
    public bool AutoResumeOnStartup { get; set; } = false;
    public bool EnableSelfHealing { get; set; } = true;
    public int SelfHealingMaxAttempts { get; set; } = 5;
    public bool EnableStateMachine { get; set; } = true;
    public bool EnableHallucinationDetection { get; set; } = true;
    public bool EnableContextCompression { get; set; } = true;
    public int ContextCompressionThreshold { get; set; } = 4000;


    // === VISION ===
    public bool EnableVision { get; set; } = true;
    public int VisionTimeoutMs { get; set; } = 30000;
    public int VisionCaptureFps { get; set; } = 30; // fps della cattura schermo (l'analisi AI resta limitata dal modello)
    public bool EnableFastVision { get; set; } = true;   // OCCHI in tempo reale = RF-DETR: vede e traccia gli oggetti a schermo frame-by-frame
    // ── Sottosistemi avanzati ──
    public int ReactiveFps { get; set; } = 30;            // fps del loop reattivo YOLO
    public bool EnableQualityGate { get; set; } = true;   // verifica/raffina la risposta in uscita
    public bool EnableCrossVerify { get; set; } = false; // verifica incrociata coi 5 IA (più lenta, più sicura)
    public string DragonVersion { get; set; } = "2.1";
    public bool EnableActiveLearning { get; set; } = true;// impara la strategia migliore per ogni compito
    // ── YOLO (vista in tempo reale, main) ──
    public bool EnableYolo { get; set; } = true;
    public string YoloModelPath { get; set; } = "inference_model.onnx";       // modello .onnx degli OCCHI in tempo reale = RF-DETR 2XL large. yolo26n.onnx NON e' la vista live: tienilo SOLO per la funzione foto/screenshot.
    public bool YoloUseGpu { get; set; } = true;          // GPU CUDA se disponibile
    public double YoloConfidence { get; set; } = 0.25;
    public double YoloIoU { get; set; } = 0.45;
    public int RfDetrInputSize { get; set; } = 560;   // risoluzione di export RF-DETR (divisibile per 14)
    public int RfDetrTopK { get; set; } = 300;        // n. massimo di oggetti per frame (decodifica DETR top-K)
    public string RfDetrLabelsPath { get; set; } = ""; // file etichette opzionale (1 classe/riga). Vuoto: cerca accanto al .onnx, poi COCO
    // ── OCR (lettura testo a pixel, opzionale: pacchetto Tesseract + DefineConstants TESSERACT) ──
    public bool EnableOcr { get; set; } = true;
    public string TesseractDataPath { get; set; } = "tessdata";   // cartella con ita.traineddata / eng.traineddata


    // === BROWSER ===
    public bool EnableBrowser { get; set; } = true;
    public string BrowserExecutablePath { get; set; } = "";
    public int BrowserTimeoutMs { get; set; } = 45000;


    // === SHELL / CODE ===
    public bool EnableCmdExecution { get; set; } = true;
    public int CmdTimeoutMs { get; set; } = 30000;
    public int CodeTimeoutMs { get; set; } = 15000;
    public string WorkingDirectory { get; set; } = "";


    // === CONFIDENCE ===
    public double ConfidenceExecuteThreshold { get; set; } = 0.80;
    public double ConfidenceAskThreshold { get; set; } = 0.60;


    // === RETRY ===
    public int DefaultRetryAttempts { get; set; } = 3;
    public int RetryBaseDelayMs { get; set; } = 500;


    // === TIMEOUT ===
    public bool AdaptiveTimeouts { get; set; } = true;


    // === PERSONALITY ===
    public bool EnablePersonalityEngine { get; set; } = true;
    public bool EnableObjectiveTracking { get; set; } = true;


    // === LOGGING ===
    public LogLevel MinLogLevel { get; set; } = LogLevel.Info;
    public bool EnableFileLogging { get; set; } = true;
    public bool AutoScanSkills { get; set; } = true;


    // === VOCE ===
    public bool VoiceEnabled { get; set; } = false;
    public string WakeWord { get; set; } = "Dragon";
    public int VoiceRate { get; set; } = 0;
    public int VoiceVolume { get; set; } = 100;
    public bool AllowInterruption { get; set; } = true;


    // === RAGIONAMENTO AVANZATO ===
    public bool EnableAdvancedReasoning { get; set; } = true;
    public int ReasoningDepth { get; set; } = 3;


    // === MEMORY REFLECTION ===
    public bool EnableMemoryReflection { get; set; } = true;
    public int ReflectionIntervalMinutes { get; set; } = 30;
    public int ReflectionBatchSize { get; set; } = 50;

    // ── Proprietà richieste dal pannello Impostazioni avanzato (v6) ──
    public int MaxMemoryEntries { get; set; } = 10000;
    public bool EnableTreeOfThought { get; set; } = true;   // ragionamento a rami sui task complessi
    public bool EnableKnowledgeGraph { get; set; } = true;  // grafo di fatti strutturato (memoria a lungo termine)
    public bool EnableEthicsGuard { get; set; } = true;
    public bool EnableMultiAgent { get; set; } = true;     // squadra di agenti sui task molto complessi
    public int MaxParallelAgents { get; set; } = 3;
    public bool EnableCodeExecution { get; set; } = true;
    public bool EnableAnimations { get; set; } = true;
    public bool EnableMarkdownRendering { get; set; } = true;
    public bool ShowThinkingSteps { get; set; } = false;
    public string Theme { get; set; } = "Cosmic";

    // === IL CERVELLO (Brain/) — i tre pilastri ===
    // Antigravity — sistema esecutivo/agentico (subagent dinamici, task schedulati)
    public bool EnableAntigravity { get; set; } = true;
    public bool EnableScheduledTasks { get; set; } = true;

    // Obsidian — vault locale di note collegate (memoria associativa a lungo termine)
    public bool EnableObsidianVault { get; set; } = true;
    public string ObsidianVaultPath { get; set; } = "";

    // Nexo Brain — memoria persistente condivisa: RAG, oblio naturale, guardia
    // metacognitiva, trust scoring, manutenzione di sistema nervoso in background
    public bool EnableNexoBrain { get; set; } = true;
    public double NexoForgettingHalfLifeDays { get; set; } = 14.0;   // tempo perché un ricordo dimezzi salienza (curva di Ebbinghaus)
    public double NexoForgettingFloor { get; set; } = 0.05;          // salienza minima: nulla si cancella mai del tutto
    public double NexoTrustMinToAct { get; set; } = 0.55;            // sotto questa soglia, il ricordo è scartato come azionabile
    public int NexoNervousSystemIntervalMinutes { get; set; } = 10;  // battito dei job di manutenzione in background

    // Global Workspace — broadcast di attenzione/coscienza fra le regioni del cervello
    public bool EnableGlobalWorkspace { get; set; } = true;

    // === VISTA OPENCV + RF-DETR (occhi grezzi + riconoscimento) ===
    public bool EnableOpenCvVision { get; set; } = true;
    public double OpenCvMotionThreshold { get; set; } = 0.015;   // frazione di pixel cambiati per considerare "movimento" (0..1)
    public bool OpenCvSkipStaticFrames { get; set; } = true;     // salta RF-DETR (costoso) quando OpenCV non rileva movimento
    public int OpenCvForceDetectEveryNFrames { get; set; } = 45; // ri-rileva comunque ogni N fotogrammi anche senza movimento
    public bool OpenCvEnhanceContrast { get; set; } = true;      // CLAHE + denoise prima di passare il frame a RF-DETR
    public double OpenCvOpticalFlowMinMagnitude { get; set; } = 2.0; // px/frame minimi per considerare significativo il flusso ottico

    // === CORTECCIA SINAPTICA — rete neurale reale che fonde i segnali del cervello ===
    public bool EnableSynapticCortex { get; set; } = true;
    public double SynapticLearningRate { get; set; } = 0.01;
    public string SynapticWeightsPath { get; set; } = "";

    // === NEXO CONNECTOME — grafo unico che fonde memoria, fatti e note in un solo substrato ===
    public bool EnableNexoConnectome { get; set; } = true;
    public int ConnectomeSpreadingDepth { get; set; } = 3;        // passi di propagazione dell'attivazione
    public double ConnectomeMinEdgeWeight { get; set; } = 0.08;   // sinapsi sotto questo peso non propagano

    // === METACOGNIZIONE UNIFICATA — il cervello osserva se stesso in un solo modello ===
    public bool EnableUnifiedMetacognition { get; set; } = true;

    // === CERVELLO COGNITIVO UNIFICATO — il centro assoluto dell'ecosistema ===
    // Il Cervello mantiene la mappa in tempo reale di ogni componente, supervisiona
    // il sistema in continuo, individua anomalie, prevede criticità, ottimizza
    // autonomamente e adatta il comportamento della piattaforma. Dragon Orchestrator
    // è il suo sistema nervoso: trasporta, sincronizza, distribuisce, esegue.
    public int BrainSupervisionIntervalSeconds { get; set; } = 15;  // battito di supervisione del Cervello
    public bool EnableAutonomousOptimization { get; set; } = true;  // il Cervello ottimizza da solo (cache, memoria)
    public bool EnableAdaptiveBehavior { get; set; } = true;        // il Cervello adatta i propri parametri sui dati misurati
}
