import torch
from transformers import AutoTokenizer, AutoModelForCausalLM
import threading

class LocalBrain:
    _instance = None
    _lock = threading.Lock()

    # Usiamo il pattern Singleton per caricare il modello solo una volta
    def __new__(cls, *args, **kwargs):
        if not cls._instance:
            with cls._lock:
                if not cls._instance:
                    cls._instance = super(LocalBrain, cls).__new__(cls)
        return cls._instance

    def __init__(self):
        # Evita la ri-inizializzazione
        if hasattr(self, 'initialized') and self.initialized:
            return

        self.model_name = "deepseek-ai/DeepSeek-V3.2-Exp"
        self.device = "cuda" if torch.cuda.is_available() else "cpu"
        self.tokenizer = None
        self.model = None
        self.initialized = False
        print(f"Modulo Cervello Locale: Inizializzazione sul dispositivo '{self.device}'.")

    def load_model(self):
        """
        Carica il tokenizer e il modello in memoria.
        Questa operazione richiede molte risorse e tempo.
        """
        if self.initialized:
            print("Modulo Cervello Locale: Modello già caricato.")
            return

        print(f"Modulo Cervello Locale: Inizio caricamento del modello '{self.model_name}'...")
        try:
            self.tokenizer = AutoTokenizer.from_pretrained(self.model_name)
            self.model = AutoModelForCausalLM.from_pretrained(
                self.model_name,
                torch_dtype=torch.bfloat16, # Usa bfloat16 per risparmiare memoria
                device_map=self.device,
                trust_remote_code=True # Necessario per alcuni modelli
            )
            self.initialized = True
            print("Modulo Cervello Locale: Modello caricato con successo.")
        except Exception as e:
            print(f"ERRORE CRITICO: Impossibile caricare il modello del Cervello Locale. Errore: {e}")
            print("L'applicazione potrebbe non funzionare correttamente in modalità 'local'.")
            # In un'applicazione di produzione, qui si potrebbe voler terminare il processo.

    def generate(self, prompt: str) -> str:
        """

        Genera una risposta dal modello locale.
        """
        if not self.initialized or not self.model or not self.tokenizer:
            return "Errore: Il Cervello Locale non è stato inizializzato correttamente."

        print("Modulo Cervello Locale: Generazione di una risposta...")
        try:
            # Prepara l'input per il modello
            inputs = self.tokenizer(prompt, return_tensors="pt").to(self.device)

            # Genera l'output
            outputs = self.model.generate(
                **inputs,
                max_new_tokens=2048,
                do_sample=True,
                temperature=0.7,
                top_p=0.9,
                repetition_penalty=1.1
            )

            # Decodifica e restituisce la risposta
            response_text = self.tokenizer.decode(outputs[0], skip_special_tokens=True)

            # Rimuove il prompt iniziale dalla risposta per pulizia
            if response_text.startswith(prompt):
                response_text = response_text[len(prompt):].strip()

            return response_text
        except Exception as e:
            print(f"Errore durante la generazione del Cervello Locale: {e}")
            return f"Errore di inferenza del Cervello Locale: {e}"

# Istanza Singleton del Cervello Locale
# Il modello non viene caricato qui, ma solo quando viene chiamato esplicitamente `load_model()`
local_brain_instance = LocalBrain()
