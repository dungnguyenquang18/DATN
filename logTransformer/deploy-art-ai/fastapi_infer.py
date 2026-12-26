"""AI server: dự báo sự cố từ chuỗi mã khái niệm, đổi mô hình khi đang chạy.

Biến môi trường:
    API_KEY      bắt buộc
    MODELS_DIR   thư mục chứa nhiều mô hình, mỗi mô hình một thư mục con (bật quản lý mô hình từ xa)
    MODEL_DIR    một mô hình cố định, thường dựng sẵn trong image. Không đặt MODELS_DIR thì chỉ chạy mô hình này;
                 có MODELS_DIR thì nó được liệt kê cùng các mô hình khác
    MODEL_NAME   mô hình nạp lúc khởi động khi dùng MODELS_DIR, mặc định là mô hình ở MODEL_DIR
                 (BE sẽ tự yêu cầu nạp bản đang kích hoạt ở đầu chu kỳ)
"""
import logging
import os
import tempfile
import threading
from dataclasses import dataclass
from pathlib import Path
from typing import Any, List, Optional

from dotenv import load_dotenv
from fastapi import FastAPI, Header, HTTPException, Request
from fastapi.concurrency import run_in_threadpool
from pydantic import BaseModel, Field
from slowapi import Limiter, _rate_limit_exceeded_handler
from slowapi.errors import RateLimitExceeded
from slowapi.util import get_remote_address

from model_registry import (ModelEntry, ModelExists, ModelInvalid, ModelNotFound, ModelRegistry, read_concept_stats, read_entry)
from log_parser import UNK_ID, LogParser
from runtimes import load_runtime

load_dotenv()
logger = logging.getLogger("uvicorn.error")

API_KEY = os.getenv("API_KEY")
if not API_KEY:
    raise RuntimeError("API_KEY environment variable is required")

RATE_LIMIT_HEALTH = os.getenv("RATE_LIMIT_HEALTH", "60/minute")
RATE_LIMIT_FORWARD = os.getenv("RATE_LIMIT_FORWARD", "100/minute")
RATE_LIMIT_ADMIN = os.getenv("RATE_LIMIT_ADMIN", "60/minute")
RATE_LIMIT_PARSE = os.getenv("RATE_LIMIT_PARSE", "1200/minute")
MAX_PARSE_MESSAGES = 5000
MAX_UPLOAD_BYTES = int(os.getenv("MAX_UPLOAD_MB", "300")) << 20

limiter = Limiter(key_func=get_remote_address)
# Không mở /docs, /redoc, /openapi.json: người ngoài không cần biết AI server có API gì
app = FastAPI(docs_url=None, redoc_url=None, openapi_url=None)
app.state.limiter = limiter
app.add_exception_handler(RateLimitExceeded, _rate_limit_exceeded_handler)


@dataclass(frozen=True)
class Loaded:
    """Mô hình đang phục vụ. Thay cả đối tượng một lần nên request đang chạy không bao giờ thấy trạng thái nửa vời."""
    runtime: Any
    model_name: Optional[str]
    model_type: str
    model_file: str
    model_sha256: str


class ForwardRequest(BaseModel):
    input_ids: List[List[int]]
    device_ids: List[List[int]]
    # Tên mô hình BE mong đợi; khác bản đang nạp thì trả 409 để một chu kỳ không trộn kết quả của hai mô hình
    model: Optional[str] = None


class ForwardResponse(BaseModel):
    logits: List[List[float]]


class RawMessage(BaseModel):
    message: str
    severity: Optional[int] = Field(default=None, ge=0, le=7)


class ParseRequest(BaseModel):
    messages: List[RawMessage] = Field(max_length=MAX_PARSE_MESSAGES)


_load_lock = threading.Lock()


def _registry() -> Optional[ModelRegistry]:
    return getattr(app.state, "registry", None)


def _loaded() -> Optional[Loaded]:
    return getattr(app.state, "loaded", None)


def _load(entry: ModelEntry, name: Optional[str]) -> Loaded:
    sha = entry.sha256
    return Loaded(load_runtime(entry), name, entry.type, entry.weights.name, sha)


