"""Cắt một đoạn log thô thành tệp phát lại cho Simulator (chế độ Log thô).

    python tools/export_sim_raw.py BGL.zip --format bgl --start 2005-12-12 --days 3 --out ../../BE/ART.Simulator/data/sim-bgl.json.gz

Mỗi thiết bị thành các đoạn 5 phút liên tiếp, giữ nguyên nội dung dòng log. Nhãn của đoạn: thiết bị có sự cố trong
cửa sổ 15 phút kết thúc tại đoạn đó (chỉ để Simulator hiển thị, không gửi lên hệ thống). Nên chọn --start sau phần dữ
liệu đã dùng để huấn luyện.
"""
import argparse
import gzip
import json
import sys
from collections import defaultdict
from datetime import datetime, timezone
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from log_parser import ADAPTERS  # noqa: E402
from tools.prepare_logs import SLOT, WINDOW_SLOTS, read_incidents, read_lines, slot_of  # noqa: E402


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("data", nargs="+")
    ap.add_argument("--format", required=True, choices=list(ADAPTERS))
    ap.add_argument("--out", required=True)
    ap.add_argument("--start", required=True, help="ngày bắt đầu (UTC), ví dụ 2005-12-12")
    ap.add_argument("--days", type=float, default=2)
    ap.add_argument("--devices", type=int, default=30, help="số thiết bị nhiều log nhất được giữ lại")
    ap.add_argument("--incidents", help="CSV device,ts khi nhãn không nằm trong log")
    ap.add_argument("--first-ext", type=int, default=100001, help="mã thiết bị nguồn đầu tiên, tránh trùng thiết bị đã có")
    args = ap.parse_args()

    t0 = datetime.fromisoformat(args.start).replace(tzinfo=timezone.utc).timestamp()
    first, last = int(t0 // SLOT) + 1, int((t0 + args.days * 86400) // SLOT)
    logs, bad = defaultdict(lambda: defaultdict(list)), defaultdict(set)
    parse = ADAPTERS[args.format]
    for path in map(Path, args.data):
        for line in read_lines(path):
            r = parse(line)
            if r is None:
                continue
            s = int(slot_of(r.ts))
            if first <= s <= last:
                logs[r.device][s].append((r.ts, r.severity, r.message))
            if r.incident:
                bad[r.device].add(s)
    if not logs:
        sys.exit("Không có dòng log nào trong khoảng thời gian đã chọn")
    if args.incidents:
        for name, ts in read_incidents(args.incidents, {d: d for d in logs}):
            bad[name].add(int(slot_of(ts)))

    keep = sorted(sorted(logs), key=lambda d: -len(logs[d]))[:args.devices]
    devices = []
    for i, name in enumerate(sorted(keep)):
        chunks = []
        for s in range(first, last + 1):
            rows = sorted(logs[name].get(s, []), key=lambda r: r[0])
            chunks.append({"t": datetime.fromtimestamp(s * SLOT, timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
                           "m": [{"t": m} if sev is None else {"s": sev, "t": m} for _, sev, m in rows],
                           "y": int(any(s - k in bad[name] for k in range(WINDOW_SLOTS)))})
        devices.append({"ext": args.first_ext + i, "ip": name, "chunks": chunks})

    Path(args.out).parent.mkdir(parents=True, exist_ok=True)
    with gzip.open(args.out, "wt", encoding="utf-8") as f:
        json.dump({"source": f"{args.format} {args.start}", "stepMinutes": 5, "devices": devices}, f, ensure_ascii=False, separators=(",", ":"))
    everything = [c for d in devices for c in d["chunks"]]
    print(f"Đã ghi {args.out}: {len(devices)} thiết bị, {len(everything)} đoạn, {sum(len(c['m']) for c in everything)} dòng log, "
          f"{sum(c['y'] for c in everything)} đoạn có sự cố")


if __name__ == "__main__":
    main()
