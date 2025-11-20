from pydantic_settings import BaseSettings, SettingsConfigDict
from typing import Optional

class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_file='.env', env_file_encoding='utf-8', extra='ignore')

    # Chiavi API
    CHATGPT_API_KEY: Optional[str] = None
    CLAUDE_API_KEY: Optional[str] = None
    GOOGLE_API_KEY: Optional[str] = None
    DEEPSEEK_API_KEY: Optional[str] = None
    DEEPSEEK_BRAIN_API_KEY: Optional[str] = None # Usata in modalità 'api'
    TAVILY_API_KEY: Optional[str] = None

    # Modalità del Cervello (default: 'api')
    BRAIN_MODE: str = "api"

settings = Settings()