def _require_key(x_api_key: Optional[str]) -> None:
    if x_api_key != API_KEY:
        raise HTTPException(status_code=401, detail="Invalid or missing API key")


def _require_entry(name: str) -> ModelEntry:
    registry = _registry()
    if registry is None:
        raise HTTPException(status_code=501, detail="AI server chưa bật quản lý mô hình (đặt MODELS_DIR)")
    try:
        return registry.get(name)
    except ModelNotFound as exc:
        raise HTTPException(status_code=404, detail=str(exc)) from exc
    except ModelInvalid as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc


def _status() -> dict:
    cur = _loaded()
    return {
        "status": "ok",
        "model_loaded": cur is not None,
        "registry": _registry() is not None,
        "model_name": cur.model_name if cur else None,
        "model_type": cur.model_type if cur else None,
        "model_file": cur.model_file if cur else None,
        "model_sha256": cur.model_sha256 if cur else None,
        "vocab_size": cur.runtime.vocab_size if cur else None,
        "device": str(cur.runtime.device) if cur else None,
    }


# /health cho BE đối chiếu với bản ghi phiên bản đang kích hoạt (NFR03). Không có khóa thì chỉ biết server còn sống.
@app.get("/health")
@limiter.limit(RATE_LIMIT_HEALTH)
async def health(request: Request, x_api_key: str = Header(None)):
    status = _status()
    return status if x_api_key == API_KEY else {k: status[k] for k in ("status", "model_loaded")}


@app.on_event("startup")
async def startup_event():
    models_dir = os.getenv("MODELS_DIR")
    model_dir = os.getenv("MODEL_DIR")
    app.state.registry = ModelRegistry(Path(models_dir), Path(model_dir) if model_dir else None) if models_dir else None
    app.state.loaded = None

    if app.state.registry is None:
        if not model_dir:
            raise RuntimeError("MODELS_DIR or MODEL_DIR env is required")
        app.state.loaded = _load(read_entry(Path(model_dir)), None)
        return

    # Có kho mô hình: lỗi lúc nạp không làm sập server, quản trị viên vẫn chọn được bản khác
    builtin = app.state.registry.builtin
    name = os.getenv("MODEL_NAME") or (builtin.name if builtin else None)
    if name:
        try:
            app.state.loaded = _load(app.state.registry.get(name), name)
        except (ModelInvalid, ModelNotFound) as exc:
            logger.error("Không nạp được mô hình mặc định '%s': %s", name, exc)


@app.post("/forward", response_model=ForwardResponse)
@limiter.limit(RATE_LIMIT_FORWARD)
async def forward(request: Request, req: ForwardRequest, x_api_key: str = Header(None)):
    _require_key(x_api_key)
    cur = _loaded()
    if cur is None:
        raise HTTPException(status_code=503, detail="Model not loaded")
    if req.model is not None and cur.model_name is not None and req.model != cur.model_name:
        raise HTTPException(status_code=409, detail=f"AI server đang chạy '{cur.model_name}', không phải '{req.model}'")
    if len(req.input_ids) != len(req.device_ids):
        raise HTTPException(status_code=400, detail="input_ids and device_ids must have same batch size")
    return ForwardResponse(logits=cur.runtime.forward(req.input_ids, req.device_ids))


@app.get("/models")
@limiter.limit(RATE_LIMIT_ADMIN)
def list_models(request: Request, x_api_key: str = Header(None)):
    _require_key(x_api_key)
    registry = _registry()
    if registry is None:
        raise HTTPException(status_code=501, detail="AI server chưa bật quản lý mô hình (đặt MODELS_DIR)")
    cur = _loaded()
    return {"active": cur.model_name if cur else None, "models": registry.describe_all()}


@app.get("/models/{name}/concept-stats")
@limiter.limit(RATE_LIMIT_ADMIN)
def concept_stats(request: Request, name: str, x_api_key: str = Header(None)):
    _require_key(x_api_key)
    try:
        return read_concept_stats(_require_entry(name))
    except ModelInvalid as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc


