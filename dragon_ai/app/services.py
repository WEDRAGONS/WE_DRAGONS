import httpx
import asyncio
import json
from typing import List, Optional, Dict, Any
from .config import settings
from .models import AIProviderResponse, APIKeySettings
from tavily import TavilyClient
from .local_brain import local_brain_instance

# Non inizializzare il client qui.
# tavily_client = TavilyClient(api_key=settings.TAVILY_API_KEY)

# ... (Configurazione iniziale, parser, etc. invariati) ...
API_URLS = { "chatgpt": "https://api.openai.com/v1/chat/completions", "claude": "https://api.anthropic.com/v1/messages", "google": "https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent", "deepseek": "https://api.deepseek.com/v1/chat/completions", "deepseek_brain": "https://api.deepseek.com/v1/chat/completions" }
def _parse_openai_deepseek_response(data): return data["choices"][0]["message"]["content"]
def _parse_claude_response(data): return data["content"][0]["text"]
def _parse_google_response(data): return data["candidates"][0]["content"]["parts"][0]["text"]

def _execute_web_search(query: str, api_key: Optional[str]) -> str:
    """Inizializza il client e esegue la ricerca solo quando necessario."""
    key = api_key or settings.TAVILY_API_KEY
    if not key:
        return "Ricerca web non eseguita: chiave API di Tavily non fornita."
    try:
        tavily_client = TavilyClient(api_key=key)
        response = tavily_client.search(query, search_depth="basic")
        return "Risultati web:\n" + "".join([f"- Fonte: {r['url']}\n  Contenuto: {r['content']}\n" for r in response['results']])
    except Exception as e:
        return f"Ricerca web fallita: {e}"

# ... (brain_create_plan e refine_with_brain rimangono invariati) ...
async def brain_create_plan(query: str, brain_api_key: Optional[str], mode: str, brain_mode: str) -> Dict[str, Any]:
    if brain_mode == 'local' and not local_brain_instance.initialized:
        return {"action": "full_pipeline", "reason": "Cervello locale non inizializzato."}
    if brain_mode == 'api' and not (brain_api_key or settings.DEEPSEEK_BRAIN_API_KEY):
        return {"action": "full_pipeline", "reason": "Cervello API non configurato."}
    mode_instruction = "Stile diretto." if mode == 'normal' else "Stile arguto e umoristico."
    planning_prompt = (
        f"Stile: '{mode_instruction}'. Strategia per la query: 'full_pipeline' (generale) o 'search_and_synthesize' (notizie)? "
        "Rispondi SOLO con JSON {'action': '...', 'reason': '...'}.\n"
        f"Query: '{query}'\n\nJSON:"
    )
    if brain_mode == 'local':
        plan_str = await asyncio.to_thread(local_brain_instance.generate, planning_prompt)
        return json.loads(plan_str)
    else: # Modalità API
        key = brain_api_key or settings.DEEPSEEK_BRAIN_API_KEY
        headers = {"Authorization": f"Bearer {key}"}
        json_payload = {"model": "deepseek-chat", "messages": [{"role": "user", "content": planning_prompt}], "response_format": {"type": "json_object"}}
        try:
            async with httpx.AsyncClient() as client:
                response = await client.post(API_URLS["deepseek_brain"], headers=headers, json=json_payload, timeout=30.0)
                response.raise_for_status()
                return json.loads(response.json()["choices"][0]["message"]["content"])
        except Exception as e:
            return {"action": "full_pipeline", "reason": f"Pianificazione API fallita: {e}"}

async def refine_with_brain(query: str, synthesized_response: str, brain_api_key: Optional[str], mode: str, brain_mode: str) -> str:
    if (brain_mode == 'local' and not local_brain_instance.initialized) or \
       (brain_mode == 'api' and not (brain_api_key or settings.DEEPSEEK_BRAIN_API_KEY)):
        return synthesized_response # Fallback
    mode_instruction = "Stile diretto e autorevole." if mode == 'normal' else "Stile arguto e con personalità."
    refinement_prompt = (
        f"Raffina la risposta. Stile: '{mode_instruction}'. Non menzionare la revisione.\n"
        f"Query: '{query}'\n\nTesto da raffinare:\n{synthesized_response}\n\nVersione finale:"
    )
    if brain_mode == 'local':
        return await asyncio.to_thread(local_brain_instance.generate, refinement_prompt)
    else: # Modalità API
        key = brain_api_key or settings.DEEPSEEK_BRAIN_API_KEY
        headers = {"Authorization": f"Bearer {key}"}
        json_payload = {"model": "deepseek-chat", "messages": [{"role": "user", "content": refinement_prompt}]}
        try:
            async with httpx.AsyncClient() as client:
                result = await _call_api(client, "DeepSeek_Brain", API_URLS["deepseek_brain"], headers, json_payload, _parse_openai_deepseek_response, is_critical=True)
                return result.response_text
        except Exception as e:
            print(f"ATTENZIONE: Raffinamento API del Cervello fallito: {e}")
            return synthesized_response

