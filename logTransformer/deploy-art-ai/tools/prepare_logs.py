"""Đưa log của một hệ thống về bộ dữ liệu chuẩn chung để huấn luyện và đánh giá.

    python tools/prepare_logs.py BGL.zip --format bgl --out prepared/bgl
    python tools/prepare_logs.py router.log --format syslog --incidents su_co.csv --out prepared/cong-ty-x
    python tools/prepare_logs.py noc-data/train noc-data/valid noc-data/test_org --format noc-pkl --vocab noc-data/vocab.pkl --out prepared/juniper

Đầu vào: tệp văn bản, .gz hoặc .zip. --incidents là CSV "device,ts" (giây Unix hoặc ISO 8601) khi nhãn không nằm trong log;
không có nhãn vẫn chạy được (tạo từ điển và cửa sổ để dùng với mô hình chung).
Kết quả:
    dictionary.json  mẫu log, vị trí = mã khái niệm; khai phá CHỈ trên phần huấn luyện (trừ khi --refresh-dictionary)
    windows.npz      số lần xuất hiện từng mã trong mỗi cửa sổ, thời điểm, thiết bị, nhãn
    meta.json        nguồn, mốc chia tập, thống kê
Cửa sổ 15 phút, bước 5 phút; có hai nhãn:
    y      dự báo: thiết bị có sự cố trong (τ + 5, τ + 20] phút, giống báo cáo
    y_now  phát hiện: thiết bị có sự cố ngay trong cửa sổ (τ - 15, τ]; -1 = không biết
"""
import argparse
import csv
import gzip
import io
import json
import pickle
import sys
import zipfile
from array import array
from datetime import datetime, timezone
from pathlib import Path

import numpy as np
from scipy import sparse

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from log_parser import ADAPTERS, UNK_ID, LogParser, mine_dictionary, normalize  # noqa: E402
from tools.train_logreg import SafeUnpickler, find_files, load as load_noc  # noqa: E402

SLOT = 300  # giây
WINDOW_SLOTS, LABEL_FROM, LABEL_TO = 3, 2, 4  # cửa sổ = 3 khoảng 5 phút; nhãn = khoảng +2 đến +4


def read_lines(path: Path):
    def text(f):
        return io.TextIOWrapper(f, encoding="utf-8", errors="replace")
    if path.suffix == ".zip":
        with zipfile.ZipFile(path) as z:
            for name in z.namelist():
                if name.lower().endswith((".log", ".txt", ".jsonl", ".csv")):
                    with z.open(name) as f:
                        yield from text(f)
    else:
        with (gzip.open(path, "rb") if path.suffix == ".gz" else open(path, "rb")) as f:
            yield from text(f)


