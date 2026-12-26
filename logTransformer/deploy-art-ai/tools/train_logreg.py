"""Huấn luyện mô hình thử nghiệm Hồi quy logistic và đóng gói thành thư mục mô hình cho AI server.

Thiết lập theo train_logistic_regression.py của báo cáo: MaxAbsScaler + LogisticRegression(tol=0.1, C=1.0),
chọn ngưỡng theo F1 trên 11-20/12/2025, huấn luyện lại trên toàn bộ dữ liệu trước 21/12, đánh giá từ 21/12.
Khác ở đầu vào: báo cáo dùng vector đặc trưng dạng bảng (ml_data_vec.npz), hệ thống khi vận hành chỉ có chuỗi mã khái niệm,
nên ở đây đặc trưng là số lần xuất hiện của từng mã trong cửa sổ. Vì vậy kết quả KHÔNG thay được số trong báo cáo.

    python -I tools/train_logreg.py <thư mục hoặc tệp .pkl>... --out models/logreg-test

Dữ liệu: tệp pickle theo ngày, mỗi cửa sổ (tokens, ts, device, label, templates). Cần: numpy, scipy, scikit-learn, pandas, pytz.
"""
import argparse
import collections
import io
import json
import pickle
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

import numpy as np
from scipy import sparse
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import precision_recall_curve, precision_recall_fscore_support, roc_auc_score
from sklearn.preprocessing import MaxAbsScaler

VN = timezone(timedelta(hours=7))
UNK_ID, SPECIAL_IDS = 1, 5  # phải giống runtimes.py

# File pickle có thể chạy mã khi nạp: chỉ cho phép đúng các lớp dữ liệu ngày cần
ALLOWED_GLOBALS = {("pandas._libs.tslibs.timestamps", "_unpickle_timestamp"), ("pytz", "_p")}
ALLOWED_BUILTINS = {"list", "tuple", "dict", "set", "frozenset", "int", "float", "str", "bool", "bytes"}


class SafeUnpickler(pickle.Unpickler):
    def find_class(self, module, name):
        if (module, name) in ALLOWED_GLOBALS or (module == "builtins" and name in ALLOWED_BUILTINS):
            return super().find_class(module, name)
        raise pickle.UnpicklingError(f"Chặn lớp không được phép: {module}.{name}")


def find_files(paths):
    files = set()
    for p in map(Path, paths):
        files |= set(p.rglob("*.pkl")) if p.is_dir() else {p}
    if not files:
        sys.exit("Không thấy tệp .pkl nào")
    names = collections.Counter(f.name for f in files)
    dup = [n for n, c in names.items() if c > 1]
    if dup:
        sys.exit(f"Trùng tên tệp ngày ở nhiều thư mục, cửa sổ sẽ bị đếm hai lần: {', '.join(sorted(dup)[:5])}")
    return sorted(files, key=lambda f: f.name)


def load(files, vocab_size):
    """Ma trận thưa số lần xuất hiện (cửa sổ x mã), thời điểm và nhãn. Nạp từng ngày để không giữ mọi chuỗi trong bộ nhớ."""
    parts, times, labels = [], [], []
    for f in files:
        windows = SafeUnpickler(io.BytesIO(f.read_bytes())).load()
        rows, cols, counts = [], [], []
        for i, w in enumerate(windows):
            ids = np.asarray(w[0], dtype=np.int64)
            ids = np.where((ids < 0) | (ids >= vocab_size), UNK_ID, ids)
            codes, n = np.unique(ids[(ids >= SPECIAL_IDS) | (ids == UNK_ID)], return_counts=True)
            rows.append(np.full(codes.size, i))
            cols.append(codes)
            counts.append(n)
            times.append(w[1].timestamp())
            labels.append(int(bool(w[3])))
        if windows:
            parts.append(sparse.csr_matrix((np.concatenate(counts).astype(np.float64), (np.concatenate(rows), np.concatenate(cols))),
                                           shape=(len(windows), vocab_size)))
        print(f"  {f.name}: {len(windows)} cửa sổ")
    return sparse.vstack(parts, format="csr"), np.array(times), np.array(labels)


def transform(X, kind):
    X = X.copy()
    if kind == "log1p":
        X.data = np.log1p(X.data)
    elif kind == "binary":
        X.data[:] = 1
    return X


def fit(X, y, tol):
    scaler = MaxAbsScaler().fit(X)
    clf = LogisticRegression(tol=tol, C=1.0, max_iter=1000).fit(scaler.transform(X), y)
    print(f"Hồi quy logistic dừng sau {clf.n_iter_[0]} vòng lặp (tol={tol})")
    return scaler, clf


