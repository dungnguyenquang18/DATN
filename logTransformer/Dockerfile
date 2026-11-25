# syntax=docker/dockerfile:1
FROM python:3.12-slim

ARG TORCH_INDEX_URL=https://download.pytorch.org/whl/cpu
ARG MODEL_SRC=outputs/run1

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PIP_NO_CACHE_DIR=1 \
    MODEL_DIR=/app/model \
    API_KEY=changeme \
    PORT=8000

WORKDIR /app

# Install PyTorch (CPU by default for cross-env portability; pass TORCH_INDEX_URL for CUDA)
RUN pip install --no-cache-dir --index-url "${TORCH_INDEX_URL}" torch

COPY requirements-serve.txt /app/requirements-serve.txt
RUN pip install --no-cache-dir -r /app/requirements-serve.txt

# Copy inference code and model artifacts (model_final.pt, vocab.pkl, dev_vocab.pkl)
COPY logbert /app/logbert
COPY fastapi_infer.py /app/fastapi_infer.py
COPY ${MODEL_SRC}/ /app/model/

RUN useradd --create-home --shell /bin/bash appuser \
    && chown -R appuser:appuser /app
USER appuser

EXPOSE 8000

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD python -c "import os, urllib.request; urllib.request.urlopen(f'http://127.0.0.1:{os.getenv(\"PORT\", \"8000\")}/health').read()"

CMD ["sh", "-c", "uvicorn fastapi_infer:app --host 0.0.0.0 --port ${PORT:-8000}"]
