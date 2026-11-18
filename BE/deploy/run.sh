#!/usr/bin/env bash
# Chạy trên VPS: ./run.sh <image-tag>
#  - nạp image từ file .tar.gz (nếu có), khởi động bằng docker compose, chờ /health, dọn image cũ
#  - lỗi => tự quay về tag trước đó (nếu có) và thoát mã 1
#  - rollback thủ công: ./run.sh <tag-cũ>   (image cũ vẫn còn trên máy)
set -euo pipefail
cd "$(dirname "$0")"

TAG="${1:?Cách dùng: ./run.sh <image-tag>}"
# -p cố định tên project để không đụng container/project khác trên VPS
COMPOSE="docker compose -p art-be-test -f docker-compose.test.yml"
APP_IMG=art-be-app
RUNNER_IMG=art-be-runner

[ -f .env ] || { echo "Thiếu file .env trong $(pwd) (xem BE/.env.example)"; exit 1; }
mkdir -p data/uploads data/job-logs data/app-logs data/runner-logs

APP_PORT="$(grep -E '^APP_PORT=' .env | tail -n1 | cut -d= -f2- || true)"
APP_PORT="${APP_PORT:-8080}"
PREV_TAG="$(cat .current_tag 2>/dev/null || true)"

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
  echo ">> Chờ http://localhost:${APP_PORT}/health ..."
  for _ in $(seq 1 40); do
    # 200 = Healthy hoặc Degraded (AI server tạm tắt vẫn tính là chạy được); 503 = DB/Redis lỗi
    if curl -fsS -m 5 "http://localhost:${APP_PORT}/health" >/dev/null 2>&1; then return 0; fi
    sleep 3
  done
  return 1
}

load_image "$APP_IMG"
load_image "$RUNNER_IMG"
start "$TAG"

if wait_healthy; then
  echo "$TAG" > .current_tag
  [ -n "$PREV_TAG" ] && [ "$PREV_TAG" != "$TAG" ] && echo "$PREV_TAG" > .previous_tag
  # giữ lại tag đang chạy và tag trước đó để rollback, xóa phần còn lại
  KEEP="$TAG|$PREV_TAG"
  for img in "$APP_IMG" "$RUNNER_IMG"; do
    docker images "$img" --format '{{.Tag}}' | grep -Ev "^(${KEEP})$" | xargs -r -I{} docker rmi "$img:{}" || true
  done
  docker image prune -f >/dev/null || true
  echo "BUILD SUCCESS - đã triển khai tag $TAG"
  exit 0
fi

echo "!! /health không đạt sau 120 giây. Log gần nhất:"
$COMPOSE logs --tail 60 || true
if [ -n "$PREV_TAG" ] && [ "$PREV_TAG" != "$TAG" ] && docker image inspect "$APP_IMG:$PREV_TAG" >/dev/null 2>&1; then
  echo ">> Quay về tag trước: $PREV_TAG"
  start "$PREV_TAG" || true
fi
echo "BUILD FAILED - tag $TAG"
exit 1
