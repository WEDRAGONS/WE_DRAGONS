from fastapi import FastAPI
from fastapi.staticfiles import StaticFiles
from fastapi.responses import FileResponse
import os

from .models import QueryRequest, FinalResponse
from .services import (
    brain_create_plan,
    run_ai_workers,
    synthesize_with_claude,
    refine_with_brain,
    search_and_synthesize_flow
)
from .local_brain import local_brain_instance

# La modalità del Cervello è ora letta da una variabile d'ambiente
BRAIN_MODE_ON_STARTUP = os.getenv("BRAIN_MODE", "api").lower()

def startup_event():
    """Carica il modello del Cervello Locale se la modalità è 'local'."""
    if BRAIN_MODE_ON_STARTUP == "local":
        print("Modalità Cervello Locale rilevata. Avvio caricamento del modello...")
        local_brain_instance.load_model()
    else:
        print(f"Modalità Cervello API rilevata. Il modello locale non verrà caricato.")

app = FastAPI(
    title="Dragon AI V2 - Cervello Comandante",
    description=f"Un sistema cognitivo avanzato. Modalità Cervello all'avvio: {BRAIN_MODE_ON_STARTUP.upper()}",
    version="2.1.0",
    on_startup=[startup_event]
)

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
FRONTEND_DIR = os.path.join(BASE_DIR, '..', 'frontend')
app.mount("/static", StaticFiles(directory=os.path.join(FRONTEND_DIR, "static")), name="static")

@app.get("/", response_class=FileResponse, tags=["UI"])
async def serve_frontend():
    return FileResponse(os.path.join(FRONTEND_DIR, 'index.html'))

@app.post("/api/query", response_model=FinalResponse, tags=["Core"])
async def handle_query(request: QueryRequest):
    api_keys = request.api_keys
    mode = request.mode

    # L'utente può scegliere la modalità del cervello dal frontend
    brain_operation_mode = getattr(api_keys, 'brain_mode', BRAIN_MODE_ON_STARTUP)

    plan = await brain_create_plan(request.query, api_keys.deepseek_brain_api_key, mode, brain_operation_mode)

    synthesized_response = ""
    intermediate_responses = []

    action = plan.get("action")

    if action == "full_pipeline":
        intermediate_responses = await run_ai_workers(request.query, api_keys)
        synthesized_response = await synthesize_with_claude(request.query, intermediate_responses, api_keys.claude_api_key)
    elif action == "search_and_synthesize":
        synthesized_response, intermediate_responses = await search_and_synthesize_flow(request.query, api_keys)
    else:
        synthesized_response = f"Il Cervello ha proposto un piano non valido: {action}"

    final_response = await refine_with_brain(request.query, synthesized_response, api_keys.deepseek_brain_api_key, mode, brain_operation_mode)

    brain_active = brain_operation_mode == "local" or bool(api_keys.deepseek_brain_api_key)

    return FinalResponse(
        synthesized_response=synthesized_response,
        final_response=final_response,
        intermediate_responses=intermediate_responses,
        brain_activated=brain_active
    )
