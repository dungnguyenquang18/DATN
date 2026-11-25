#!/usr/bin/env bash
# Build & chạy thử LogBERT API bằng Docker ngay tại máy dev.
#   bash docker_run.sh
#
# Ghi đè bằng biến môi trường (đều có mặc định):
#   PORT=8080 MODEL_SRC=outputs/run2 IMAGE=logbert-api:test bash docker_run.sh
#   API_KEY=key-cua-ban RATE_LIMIT_FORWARD=200/minute bash docker_run.sh
set -euo pipefail

cd "$(dirname "$0")"

IMAGE="${IMAGE:-logbert-api:local}"
CONTAINER="${CONTAINER:-logbert-api}"
PORT="${PORT:-8000}"
API_KEY="${API_KEY:-thay-bang-secret-key-cua-ban}"
MODEL_SRC="${MODEL_SRC:-outputs/run1}"
HEALTH_TIMEOUT="${HEALTH_TIMEOUT:-60}"   # giây, chờ model load xong
RATE_LIMIT_HEALTH="${RATE_LIMIT_HEALTH:-60/minute}"
RATE_LIMIT_FORWARD="${RATE_LIMIT_FORWARD:-100/minute}"
RATE_LIMIT_ROOTCAUSE="${RATE_LIMIT_ROOTCAUSE:-100/minute}"

say() { printf '\n[%s] %s\n' "$1" "$2"; }
die() { printf '\nERROR: %s\n' "$1" >&2; exit 1; }

port_in_use() {
  command -v ss >/dev/null 2>&1 || return 1
  ss -ltn 2>/dev/null | grep -qE ":${PORT}\b"
}

# --- Bước 1: kiểm tra điều kiện (fail trong 1s thay vì sau vài phút tải torch) ---
say "1/6" "Kiểm tra điều kiện..."
command -v docker >/dev/null 2>&1 || die "Không tìm thấy 'docker' trong PATH."
docker info >/dev/null 2>&1 || die "Docker daemon không chạy (thử: sudo systemctl start docker)."
[ -f Dockerfile ] || die "Không thấy Dockerfile — script phải nằm ở repo root logTransformer/."
[ -f requirements-serve.txt ] || die "Thiếu requirements-serve.txt (Dockerfile COPY file này)."
[ -d "$MODEL_SRC" ] || die "Không thấy thư mục model '$MODEL_SRC' (đặt lại bằng MODEL_SRC=...)."
[ -f "$MODEL_SRC/model_final.pt" ] || die "'$MODEL_SRC/model_final.pt' không tồn tại."
# vocab.pkl / dev_vocab.pkl là sidecar TUỲ CHỌN: API vẫn khởi động và /forward vẫn
# chạy khi thiếu chúng (chỉ /rootcause dạng 'tokens' cần vocab, giải mã device_ids
# cần dev_vocab). Nên chỉ cảnh báo, không chặn build.
[ -f "$MODEL_SRC/vocab.pkl" ] || printf 'CẢNH BÁO: thiếu %s/vocab.pkl — endpoint /rootcause dạng "tokens" sẽ trả 400.\n' "$MODEL_SRC" >&2
[ -f "$MODEL_SRC/dev_vocab.pkl" ] || printf 'CẢNH BÁO: thiếu %s/dev_vocab.pkl — sẽ không giải mã được device_ids thành IP.\n' "$MODEL_SRC" >&2
[ -n "$API_KEY" ] || die "API_KEY rỗng."

# --- Bước 2: dọn container cũ TRƯỚC khi kiểm tra port ---
# (nếu không, lần chạy thứ hai sẽ chết vì container cũ của chính nó đang giữ port)
say "2/6" "Dọn container cũ tên '${CONTAINER}' (nếu có)..."
docker rm -f "$CONTAINER" >/dev/null 2>&1 || true

port_in_use && die "Port ${PORT} đang bị tiến trình khác chiếm. Chạy lại với PORT=<port khác>."