_parsers = {}  # (đường dẫn, thời điểm sửa, kích thước) -> LogParser


@app.post("/models/{name}/parse")
@limiter.limit(RATE_LIMIT_PARSE)
def parse_logs(request: Request, name: str, req: ParseRequest, x_api_key: str = Header(None)):
    """Đổi log thô thành mã khái niệm theo từ điển đi kèm mô hình; mẫu lạ hoặc mô hình không có từ điển -> [UNK]."""
    _require_key(x_api_key)
    path = _require_entry(name).dictionary_path
    if path is None:
        return {"concepts": [UNK_ID] * len(req.messages)}
    st = path.stat()
    key = (str(path), st.st_mtime_ns, st.st_size)
    parser = _parsers.get(key)
    if parser is None:
        try:
            parser = LogParser.load(path)
        except ValueError as exc:
            raise HTTPException(status_code=422, detail=f"dictionary.json không hợp lệ: {exc}") from exc
        for old in [k for k in _parsers if k[0] == key[0]]:
            _parsers.pop(old, None)
        _parsers[key] = parser
    return {"concepts": [parser.concept(m.message, m.severity) for m in req.messages]}


@app.put("/models/{name}")
@limiter.limit(RATE_LIMIT_ADMIN)
async def upload_model(request: Request, name: str, x_api_key: str = Header(None)):
    """Thêm mô hình vào kho. Nội dung request là tệp zip chứa các tệp của mô hình; nạp thử đạt mới lưu."""
    _require_key(x_api_key)
    registry = _registry()
    if registry is None:
        raise HTTPException(status_code=501, detail="AI server chưa bật quản lý mô hình (đặt MODELS_DIR)")
    with tempfile.TemporaryDirectory() as folder:
        archive, size = Path(folder) / "model.zip", 0
        with open(archive, "wb") as f:
            async for chunk in request.stream():
                size += len(chunk)
                if size > MAX_UPLOAD_BYTES:
                    raise HTTPException(status_code=413, detail=f"Mô hình vượt quá {MAX_UPLOAD_BYTES >> 20} MB")
                f.write(chunk)

        def add():
            with _load_lock:
                return registry.add(name, archive, MAX_UPLOAD_BYTES, load_runtime).describe()
        try:
            return await run_in_threadpool(add)
        except ModelInvalid as exc:
            raise HTTPException(status_code=422, detail=str(exc)) from exc
        except ModelExists as exc:
            raise HTTPException(status_code=409, detail=str(exc)) from exc
        except OSError as exc:
            logger.exception("Không lưu được mô hình '%s'", name)
            raise HTTPException(status_code=500, detail="AI server không ghi được vào MODELS_DIR (thư mục gắn chỉ đọc hoặc hết dung lượng)") from exc


@app.post("/models/{name}/check")
@limiter.limit(RATE_LIMIT_ADMIN)
def check_model(request: Request, name: str, x_api_key: str = Header(None)):
    """Nạp thử và chạy một chuỗi ngắn, không thay mô hình đang phục vụ."""
    _require_key(x_api_key)
    entry = _require_entry(name)
    with _load_lock:
        try:
            load_runtime(entry)
        except ModelInvalid as exc:
            raise HTTPException(status_code=422, detail=str(exc)) from exc
    return entry.describe()


@app.post("/models/{name}/load")
@limiter.limit(RATE_LIMIT_ADMIN)
def load_model(request: Request, name: str, x_api_key: str = Header(None)):
    """Nạp mô hình rồi mới thay bản đang phục vụ; nạp lỗi thì bản cũ vẫn chạy."""
    _require_key(x_api_key)
    entry = _require_entry(name)
    with _load_lock:
        cur = _loaded()
        try:
            if cur is None or cur.model_name != name or cur.model_sha256 != entry.sha256:
                app.state.loaded = _load(entry, name)
                logger.info("Đã chuyển sang mô hình '%s' (%s)", name, entry.type)
        except ModelInvalid as exc:
            raise HTTPException(status_code=422, detail=str(exc)) from exc
        return _status()
