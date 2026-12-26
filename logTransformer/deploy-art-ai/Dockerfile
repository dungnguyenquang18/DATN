# Lớp mỏng trên image AI server đang chạy: giữ nguyên kiến trúc mô hình, thư viện và lệnh chạy,
# chỉ thay phần API bằng bản quản lý được nhiều mô hình (xem README.md).
ARG BASE_IMAGE=dungnq57/logbert-fastapi-full:v1.1.4
FROM ${BASE_IMAGE}
RUN python -c "import numpy" 2>/dev/null || pip install --no-cache-dir numpy
COPY fastapi_infer.py model_registry.py runtimes.py log_parser.py /app/