# --- Bước 3: build ---
say "3/6" "Build image '${IMAGE}' từ MODEL_SRC='${MODEL_SRC}' (lần đầu tải torch CPU, vài phút)..."
# Không pipe output để vẫn thấy tiến độ tải torch; chỉ thêm gợi ý nếu fail.
docker build -t "$IMAGE" --build-arg "MODEL_SRC=${MODEL_SRC}" . || {
  printf '\nERROR: build thất bại.\n' >&2
  printf 'Gợi ý: nếu lỗi là "failed to calculate checksum ... not found", thư mục\n' >&2
  printf "  '%s' nhiều khả năng bị .dockerignore loại khỏi build context. Kiểm tra .dockerignore.\n" "$MODEL_SRC" >&2
  exit 1
}

# --- Bước 4: run ---
say "4/6" "Chạy container (port ${PORT} -> 8000)..."
docker run -d \
  --name "$CONTAINER" \
  -p "${PORT}:8000" \
  -e "API_KEY=${API_KEY}" \
  -e "RATE_LIMIT_HEALTH=${RATE_LIMIT_HEALTH}" \
  -e "RATE_LIMIT_FORWARD=${RATE_LIMIT_FORWARD}" \
  -e "RATE_LIMIT_ROOTCAUSE=${RATE_LIMIT_ROOTCAUSE}" \
  "$IMAGE" >/dev/null

# --- Bước 5: chờ /health ---
say "5/6" "Chờ API sẵn sàng (tối đa ${HEALTH_TIMEOUT}s)..."
ready=0
for _ in $(seq 1 "$HEALTH_TIMEOUT"); do
  case "$(docker inspect -f '{{.State.Running}}' "$CONTAINER" 2>/dev/null || echo false)" in
    true) ;;
    *)
      printf '\nContainer đã thoát. 50 dòng log cuối:\n' >&2
      docker logs --tail 50 "$CONTAINER" >&2 || true
      exit 1
      ;;
  esac
  body="$(curl -fsS "http://127.0.0.1:${PORT}/health" 2>/dev/null || true)"
  if printf '%s' "$body" | grep -qE '"model_loaded"[[:space:]]*:[[:space:]]*true'; then
    ready=1
    printf '%s\n' "$body"
    break
  fi
  sleep 1
done

if [ "$ready" -ne 1 ]; then
  printf '\nERROR: /health chưa báo model_loaded=true sau %ss.\n50 dòng log cuối:\n' "$HEALTH_TIMEOUT" >&2
  docker logs --tail 50 "$CONTAINER" >&2 || true
  exit 1
fi

# --- Bước 6: hướng dẫn gọi thử ---
BASE="http://127.0.0.1:${PORT}"
say "6/6" "API đang chạy. Gọi thử:"
cat <<EOF

  # Health check
  curl ${BASE}/health

  # Dự đoán bất thường
  curl -X POST ${BASE}/forward \\
    -H "Content-Type: application/json" \\
    -H "x-api-key: ${API_KEY}" \\
    -d '{"input_ids": [[3623, 4122, 3623], [3623, 8069]], "device_ids": [2, 3], "prepend_sos": true}'

  # Phân tích Root Cause (chuỗi log template thô)
  curl -X POST ${BASE}/rootcause \\
    -H "Content-Type: application/json" \\
    -H "x-api-key: ${API_KEY}" \\
    -d '{"tokens": [["190 TIME DEVICE mgd PID <*> USER used <*> client to run command CMD"]], "top_k": 5}'

Quản lý:
  docker logs -f ${CONTAINER}
  docker stop ${CONTAINER}      # khởi động lại: docker start ${CONTAINER}

Khi hài lòng, publish lên Docker Hub:
  docker tag ${IMAGE} dungnq57/logbert-api:latest
  docker login -u dungnq57
  docker push dungnq57/logbert-api:latest
EOF
