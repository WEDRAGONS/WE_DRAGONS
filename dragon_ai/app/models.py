from pydantic import BaseModel
from typing import List, Optional

class APIKeySettings(BaseModel):
    chatgpt_api_key: Optional[str] = None
    claude_api_key: Optional[str] = None
    google_api_key: Optional[str] = None
    deepseek_api_key: Optional[str] = None
    deepseek_brain_api_key: Optional[str] = None
    tavily_api_key: Optional[str] = None

class QueryRequest(BaseModel):
    query: str
    api_keys: APIKeySettings
    mode: str = 'normal'
    brain_mode: str = 'api' # Valore di default se non fornito

class AIProviderResponse(BaseModel):
    provider_name: str
    response_text: str
    error: Optional[str] = None

class FinalResponse(BaseModel):
    synthesized_response: str
    final_response: str
    intermediate_responses: List[AIProviderResponse]
    brain_activated: bool
