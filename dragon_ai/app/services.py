import httpx
import asyncio
from typing import List, Optional
from .config import settings
from .models import AIProviderResponse, APIKeySettings

API_URLS = {
    "chatgpt": "https://api.openai.com/v1/chat/completions",
    "claude": "https://api.anthropic.com/v1/messages",
    "google": "https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent",
    "deepseek": "https://api.deepseek.com/v1/chat/completions",
    "deepseek_brain": "https://api.deepseek.com/v1/chat/completions",
}

def _parse_openai_deepseek_response(data): return data["choices"][0]["message"]["content"]
def _parse_claude_response(data): return data["content"][0]["text"]
def _parse_google_response(data): return data["candidates"][0]["content"]["parts"][0]["text"]

async def _call_api(client: httpx.AsyncClient, provider_name: str, url: str, headers: dict, json_payload: dict, response_parser, is_critical: bool = False) -> AIProviderResponse:
    try:
        response = await client.post(url, headers=headers, json=json_payload, timeout=60.0)
        response.raise_for_status()
        text = response_parser(response.json())
        return AIProviderResponse(provider_name=provider_name, response_text=text)
    except Exception as e:
        error_message = f"Errore {provider_name}: {str(e)}"
        if is_critical: raise Exception(error_message)
        return AIProviderResponse(provider_name=provider_name, response_text="", error=error_message)

async def _call_chatgpt(client: httpx.AsyncClient, query: str, api_key: Optional[str]) -> AIProviderResponse:
    provider_name = "ChatGPT"
    key = api_key or settings.CHATGPT_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"Authorization": f"Bearer {key}"}
    json_payload = {"model": "gpt-4", "messages": [{"role": "user", "content": query}]}
    return await _call_api(client, provider_name, API_URLS["chatgpt"], headers, json_payload, _parse_openai_deepseek_response)

async def _call_claude(client: httpx.AsyncClient, query: str, api_key: Optional[str], is_synthesis: bool = False, synthesis_prompt: str = "") -> AIProviderResponse:
    provider_name = "Claude"
    key = api_key or settings.CLAUDE_API_KEY
    if not key:
        if is_synthesis: raise Exception("API key di Claude non fornita per la sintesi.")
        return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"x-api-key": key, "anthropic-version": "2023-06-01"}
    content = synthesis_prompt if is_synthesis else query
    json_payload = {"model": "claude-3-opus-20240229", "max_tokens": 2048, "messages": [{"role": "user", "content": content}]}
    return await _call_api(client, "Claude_Synthesizer" if is_synthesis else provider_name, API_URLS["claude"], headers, json_payload, _parse_claude_response, is_critical=is_synthesis)

async def _call_google(client: httpx.AsyncClient, query: str, api_key: Optional[str]) -> AIProviderResponse:
    provider_name = "Google"
    key = api_key or settings.GOOGLE_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    url = f"{API_URLS['google']}?key={key}"
    json_payload = {"contents": [{"parts": [{"text": query}]}]}
    return await _call_api(client, provider_name, url, {}, json_payload, _parse_google_response)

async def _call_deepseek(client: httpx.AsyncClient, query: str, api_key: Optional[str]) -> AIProviderResponse:
    provider_name = "DeepSeek"
    key = api_key or settings.DEEPSEEK_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"Authorization": f"Bearer {key}"}
    json_payload = {"model": "deepseek-chat", "messages": [{"role": "user", "content": query}]}
    return await _call_api(client, provider_name, API_URLS["deepseek"], headers, json_payload, _parse_openai_deepseek_response)

async def run_ai_workers(query: str, api_keys: APIKeySettings) -> List[AIProviderResponse]:
    async with httpx.AsyncClient() as client:
        tasks = [
            _call_chatgpt(client, query, api_keys.chatgpt_api_key),
            _call_claude(client, query, api_keys.claude_api_key),
            _call_google(client, query, api_keys.google_api_key),
            _call_deepseek(client, query, api_keys.deepseek_api_key),
        ]
        results = await asyncio.gather(*tasks, return_exceptions=True)
        return [res if not isinstance(res, Exception) else AIProviderResponse(provider_name="Sconosciuto", response_text="", error=str(res)) for res in results]

async def synthesize_with_claude(query: str, intermediate_responses: List[AIProviderResponse], claude_api_key: Optional[str]) -> str:
    key = claude_api_key or settings.CLAUDE_API_KEY
    if not key: return "Sintesi non possibile: API key di Claude non fornita."
    valid_responses = [r for r in intermediate_responses if not r.error and r.response_text]
    if not valid_responses: return "Nessuna risposta valida da sintetizzare."
    prompt = f"Query: '{query}'\n\nRisposte:\n" + "".join([f"--- {r.provider_name} ---\n{r.response_text}\n\n" for r in valid_responses]) + "Sintetizza in una risposta coerente."
    try:
        async with httpx.AsyncClient() as client:
            synthesis_result = await _call_claude(client, "", key, is_synthesis=True, synthesis_prompt=prompt)
            return synthesis_result.response_text
    except Exception as e: return f"Errore durante la sintesi: {e}"

async def refine_with_brain(query: str, synthesized_response: str, brain_api_key: Optional[str]) -> str:
    key = brain_api_key or settings.DEEPSEEK_BRAIN_API_KEY
    if not key: return synthesized_response
    prompt = f"Query: '{query}'\n\nTesto da raffinare:\n{synthesized_response}\n\nFornisci solo la versione finale perfezionata."
    headers = {"Authorization": f"Bearer {key}"}
    json_payload = {"model": "deepseek-chat", "messages": [{"role": "user", "content": prompt}]}
    try:
        async with httpx.AsyncClient() as client:
            brain_result = await _call_api(client, "DeepSeek_Brain", API_URLS["deepseek_brain"], headers, json_payload, _parse_openai_deepseek_response, is_critical=True)
            return brain_result.response_text
    except Exception as e:
        print(f"ATTENZIONE: Il Cervello ha fallito. Errore: {e}")
        return synthesized_response
