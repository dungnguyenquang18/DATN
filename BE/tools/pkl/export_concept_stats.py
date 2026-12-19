"""
Sinh concept_stats.json: xác suất có điều kiện P(Sự cố | mã khái niệm) cho phần gợi ý nguyên nhân (RCA).

  P(Y=1 | t) = số cửa sổ có nhãn sự cố chứa mã t / số cửa sổ chứa mã t

Chỉ dùng TẬP HUẤN LUYỆN (mặc định thư mục train: 21/11 - 10/12/2025), KHÔNG dùng tập kiểm định hay kiểm thử,
để nhãn của tập đánh giá không lọt vào gợi ý nguyên nhân. Mã có ít hơn --min-support cửa sổ bị bỏ (ước lượng nhiễu).

Cách chạy:
  python -I export_concept_stats.py <thư mục train> <file ra concept_stats.json> [--min-support 20]

File pickle có thể chạy mã khi nạp, nên script chỉ cho phép đúng các lớp mà file ngày của dataset cần
(Timestamp của pandas và pytz) và các kiểu dựng sẵn; gặp lớp khác sẽ dừng. Vẫn nên chạy trong môi trường cách ly.
Cần: pandas, pytz.
"""
import argparse
import collections
import glob
import io
import json
import os
import pickle
import sys

ALLOWED_GLOBALS = {
    ("pandas._libs.tslibs.timestamps", "_unpickle_timestamp"),
    ("pytz", "_p"),
}
ALLOWED_BUILTINS = {"list", "tuple", "dict", "set", "frozenset", "int", "float", "str", "bool", "bytes"}


class SafeUnpickler(pickle.Unpickler):
    def find_class(self, module, name):
        if (module, name) in ALLOWED_GLOBALS or (module == "builtins" and name in ALLOWED_BUILTINS):
            return super().find_class(module, name)
        raise pickle.UnpicklingError(f"Chặn lớp không được phép: {module}.{name}")


def main():
    sys.stdout.reconfigure(encoding="utf-8")  # console Windows mặc định cp1252 không in được tiếng Việt
    ap = argparse.ArgumentParser()
    ap.add_argument("train_dir")
    ap.add_argument("out_json")
    ap.add_argument("--min-support", type=int, default=20, help="số cửa sổ tối thiểu chứa mã (mặc định 20)")
    args = ap.parse_args()

    files = sorted(glob.glob(os.path.join(args.train_dir, "*.pkl")))
    if not files:
        sys.exit(f"Không thấy file .pkl trong {args.train_dir}")

    n_windows = collections.Counter()   # số cửa sổ chứa mã
    n_incident = collections.Counter()  # số cửa sổ sự cố chứa mã
    total = incident = 0
    for f in files:
        data = SafeUnpickler(io.BytesIO(open(f, "rb").read())).load()
        if hasattr(data, "itertuples"):
            data = data.values.tolist()
        for w in data:  # (tokens, ts, device, label, templates)
            toks, label = w[0], w[3]
            total += 1
            incident += 1 if label else 0
            for t in set(int(x) for x in toks):
                n_windows[t] += 1
                if label:
                    n_incident[t] += 1

    stats = {t: n_incident[t] / n for t, n in n_windows.items() if n >= args.min_support}
    out = {str(t): round(p, 4) for t, p in sorted(stats.items())}
    with open(args.out_json, "w", encoding="utf-8") as fh:
        json.dump(out, fh, indent=0)

    first, last = os.path.basename(files[0])[:-4], os.path.basename(files[-1])[:-4]
    print(f"Nguồn: {len(files)} ngày {first} -> {last}, {total} cửa sổ, {incident} cửa sổ sự cố ({incident / total:.2%})")
    print(f"Số mã khác nhau: {len(n_windows)}; giữ lại {len(out)} mã có >= {args.min_support} cửa sổ -> {args.out_json}")


if __name__ == "__main__":
    main()
