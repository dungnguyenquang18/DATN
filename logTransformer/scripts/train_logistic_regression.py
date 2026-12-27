import joblib
import numpy as np
import pandas as pd
from scipy import sparse
from sklearn.base import clone
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import (average_precision_score, classification_report,
                             f1_score, precision_recall_curve, roc_auc_score)
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import MaxAbsScaler

matrix = sparse.load_npz("ml_data_vec.npz").tocsr()
X = matrix[:, :-2].astype(np.float32)
timestamps = matrix[:, -2].toarray().ravel()
y = matrix[:, -1].toarray().ravel().astype(int)
assert set(np.unique(y)) == {0, 1}, "Script này dành cho nhãn nhị phân 0/1"

# Unix giây -> giờ VN (UTC+7)
dt = pd.to_datetime(timestamps, unit="s") + pd.Timedelta(hours=7)
print("Ví dụ:", dt[0].strftime("%Y%m%d %H%M%S"))

# train: trước 21/12/2025 | test: từ 21/12
TEST_START = pd.Timestamp("2025-12-21")
splits = {
    "train": np.asarray(dt < TEST_START),
    "test": np.asarray(dt >= TEST_START),
}
for name, mask in splits.items():
    assert mask.any(), f"Tập {name} rỗng"
    print(f"{name}: {dt[mask].min():%Y%m%d %H%M%S} -> {dt[mask].max():%Y%m%d %H%M%S}, "
          f"n={mask.sum()}, tỉ lệ dương={y[mask].mean():.4f}")

X_train, y_train = X[splits["train"]], y[splits["train"]]
X_test, y_test = X[splits["test"]], y[splits["test"]]

name = "logistic_regression"
model = make_pipeline(
    MaxAbsScaler(),  # scale mà vẫn giữ dạng sparse
    LogisticRegression(tol=0.1, C=1.0),
)


def best_threshold(y_true, proba):
    precision, recall, thresholds = precision_recall_curve(y_true, proba)
    f1 = 2 * precision * recall / np.maximum(precision + recall, 1e-12)
    i = np.argmax(f1[:-1])
    return thresholds[i], f1[i]


# Đoạn 11-20/12 trong train, chỉ dùng để chọn ngưỡng
VAL_START = pd.Timestamp("2025-12-11")
is_val = np.asarray(dt[splits["train"]] >= VAL_START)

print(f"\n===== {name} =====")
tmp = clone(model).fit(X_train[~is_val], y_train[~is_val])
threshold, _ = best_threshold(y_train[is_val], tmp.predict_proba(X_train[is_val])[:, 1])

model.fit(X_train, y_train)  # fit lại trên toàn bộ train

p_test = model.predict_proba(X_test)[:, 1]
print(f"ROC-AUC: {roc_auc_score(y_test, p_test):.4f}")
print(f"PR-AUC : {average_precision_score(y_test, p_test):.4f} (đoán ngẫu nhiên: {y_test.mean():.4f})")
print(f"F1 (ngưỡng {threshold:.4f} chọn trên 11-20/12): {f1_score(y_test, p_test >= threshold):.4f}")
oracle_threshold, oracle_f1 = best_threshold(y_test, p_test)
print(f"F1 tối đa trên test (ngưỡng {oracle_threshold:.4f}, lạc quan): {oracle_f1:.4f}")
print(classification_report(y_test, p_test >= threshold, digits=4))

# Precision/recall trên nhóm có điểm cao nhất (hợp với dữ liệu lệch nhãn)
order = np.argsort(-p_test)
for frac in (0.01, 0.05, 0.10):
    k = max(1, int(len(order) * frac))
    hits = y_test[order[:k]].sum()
    print(f"Top {frac:.0%}: precision={hits / k:.4f}, recall={hits / y_test.sum():.4f}")

joblib.dump({"model": model, "threshold": threshold}, f"{name}.joblib")
