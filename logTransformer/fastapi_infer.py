"""FastAPI inference and root-cause attribution server for LogBERT.

Usage:
    MODEL_DIR=outputs/run1 \
    API_KEY=secret \
    uvicorn fastapi_infer:app --host 0.0.0.0 --port 8000

    # Or using an experiment config directly (reads train.output_dir & data.vocab_path):
    CONFIG_PATH=configs/smoke.py \
    API_KEY=secret \
    uvicorn fastapi_infer:app --host 0.0.0.0 --port 8000
"""
from contextlib import asynccontextmanager
import importlib.util
import os
from pathlib import Path
from typing import List, Optional, Union

from dotenv import load_dotenv
from fastapi import FastAPI, Header, HTTPException, Request
from pydantic import BaseModel, Field
import torch

from logbert.inference import encode_tokens, explain_root_cause, forward_sequences, load_model
from logbert.vocab import DeviceVocab, WordVocab

try:
    from slowapi import Limiter, _rate_limit_exceeded_handler
    from slowapi.errors import RateLimitExceeded
    from slowapi.util import get_remote_address
    HAS_SLOWAPI = True
except ImportError:
    HAS_SLOWAPI = False

load_dotenv()


class _NoOpLimiter:
    def limit(self, _rule: str):
        def decorator(fn):
            return fn
        return decorator


class ForwardRequest(BaseModel):
    input_ids: List[List[int]]
    device_ids: Optional[Union[List[int], List[List[int]]]] = None
    prepend_sos: bool = False
    batch_size: Optional[int] = Field(default=None, ge=1)


class ForwardResponse(BaseModel):
    logits: List[List[float]]
    probs: List[List[float]]
    pred_proba: List[float]
    preds: List[int]
    device_ids: Optional[List[int]] = None
    devices: Optional[List[Optional[str]]] = None


class RootCauseRequest(BaseModel):
    input_ids: Optional[List[List[int]]] = None
    tokens: Optional[List[List[str]]] = None
    device_ids: Optional[Union[List[int], List[List[int]]]] = None
    prepend_sos: Optional[bool] = None
    top_k: Optional[int] = Field(default=10, ge=1)
    aggregate_by_token: bool = True
    return_all_positions: bool = False
    exclude_special_tokens: bool = False
    batch_size: Optional[int] = Field(default=None, ge=1)


class RootCausePosition(BaseModel):
    position: int
    token_id: int
    token: Optional[str] = None
    score: float
    attn_weight: float
    direction_score: float


class RootCauseToken(BaseModel):
    token_id: int
    token: Optional[str] = None
    count: int
    total_score: float
    mean_score: float
    max_score: float


class RootCauseSequenceResult(BaseModel):
    device_id: Optional[int] = None
    device: Optional[str] = None
    pred_label: int
    pred_proba: float
    logits: List[float]
    logit_margin: float
    bias_margin: float
    top_positions: List[RootCausePosition]
    top_tokens: List[RootCauseToken]
    positions: Optional[List[RootCausePosition]] = None


class RootCauseResponse(BaseModel):
    results: List[RootCauseSequenceResult]


