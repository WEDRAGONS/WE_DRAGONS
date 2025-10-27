from pydantic import BaseModel
from typing import List, Optional

class APIKeySettings(BaseModel):
    """Modello per la configurazione delle chiavi API."""
    chatgpt_api_key: Optional[str] = None
    claude_api_key: Optional[str] = None
    google_api_key: Optional[str] = None
    deepseek_api_key: Optional[str] = None
    deepseek_brain_api_key: Optional[str] = None

class QueryRequest(BaseModel):
    """Modello per la richiesta in input dall'utente, inclusa la configurazione."""
    query: str
    api_keys: APIKeySettings

class AIProviderResponse(BaseModel):
    """Modello per la risposta di un singolo provider AI."""
    provider_name: str
    response_text: str
    error: Optional[str] = None

class FinalResponse(BaseModel):
    """Modello per la risposta finale inviata all'utente."""
    synthesized_response: str
    final_response: str
    intermediate_responses: List[AIProviderResponse]
    brain_activated: bool