# Aggiorniamo il flusso di ricerca per passare la chiave API
async def search_and_synthesize_flow(query: str, api_keys: APIKeySettings) -> List:
    search_context = _execute_web_search(query, api_keys.tavily_api_key)
    intermediate_responses = await run_ai_workers(query, api_keys, context=search_context)
    synthesized_response = await synthesize_with_claude(query, intermediate_responses, api_keys.claude_api_key)
    return [synthesized_response, intermediate_responses]

# ... (Le altre funzioni _call_*, run_ai_workers, synthesize_with_claude rimangono invariate) ...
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
    provider_name = "ChatGPT"; key = api_key or settings.CHATGPT_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"Authorization": f"Bearer {key}"}; json_payload = {"model": "gpt-4", "messages": [{"role": "user", "content": query}]}
    return await _call_api(client, provider_name, API_URLS["chatgpt"], headers, json_payload, _parse_openai_deepseek_response)

async def _call_claude(client: httpx.AsyncClient, query: str, api_key: Optional[str], is_synthesis: bool = False, synthesis_prompt: str = "") -> AIProviderResponse:
    provider_name = "Claude"; key = api_key or settings.CLAUDE_API_KEY
    if not key:
        if is_synthesis: raise Exception("API key di Claude non fornita per la sintesi.")
        return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"x-api-key": key, "anthropic-version": "2023-06-01"}
    content = synthesis_prompt if is_synthesis else query
    json_payload = {"model": "claude-3-opus-20240229", "max_tokens": 2048, "messages": [{"role": "user", "content": content}]}
    return await _call_api(client, "Claude_Synthesizer" if is_synthesis else provider_name, API_URLS["claude"], headers, json_payload, _parse_claude_response, is_critical=is_synthesis)

async def _call_google(client: httpx.AsyncClient, query: str, api_key: Optional[str]) -> AIProviderResponse:
    provider_name = "Google"; key = api_key or settings.GOOGLE_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    url = f"{API_URLS['google']}?key={key}"; json_payload = {"contents": [{"parts": [{"text": query}]}]}
    return await _call_api(client, provider_name, url, {}, json_payload, _parse_google_response)

async def _call_deepseek(client: httpx.AsyncClient, query: str, api_key: Optional[str]) -> AIProviderResponse:
    provider_name = "DeepSeek"; key = api_key or settings.DEEPSEEK_API_KEY
    if not key: return AIProviderResponse(provider_name=provider_name, response_text="", error="API key non fornita.")
    headers = {"Authorization": f"Bearer {key}"}; json_payload = {"model": "deepseek-chat", "messages": [{"role": "user", "content": query}]}
    return await _call_api(client, provider_name, API_URLS["deepseek"], headers, json_payload, _parse_openai_deepseek_response)

async def run_ai_workers(query: str, api_keys: APIKeySettings, context: Optional[str] = None) -> List[AIProviderResponse]:
    final_query = f"{context}\n\nBasandoti sul contesto, rispondi: {query}" if context else query
    async with httpx.AsyncClient() as client:
        tasks = [
            _call_chatgpt(client, final_query, api_keys.chatgpt_api_key),
            _call_claude(client, final_query, api_keys.claude_api_key),
            _call_google(client, final_query, api_keys.google_api_key),
            _call_deepseek(client, final_query, api_keys.deepseek_api_key),
        ]
        results = await asyncio.gather(*tasks, return_exceptions=True)
        return [res if not isinstance(res, Exception) else AIProviderResponse(provider_name="Sconosciuto", response_text="", error=str(res)) for res in results]

async def synthesize_with_claude(query: str, intermediate_responses: List[AIProviderResponse], claude_api_key: Optional[str]) -> str:
    key = claude_api_key or settings.CLAUDE_API_KEY
    if not key: return "Sintesi non possibile: API key di Claude non fornita."
    valid_responses = [r for r in intermediate_responses if not r.error and r.response_text]
    if not valid_responses: return "Nessuna risposta valida da sintetizzare."
    prompt = f"Query: '{query}'. Risposte:\n" + "".join([f"--- {r.provider_name} ---\n{r.response_text}\n\n" for r in valid_responses]) + "Sintetizza in una risposta coerente."
    try:
        async with httpx.AsyncClient() as client:
            synthesis_result = await _call_claude(client, "", key, is_synthesis=True, synthesis_prompt=prompt)
            return synthesis_result.response_text
    except Exception as e: return f"Errore durante la sintesi: {e}"
