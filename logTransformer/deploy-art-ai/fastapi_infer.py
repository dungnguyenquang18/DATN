import hashlib
import os
from pathlib import Path
from typing import List

import torch
from fastapi import FastAPI, HTTPException, Request, Header
from pydantic import BaseModel
from slowapi import Limiter, _rate_limit_exceeded_handler
from slowapi.util import get_remote_address
from slowapi.errors import RateLimitExceeded

from model_architecture.hf import LogBertForSequenceClassification
from dotenv import load_dotenv

load_dotenv()

API_KEY = os.getenv("API_KEY")
if not API_KEY:
    raise RuntimeError("API_KEY environment variable is required")

# Rate limit configuration from environment variables
RATE_LIMIT_HEALTH = os.getenv("RATE_LIMIT_HEALTH", "60/minute")
RATE_LIMIT_FORWARD = os.getenv("RATE_LIMIT_FORWARD", "100/minute")

# Initialize rate limiter
limiter = Limiter(key_func=get_remote_address)
app = FastAPI()
app.state.limiter = limiter
app.add_exception_handler(RateLimitExceeded, _rate_limit_exceeded_handler)

class ForwardRequest(BaseModel):
    input_ids: List[List[int]]
    device_ids: List[List[int]]

class ForwardResponse(BaseModel):
    logits: List[List[float]]

def _weights_file(model_dir: str):
    """Tệp trọng số trong thư mục mô hình (HuggingFace: model.safetensors hoặc pytorch_model.bin)."""
    for name in ("model.safetensors", "pytorch_model.bin"):
        p = Path(model_dir) / name
        if p.is_file():
            return p
    return None

def _sha256_prefix(path: Path, n: int = 12) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()[:n]

# /health báo thêm tên tệp trọng số, mã băm rút gọn và kích thước từ điển để BE đối chiếu với bản ghi phiên bản (NFR03).
# Chỉ lộ tên tệp, không lộ đường dẫn.
@app.get("/health")
@limiter.limit(RATE_LIMIT_HEALTH)
async def health(request: Request):
    return {
        "status": "ok",
        "model_loaded": hasattr(app.state, "model"),
        "model_file": getattr(app.state, "model_file", None),
        "model_sha256": getattr(app.state, "model_sha256", None),
        "vocab_size": getattr(app.state, "vocab_size", None),
    }

@app.on_event("startup")
async def startup_event():
    model_dir = os.getenv("MODEL_DIR")
    if not model_dir:
        raise RuntimeError("MODEL_DIR env is required")
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    model = LogBertForSequenceClassification.from_pretrained(model_dir)
    model.eval()
    model.to(device)
    app.state.model = model
    app.state.device = device
    weights = _weights_file(model_dir)
    app.state.model_file = weights.name if weights else None
    app.state.model_sha256 = _sha256_prefix(weights) if weights else None
    app.state.vocab_size = int(getattr(model.config, "vocab_size", 0)) or None

@app.post("/forward", response_model=ForwardResponse)
@limiter.limit(RATE_LIMIT_FORWARD)
async def forward(request: Request, req: ForwardRequest, x_api_key: str = Header(None)):
    # Verify API key
    if x_api_key != API_KEY:
        raise HTTPException(status_code=401, detail="Invalid or missing API key")
    
    if not hasattr(app.state, "model"):
        raise HTTPException(status_code=503, detail="Model not loaded")
    device = app.state.device
    if len(req.input_ids) != len(req.device_ids):
        raise HTTPException(status_code=400, detail="input_ids and device_ids must have same batch size")
    input_ids = torch.tensor(req.input_ids, dtype=torch.long, device=device)
    device_ids = torch.tensor(req.device_ids, dtype=torch.long, device=device)
    with torch.no_grad():
        out = app.state.model(input_ids=input_ids, device_ids=device_ids)
        logits = out.logits.detach().cpu().tolist()
    return ForwardResponse(logits=logits)
