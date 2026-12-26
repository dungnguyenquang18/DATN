#!/usr/bin/env bash
# Chạy trên VPS: ./run.sh <image-tag> [app|worker]     (mặc định app)
#  app    = App (API + hub + trang admin)                  -> docker-compose.test.yml
#  worker = Runner (cron suy luận) + Simulator             -> docker-compose.worker.yml
#           (SIM_REPLICAS=0 trong .env: chỉ chạy Runner, dùng cho server thật)
#  - nạp image từ file .tar.gz (nếu có), khởi động bằng docker compose, chờ khỏe, dọn image cũ
#  - lỗi => tự quay về tag trước đó (nếu có) và thoát mã 1
#  - rollback thủ công: ./run.sh <tag-cũ> [vai-trò]   (image cũ vẫn còn trên máy)
set -euo pipefail
cd "$(dirname "$0")"

TAG="${1:?Cách dùng: ./run.sh <image-tag> [app|worker]}"
ROLE="${2:-app}"

case "$ROLE" in
  app)
    PROJECT=art-be-test;   FILE=docker-compose.test.yml
    IMGS="art-be-app"
    CONTAINERS="art-be-app"
    DIRS="data/uploads data/job-logs data/app-logs"
    SUFFIX="" ;;
  worker)
    PROJECT=art-be-worker; FILE=docker-compose.worker.yml
    IMGS="art-be-runner art-be-sim"
    CONTAINERS="art-be-runner art-be-sim"
    DIRS="data/job-logs data/runner-logs data/simulator"
    SUFFIX=".worker" ;;
  *) echo "Vai trò không hợp lệ: $ROLE (app|worker)"; exit 1 ;;
esac
# -p cố định tên project để không đụng container/project khác trên VPS
COMPOSE="docker compose -p $PROJECT -f $FILE"
CUR_FILE=".current_tag$SUFFIX"
PREV_FILE=".previous_tag$SUFFIX"

[ -f .env ] || { echo "Thiếu file .env trong $(pwd) (xem BE/.env.example)"; exit 1; }
# shellcheck disable=SC2086
mkdir -p $DIRS

env_get() { grep -E "^$1=" .env | tail -n1 | cut -d= -f2- | tr -d '\r' || true; }
APP_PORT="$(env_get APP_PORT)";  APP_PORT="${APP_PORT:-8080}"
SIM_PORT="$(env_get SIM_PORT)";  SIM_PORT="${SIM_PORT:-5200}"
SIM_REPLICAS="$(env_get SIM_REPLICAS)"; SIM_REPLICAS="${SIM_REPLICAS:-1}"
case "$SIM_REPLICAS" in 0|1) ;; *) echo "SIM_REPLICAS chỉ nhận 0 hoặc 1 (đang là '$SIM_REPLICAS')"; exit 1 ;; esac
if [ "$ROLE" = "worker" ]; then
  if [ "$SIM_REPLICAS" = 0 ]; then
    IMGS="art-be-runner"
    rm -f art-be-sim-*.tar.gz   # CI luôn gửi kèm image Simulator
  else
    for k in SIM_BACKEND_URL SIM_UI_USER SIM_UI_PASSWORD; do
      [ -n "$(env_get "$k")" ] || { echo "Thiếu $k trong .env (không cần Simulator thì đặt SIM_REPLICAS=0)"; exit 1; }
    done
  fi
fi
PREV_TAG="$(cat "$CUR_FILE" 2>/dev/null || true)"

load_image() {            # $1 = tên image
  local f="$1-$TAG.tar.gz"
  if [ -f "$f" ]; then
    echo ">> docker load $f"
    gunzip -c "$f" | docker load
    rm -f "$f"
  fi
  docker image inspect "$1:$TAG" >/dev/null 2>&1 || { echo "Không có image $1:$TAG (thiếu $f)"; exit 1; }
}

start() {                 # $1 = tag
  export IMAGE_TAG="$1"
  $COMPOSE up -d
}