def read_incidents(path, devices):
    out = []
    with open(path, encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            try:
                ts = float(row["ts"])
            except ValueError:
                t = datetime.fromisoformat(row["ts"].replace("Z", "+00:00"))
                ts = (t if t.tzinfo else t.replace(tzinfo=timezone.utc)).timestamp()
            if row["device"] in devices:
                out.append((devices[row["device"]], ts))
    return out


def slot_of(ts):
    """Khoảng 5 phút (s-1, s]*300 chứa thời điểm ts."""
    return np.ceil(np.asarray(ts) / SLOT).astype(np.int64)


def build_windows(dev, ts, concept, incidents, n_concepts):
    """Cửa sổ kết thúc ở khoảng s gồm sự kiện của các khoảng s-2, s-1, s. Chỉ giữ cửa sổ có log và đã đủ dữ liệu để biết nhãn."""
    slot = slot_of(ts)
    base = slot.min()
    span = int(slot.max() - base) + 10

    def key(d, s):
        return d.astype(np.int64) * span + (s - base)

    keys = np.concatenate([key(dev, slot + k) for k in range(WINDOW_SLOTS)])
    windows, rows = np.unique(keys, return_inverse=True)
    X = sparse.csr_matrix((np.ones(rows.size, dtype=np.float32), (rows, np.tile(concept, WINDOW_SLOTS))), shape=(windows.size, n_concepts))
    w_dev, w_slot = windows // span, windows % span + base
    y, y_now = np.zeros(windows.size, dtype=np.int8), np.zeros(windows.size, dtype=np.int8)
    if len(incidents):
        i_dev, i_ts = (np.array(v) for v in zip(*incidents))
        bad = np.unique(key(i_dev, slot_of(i_ts)))
        for k in range(LABEL_FROM, LABEL_TO + 1):
            y |= np.isin(windows + k, bad)
        for k in range(WINDOW_SLOTS):
            y_now |= np.isin(windows - k, bad)
    known = w_slot + LABEL_TO <= slot.max()
    return X[known], w_slot[known] * SLOT, w_dev[known], y[known], y_now[known]


def split_points(ts, fractions):
    """Mốc chia theo thời gian, làm tròn về đầu ngày UTC."""
    lo, hi = float(np.min(ts)), float(np.max(ts))
    return [round((lo + (hi - lo) * f) / 86400) * 86400 for f in np.cumsum(fractions)[:2]]


def prepare_text(args):
    parse = ADAPTERS[args.format]
    devices, dev, ts, inc = {}, array("i"), array("d"), []
    texts, text_id = {}, array("i")  # mỗi thông điệp chuẩn hóa lưu một lần
    bad = 0
    for path in map(Path, args.data):
        for line in read_lines(path):
            r = parse(line)
            if r is None:
                bad += 1
                continue
            d = devices.setdefault(r.device, len(devices))
            dev.append(d)
            ts.append(r.ts)
            text_id.append(texts.setdefault(normalize(r.message, r.severity), len(texts)))
            if r.incident:
                inc.append((d, r.ts))
    if not ts:
        sys.exit("Không đọc được dòng nào: kiểm tra lại --format")
    dev, ts, text_id = np.array(dev), np.array(ts), np.array(text_id)
    if args.incidents:
        inc += read_incidents(args.incidents, devices)
    print(f"{ts.size} dòng, {bad} dòng không đọc được, {len(devices)} thiết bị, {len(texts)} thông điệp khác nhau sau chuẩn hóa")

    val_start, test_start = split_points(ts, args.split)
    lines = list(texts)
    seen = np.unique(text_id if args.refresh_dictionary else text_id[ts < val_start])
    dictionary = mine_dictionary([lines[i] for i in seen])
    parser = LogParser(dictionary)
    concept_of = np.array([parser._match(t) for t in lines])
    concept = concept_of[text_id]
    for name, m in (("huấn luyện", ts < val_start), ("kiểm định", (ts >= val_start) & (ts < test_start)), ("kiểm thử", ts >= test_start)):
        print(f"  tập {name}: {m.sum()} dòng, [UNK] {np.mean(concept[m] == UNK_ID):.2%}")
    X, t, d, y, y_now = build_windows(dev, ts, concept, inc, len(dictionary))
    return dictionary, X, t, d, y, y_now, list(devices), (val_start, test_start), {"lines": int(ts.size), "unparsed": bad}


class _Stub:
    def __init__(self, *a, **k):
        pass

    def __setstate__(self, state):
        self.state = state


class _VocabUnpickler(pickle.Unpickler):
    """vocab.pkl tham chiếu lớp của mã huấn luyện: thay bằng lớp rỗng, không nạp mã nào."""

    def find_class(self, module, name):
        if (module, name) in {("collections", "Counter"), ("collections", "OrderedDict"), ("collections", "defaultdict")}:
            return super().find_class(module, name)
        return type(name, (_Stub,), {})


def prepare_noc(args):
    """Dữ liệu đã tiền xử lý của báo cáo: đã có mã khái niệm, cửa sổ và nhãn; chỉ đổi định dạng."""
    with open(args.vocab, "rb") as f:
        dictionary = [str(t) for t in _VocabUnpickler(f).load().state["itos"]]
    files = find_files(args.data)
    X, t, y = load_noc(files, len(dictionary))
    d = np.array([int(w[2]) for f in files for w in SafeUnpickler(io.BytesIO(f.read_bytes())).load()])
    # Nhãn của cửa sổ kết thúc trước đó 20 phút chính là "có sự cố trong (τ - 15, τ]"
    label = dict(zip(zip(d.tolist(), np.rint(t).astype(np.int64).tolist()), y.tolist()))
    y_now = np.array([label.get((a, b - LABEL_TO * SLOT), -1) for a, b in zip(d.tolist(), np.rint(t).astype(np.int64).tolist())], dtype=np.int8)
    vn = 7 * 3600
    points = tuple(datetime.fromisoformat(s).replace(tzinfo=timezone.utc).timestamp() - vn for s in ("2025-12-11", "2025-12-21"))
    names = [str(v) for v in range(int(d.max()) + 1)]
    return dictionary, X.astype(np.float32), t, d, y, y_now, names, points, {}


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("data", nargs="+")
    ap.add_argument("--format", required=True, choices=[*ADAPTERS, "noc-pkl"])
    ap.add_argument("--out", required=True)
    ap.add_argument("--incidents")
    ap.add_argument("--vocab", help="vocab.pkl, chỉ dùng với noc-pkl")
    ap.add_argument("--refresh-dictionary", action="store_true",
                    help="khai phá trên toàn bộ log, mô phỏng việc cập nhật từ điển thường xuyên (không dùng nhãn)")
    ap.add_argument("--split", type=float, nargs=3, default=[0.5, 0.25, 0.25], help="tỉ lệ thời gian huấn luyện, kiểm định, kiểm thử")
    args = ap.parse_args()
    if args.format == "noc-pkl" and not args.vocab:
        ap.error("noc-pkl cần --vocab")

    dictionary, X, t, d, y, y_now, names, (val_start, test_start), extra = (prepare_noc if args.format == "noc-pkl" else prepare_text)(args)
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    (out / "dictionary.json").write_text(json.dumps(dictionary, ensure_ascii=False, indent=0), encoding="utf-8")
    np.savez_compressed(out / "windows.npz", data=X.data, indices=X.indices, indptr=X.indptr, shape=X.shape, ts=t, device=d, y=y.astype(np.int8), y_now=y_now)
    meta = {"format": args.format, "val_start": val_start, "test_start": test_start, "concepts": len(dictionary), "devices": len(names),
            "windows": int(X.shape[0]), "positive_rate": float(np.mean(y)), "device_names": names, **extra}
    (out / "meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Đã ghi {out}: {len(dictionary)} mã, {X.shape[0]} cửa sổ, tỉ lệ sự cố {np.mean(y):.2%}")


if __name__ == "__main__":
    main()
