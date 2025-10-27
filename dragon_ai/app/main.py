from fastapi import FastAPI
from fastapi.staticfiles import StaticFiles
from fastapi.responses import FileResponse
import os

from .models import QueryRequest, FinalResponse
from .services import run_ai_workers, synthesize_with_claude, refine_with_brain

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
FRONTEND_DIR = os.path.join(BASE_DIR, '..', 'frontend')

app = FastAPI(
    title="Dragon AI",
    description="Il cervello più potente - 5 IA in 1.",
    version="1.1.0"
)

app.mount("/static", StaticFiles(directory=os.path.join(FRONTEND_DIR, "static")), name="static")

@app.get("/", response_class=FileResponse, tags=["UI"])
async def serve_frontend():
    """Serve il file index.html del frontend."""
    return FileResponse(os.path.join(FRONTEND_DIR, 'index.html'))

@app.post("/api/query", response_model=FinalResponse, tags=["Core"])
async def handle_query(request: QueryRequest):
    """
    Riceve una query e le chiavi API, le elabora attraverso il pipeline di IA
    e restituisce una risposta finale.
    """
    api_keys = request.api_keys

    # Step 1: Eseguire tutti gli AI worker in parallelo
    intermediate_responses = await run_ai_workers(request.query, api_keys)

    # Step 2: Sintetizzare le risposte usando Claude
    synthesized_response = await synthesize_with_claude(request.query, intermediate_responses, api_keys.claude_api_key)

    # Step 3: Finalizzazione con il Cervello (se la chiave è fornita)
    brain_mode = bool(api_keys.deepseek_brain_api_key)

    if brain_mode:
        final_response = await refine_with_brain(request.query, synthesized_response, api_keys.deepseek_brain_api_key)
    else:
        final_response = synthesized_response

    return FinalResponse(
        synthesized_response=synthesized_response,
        final_response=final_response,
        intermediate_responses=intermediate_responses,
        brain_activated=brain_mode
    )
