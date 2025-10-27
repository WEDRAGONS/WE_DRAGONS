from pydantic_settings import BaseSettings, SettingsConfigDict
from typing import Optional

class Settings(BaseSettings):
    # Modello per caricare le variabili d'ambiente in modo sicuro
    model_config = SettingsConfigDict(env_file='.env', env_file_encoding='utf-8', extra='ignore')

    # Chiavi API per i modelli AI Worker
    CHATGPT_API_KEY: Optional[str] = None
    CLAUDE_API_KEY: Optional[str] = None
    GOOGLE_API_KEY: Optional[str] = None
    DEEPSEEK_API_KEY: Optional[str] = None

    # Chiave API per il modello Cervello (opzionale)
    DEEPSEEK_BRAIN_API_KEY: Optional[str] = None

# Istanza globale delle impostazioni
settings = Settings()
