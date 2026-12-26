"""Huấn luyện mô hình cho một hệ thống bất kỳ từ bộ dữ liệu của prepare_logs.py và đóng gói cho AI server.

    python tools/train_site.py prepared/bgl --target detect --dictionary-version bgl-v1 --out models/bgl-detect

--target   detect: thiết bị đang có sự cố trong cửa sổ;  predict: sẽ có sự cố sau 5-20 phút (bài toán của báo cáo)

Đầu ra là thư mục mô hình loại logreg kèm dictionary.json nên nhận được log thô.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from scipy import sparse
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import average_precision_score, precision_recall_fscore_support, roc_auc_score
from sklearn.preprocessing import MaxAbsScaler

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from log_parser import SPECIALS  # noqa: E402
from tools.train_logreg import best_threshold, transform  # noqa: E402


def fit(X, y):
    """Khác train_logreg.py ở tol: 0.1 của báo cáo làm bộ tối ưu dừng khi trọng số gần như chưa học trên một số bộ dữ liệu."""
    scaler = MaxAbsScaler().fit(X)
    return scaler, LogisticRegression(C=1.0, tol=1e-3, max_iter=500).fit(scaler.transform(X), y)


class Prepared:
    def __init__(self, folder, target):
        folder = Path(folder)
        with np.load(folder / "windows.npz", allow_pickle=False) as z:
            X = sparse.csr_matrix((z["data"].astype(np.float64), z["indices"], z["indptr"]), shape=z["shape"])
            t, y = z["ts"], z["y_now" if target == "detect" else "y"]
        known = y >= 0
        self.raw, self.t, self.y = X[known], t[known], y[known].astype(int)
        self.meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
        self.dictionary = json.loads((folder / "dictionary.json").read_text(encoding="utf-8"))
        self.train = self.t < self.meta["val_start"]
        self.test = self.t >= self.meta["test_start"]
        self.val = ~self.train & ~self.test


class SiteModel:
    """Một trọng số cho mỗi mã trên log1p(số lần xuất hiện), đúng công thức của LogRegRuntime."""

    def __init__(self, raw, y):
        scaler, clf = fit(transform(raw, "log1p"), y)
        self.coef, self.intercept, self.scale = clf.coef_[0], float(clf.intercept_[0]), 1 / scaler.scale_

    def proba(self, raw):
        return 1 / (1 + np.exp(-(transform(raw, "log1p") @ (self.coef * self.scale) + self.intercept)))


def score(y, p, threshold=None):
    if len(set(y)) < 2:
        return None
    out = {"auc_roc": roc_auc_score(y, p), "auc_pr": average_precision_score(y, p), "positive_rate": y.mean()}
    if threshold is not None:
        out["precision"], out["recall"], out["f1"], _ = precision_recall_fscore_support(y, p >= threshold, average="binary", zero_division=0)
    return {k: round(float(v), 4) for k, v in out.items()}


def export(model, data, threshold, metrics, args):
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    np.savez(out / "model.npz", coef=model.coef, intercept=np.array([model.intercept]), scale=model.scale)
    (out / "dictionary.json").write_text(json.dumps(data.dictionary, ensure_ascii=False, indent=0), encoding="utf-8")
    # P(sự cố | mã) chỉ tính trên phần huấn luyện
    seen, positive = (data.raw[data.train] > 0).astype(np.int64), data.y[data.train] == 1
    n_all, n_pos = (np.asarray(m.sum(axis=0)).ravel() for m in (seen, seen[positive]))
    stats = {str(i): round(float(n_pos[i] / n_all[i]), 4) for i in np.flatnonzero(n_all >= args.min_support) if i >= len(SPECIALS)}
    (out / "concept_stats.json").write_text(json.dumps(stats, indent=0), encoding="utf-8")
    task = "phát hiện sự cố đang diễn ra trong cửa sổ 15 phút" if args.target == "detect" else "dự báo sự cố sau 5-20 phút"
    manifest = {
        "type": "logreg", "weights": "model.npz", "vocab_size": len(data.dictionary), "dictionary_version": args.dictionary_version,
        "description": f"Hồi quy logistic, {task}; nguồn {data.meta['format']}", "features": {"transform": "log1p"},
        "recommended_threshold": round(threshold, 4), "metrics": {k: metrics[k] for k in ("precision", "recall", "f1", "auc_roc")},
    }
    (out / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("prepared")
    ap.add_argument("--out", required=True)
    ap.add_argument("--target", choices=["detect", "predict"], default="detect")
    ap.add_argument("--dictionary-version", required=True, help="tên phiên bản khi nhập dictionary.json vào hệ thống")
    ap.add_argument("--min-support", type=int, default=20)
    args = ap.parse_args()

    data = Prepared(args.prepared, args.target)
    for name, m in (("huấn luyện", data.train), ("kiểm định", data.val), ("kiểm thử", data.test)):
        if len(set(data.y[m])) < 2:
            sys.exit(f"Tập {name} chỉ có một lớp nhãn: cần thêm dữ liệu có sự cố")
        print(f"Tập {name}: {m.sum()} cửa sổ, tỉ lệ sự cố {data.y[m].mean():.2%}")
    model = SiteModel(data.raw[data.train], data.y[data.train])
    threshold = best_threshold(data.y[data.val], model.proba(data.raw[data.val]))
    metrics = score(data.y[data.test], model.proba(data.raw[data.test]), threshold)
    print(f"Ngưỡng {threshold:.4f} (chọn trên tập kiểm định). Tập kiểm thử: {metrics}")
    export(model, data, threshold, metrics, args)
    print(f"Đã ghi {args.out}")


if __name__ == "__main__":
    main()