wait_healthy() {
  if [ "$ROLE" = "app" ]; then
    echo ">> Chờ http://127.0.0.1:${APP_PORT}/health ..."
    for _ in $(seq 1 40); do
      # 200 = Healthy hoặc Degraded (AI server tạm tắt vẫn tính là chạy được); 503 = DB/Redis lỗi
      if LAST_ERR="$(curl -fsS -m 5 "http://127.0.0.1:${APP_PORT}/health" 2>&1 >/dev/null)"; then return 0; fi
      sleep 3
    done
    echo "!! curl cuối: ${LAST_ERR:-không có}"
    return 1
  fi
  if [ "$SIM_REPLICAS" = 0 ]; then
    echo ">> Chờ runner (không chạy Simulator) ..."
    for _ in $(seq 1 12); do
      sleep 10
      # không khởi động lại lần nào trong 10 giây vừa rồi
      now="$(docker inspect -f '{{.State.Status}} {{.RestartCount}} {{.State.StartedAt}}' art-be-runner 2>/dev/null || true)"
      if [ "${now%% *}" = "running" ] && [ "$now" = "${last:-}" ]; then return 0; fi
      last="$now"
    done
    echo "!! trạng thái runner: ${last:-không có}"
    return 1
  fi
  # worker: simulator trả trang chủ và runner đang chạy ổn định (không bị restart liên tục)
  echo ">> Chờ simulator http://127.0.0.1:${SIM_PORT}/healthz và runner ..."
  for _ in $(seq 1 40); do
    if LAST_ERR="$(curl -fsS -m 5 "http://127.0.0.1:${SIM_PORT}/healthz" 2>&1 >/dev/null)"; then
      sleep 10
      if [ "$(docker inspect -f '{{.State.Status}}' art-be-runner 2>/dev/null)" = "running" ] && \
         [ "$(docker inspect -f '{{.State.Status}}' art-be-sim 2>/dev/null)" = "running" ]; then return 0; fi
    fi
    sleep 3
  done
  echo "!! curl cuối: ${LAST_ERR:-không có}"
  echo "!! trạng thái: runner=$(docker inspect -f '{{.State.Status}}' art-be-runner 2>&1) sim=$(docker inspect -f '{{.State.Status}}' art-be-sim 2>&1) cổng=$(docker port art-be-sim 2>&1 | tr -s '[:space:]' ' ') SIM_PORT=${SIM_PORT}"
  return 1
}

# An toàn: nếu đã có container trùng tên nhưng thuộc project khác thì dừng hẳn, KHÔNG đụng vào nó
for c in $CONTAINERS; do
  owner="$(docker inspect -f '{{index .Config.Labels "com.docker.compose.project"}}' "$c" 2>/dev/null || true)"
  if docker inspect "$c" >/dev/null 2>&1 && [ "$owner" != "$PROJECT" ]; then
    echo "Container '$c' đã tồn tại nhưng thuộc project '${owner:-(không phải compose)}' (cần '$PROJECT')."
    echo "Script không tự dừng/xóa nó. Tự xử lý rồi chạy lại, ví dụ: docker rm -f $c  (chỉ khi chắc chắn đó là container ART cũ)"
    exit 1
  fi
done

for img in $IMGS; do load_image "$img"; done
start "$TAG"

if wait_healthy; then
  echo "$TAG" > "$CUR_FILE"
  if [ -n "$PREV_TAG" ] && [ "$PREV_TAG" != "$TAG" ]; then echo "$PREV_TAG" > "$PREV_FILE"; fi
  # giữ lại tag đang chạy và tag trước đó để rollback, xóa phần còn lại
  KEEP="$TAG|$PREV_TAG"
  for img in $IMGS; do
    docker images "$img" --format '{{.Tag}}' | grep -Ev "^(${KEEP})$" | xargs -r -I{} docker rmi "$img:{}" || true
  done
  echo "BUILD SUCCESS - đã triển khai $ROLE tag $TAG"
  exit 0
fi

echo "!! Không đạt trạng thái khỏe sau 120 giây. Log gần nhất:"
$COMPOSE logs --tail 60 || true
if [ -n "$PREV_TAG" ] && [ "$PREV_TAG" != "$TAG" ]; then
  ok=1
  for img in $IMGS; do docker image inspect "$img:$PREV_TAG" >/dev/null 2>&1 || ok=0; done
  if [ "$ok" = 1 ]; then echo ">> Quay về tag trước: $PREV_TAG"; start "$PREV_TAG" || true; fi
fi
echo "BUILD FAILED - $ROLE tag $TAG"
exit 1