def _load_exp_config(config_path: str):
    spec = importlib.util.spec_from_file_location("exp_config", config_path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def _resolve_model_path(model_path: Optional[str], cfg=None) -> Optional[str]:
    if model_path:
        return model_path
    env_path = os.getenv("MODEL_PATH")
    if env_path:
        return env_path
    model_dir = os.getenv("MODEL_DIR")
    if model_dir:
        return str(Path(model_dir) / "model_final.pt")
    if cfg is not None:
        return str(Path(cfg.train.output_dir) / "model_final.pt")
    return None


def _resolve_sidecar_file(
    explicit_path: Optional[str],
    env_name: str,
    model_dir: Optional[str],
    filename: str,
    cfg_path: Optional[str] = None,
) -> Optional[str]:
    if explicit_path is not None:
        return explicit_path or None
    env_val = os.getenv(env_name)
    if env_val:
        return env_val
    if model_dir:
        candidate = Path(model_dir) / filename
        if candidate.is_file():
            return str(candidate)
    if cfg_path and Path(cfg_path).is_file():
        return cfg_path
    return None


def create_app(
    model_path: Optional[str] = None,
    vocab_path: Optional[str] = None,
    device_vocab_path: Optional[str] = None,
    api_key: Optional[str] = None,
    config_path: Optional[str] = None,
) -> FastAPI:
    rate_limit_health = os.getenv("RATE_LIMIT_HEALTH", "60/minute")
    rate_limit_forward = os.getenv("RATE_LIMIT_FORWARD", "100/minute")
    rate_limit_rootcause = os.getenv("RATE_LIMIT_ROOTCAUSE", "100/minute")

    limiter = Limiter(key_func=get_remote_address) if HAS_SLOWAPI else _NoOpLimiter()

    @asynccontextmanager
    async def lifespan(app_instance: FastAPI):
        resolved_key = api_key if api_key is not None else os.getenv("API_KEY")
        if not resolved_key:
            raise RuntimeError("API_KEY environment variable is required")

        resolved_cfg_path = config_path if config_path is not None else os.getenv("CONFIG_PATH")
        exp_cfg = _load_exp_config(resolved_cfg_path) if resolved_cfg_path else None

        resolved_model = _resolve_model_path(model_path, cfg=exp_cfg)
        if not resolved_model:
            raise RuntimeError("MODEL_PATH, MODEL_DIR, or CONFIG_PATH environment variable is required")

        model_dir = os.getenv("MODEL_DIR") or (str(Path(resolved_model).parent) if resolved_model else None)

        device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
        model = load_model(resolved_model, device=device)

        cfg_vocab = exp_cfg.data.vocab_path if exp_cfg is not None else None
        resolved_vocab = _resolve_sidecar_file(vocab_path, "VOCAB_PATH", model_dir, "vocab.pkl", cfg_vocab)
        vocab = WordVocab.load_vocab(resolved_vocab) if resolved_vocab else None

        cfg_dev_vocab = exp_cfg.data.device_vocab_path if exp_cfg is not None else None
        resolved_dev_vocab = _resolve_sidecar_file(
            device_vocab_path, "DEVICE_VOCAB_PATH", model_dir, "dev_vocab.pkl", cfg_dev_vocab
        )
        device_vocab = DeviceVocab.load_vocab(resolved_dev_vocab) if resolved_dev_vocab else None

        app_instance.state.api_key = resolved_key
        app_instance.state.model = model
        app_instance.state.device = device
        app_instance.state.vocab = vocab
        app_instance.state.device_vocab = device_vocab
        yield

    application = FastAPI(title="LogBERT Inference & Root-Cause API", lifespan=lifespan)
    application.state.limiter = limiter
    if HAS_SLOWAPI:
        application.add_exception_handler(RateLimitExceeded, _rate_limit_exceeded_handler)

    def _require_auth_and_model(x_api_key: Optional[str]):
        expected = getattr(application.state, "api_key", None)
        if not expected or x_api_key != expected:
            raise HTTPException(status_code=401, detail="Invalid or missing API key")
        if not hasattr(application.state, "model"):
            raise HTTPException(status_code=503, detail="Model not loaded")

    @application.get("/health")
    @limiter.limit(rate_limit_health)
    async def health(request: Request):
        device = getattr(application.state, "device", None)
        return {
            "status": "ok",
            "model_loaded": hasattr(application.state, "model"),
            "vocab_loaded": getattr(application.state, "vocab", None) is not None,
            "device": str(device) if device is not None else "uninitialized",
        }

    @application.post("/forward", response_model=ForwardResponse)
    @limiter.limit(rate_limit_forward)
    async def forward(request: Request, req: ForwardRequest, x_api_key: Optional[str] = Header(None)):
        _require_auth_and_model(x_api_key)
        try:
            out = forward_sequences(
                model=application.state.model,
                input_ids=req.input_ids,
                device_ids=req.device_ids,
                device_vocab=getattr(application.state, "device_vocab", None),
                prepend_sos=req.prepend_sos,
                batch_size=req.batch_size,
                device=application.state.device,
            )
        except ValueError as exc:
            raise HTTPException(status_code=400, detail=str(exc)) from exc
        return ForwardResponse(**out)

    @application.post("/rootcause", response_model=RootCauseResponse)
    @limiter.limit(rate_limit_rootcause)
    async def rootcause(request: Request, req: RootCauseRequest, x_api_key: Optional[str] = Header(None)):
        _require_auth_and_model(x_api_key)
        if (req.input_ids is None) == (req.tokens is None):
            raise HTTPException(status_code=400, detail="Provide exactly one of 'input_ids' or 'tokens'")

        vocab = getattr(application.state, "vocab", None)
        if req.tokens is not None:
            if vocab is None:
                raise HTTPException(status_code=400, detail="VOCAB_PATH must be configured to accept string tokens")
            seq_ids = encode_tokens(req.tokens, vocab)
            prepend_sos = True if req.prepend_sos is None else req.prepend_sos
        else:
            seq_ids = req.input_ids
            prepend_sos = False if req.prepend_sos is None else req.prepend_sos

        try:
            results = explain_root_cause(
                model=application.state.model,
                input_ids=seq_ids,
                device_ids=req.device_ids,
                vocab=vocab,
                device_vocab=getattr(application.state, "device_vocab", None),
                prepend_sos=prepend_sos,
                top_k=req.top_k,
                aggregate_by_token=req.aggregate_by_token,
                return_all_positions=req.return_all_positions,
                exclude_special_tokens=req.exclude_special_tokens,
                batch_size=req.batch_size,
                device=application.state.device,
            )
        except ValueError as exc:
            raise HTTPException(status_code=400, detail=str(exc)) from exc
        return RootCauseResponse(results=results)

    return application


app = create_app()