def best_threshold(y, p):
    precision, recall, thresholds = precision_recall_curve(y, p)
    f1 = 2 * precision * recall / np.maximum(precision + recall, 1e-12)
    return float(thresholds[np.argmax(f1[:-1])])


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("data", nargs="+")
    ap.add_argument("--out", required=True, help="thư mục mô hình, ví dụ models/logreg-test")
    ap.add_argument("--vocab-size", type=int, default=8120, help="số mã của từ điển đang dùng")
    ap.add_argument("--dictionary-version", default="v1")
    ap.add_argument("--transform", choices=["count", "log1p", "binary"], default="log1p")
    ap.add_argument("--tol", type=float, default=0.1, help="dung sai hội tụ; 0.1 theo báo cáo, 0.001 để huấn luyện đến khi hội tụ")
    ap.add_argument("--val-start", default="2025-12-11", help="mốc giờ VN")
    ap.add_argument("--test-start", default="2025-12-21", help="mốc giờ VN")
    ap.add_argument("--min-support", type=int, default=20, help="số cửa sổ tối thiểu để giữ một mã trong concept_stats.json")
    args = ap.parse_args()

    val_start, test_start = (datetime.fromisoformat(s).replace(tzinfo=VN).timestamp() for s in (args.val_start, args.test_start))
    raw, t, y = load(find_files(args.data), args.vocab_size)
    X = transform(raw, args.transform)
    fit_part, val, test = t < val_start, (t >= val_start) & (t < test_start), t >= test_start
    train = t < test_start
    for name, mask in (("huấn luyện", fit_part), ("chọn ngưỡng", val), ("kiểm thử", test)):
        if len(set(y[mask])) < 2:
            sys.exit(f"Tập {name} rỗng hoặc chỉ có một lớp nhãn: kiểm tra lại dữ liệu và các mốc thời gian")
        span = [datetime.fromtimestamp(v, VN).strftime("%d/%m/%Y %H:%M") for v in (t[mask].min(), t[mask].max())]
        print(f"Tập {name}: {span[0]} - {span[1]}, {mask.sum()} cửa sổ, tỉ lệ sự cố {y[mask].mean():.4f}")

    scaler, clf = fit(X[fit_part], y[fit_part], args.tol)
    threshold = best_threshold(y[val], clf.predict_proba(scaler.transform(X[val]))[:, 1])
    scaler, clf = fit(X[train], y[train], args.tol)
    p = clf.predict_proba(scaler.transform(X[test]))[:, 1]
    precision, recall, f1, _ = precision_recall_fscore_support(y[test], p >= threshold, average="binary", zero_division=0)
    metrics = {"precision": precision, "recall": recall, "f1": f1, "auc_roc": roc_auc_score(y[test], p)}
    metrics = {k: round(float(v), 4) for k, v in metrics.items()}
    print(f"Ngưỡng {threshold:.4f}; kết quả trên tập kiểm thử: {metrics}")

    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    coef, intercept, scale = clf.coef_[0], clf.intercept_, 1 / scaler.scale_
    np.savez(out / "model.npz", coef=coef, intercept=intercept, scale=scale)

    # P(sự cố | mã) chỉ tính trên phần trước mốc chọn ngưỡng, để nhãn của tập đánh giá không lọt vào gợi ý
    seen = (raw[fit_part] > 0).astype(np.int64)
    n_all, n_pos = np.asarray(seen.sum(axis=0)).ravel(), np.asarray(seen[y[fit_part] == 1].sum(axis=0)).ravel()
    stats = {str(i): round(float(n_pos[i] / n_all[i]), 4) for i in np.flatnonzero(n_all >= args.min_support) if i >= SPECIAL_IDS}
    (out / "concept_stats.json").write_text(json.dumps(stats, indent=0), encoding="utf-8")

    first, last = (datetime.fromtimestamp(v, VN).strftime("%d/%m/%Y") for v in (t[train].min(), t[train].max()))
    manifest = {
        "type": "logreg", "weights": "model.npz", "vocab_size": args.vocab_size, "dictionary_version": args.dictionary_version,
        "description": f"Hồi quy logistic thử nghiệm trên số lần xuất hiện mã khái niệm, huấn luyện {first} - {last}",
        "features": {"transform": args.transform}, "recommended_threshold": round(threshold, 4), "metrics": metrics,
    }
    (out / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")

    # Đối chiếu: tính lại bằng đúng công thức của AI server từ tệp vừa ghi
    with np.load(out / "model.npz", allow_pickle=False) as saved:
        z = X[test] @ (saved["coef"] * saved["scale"]) + saved["intercept"][0]
    if not np.allclose(1 / (1 + np.exp(-z)), p, atol=1e-8):
        sys.exit("LỖI: tệp xuất ra cho kết quả khác mô hình vừa huấn luyện")
    print(f"Đã ghi {out} ({len(stats)} mã có thống kê); kết quả từ tệp khớp mô hình vừa huấn luyện")


if __name__ == "__main__":
    main()
