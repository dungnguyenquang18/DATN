"""Bộ chạy cho từng loại mô hình. Mọi bộ chạy nhận chuỗi mã khái niệm và trả logits hai lớp [không sự cố, sự cố].

Thêm loại mô hình mới: viết một lớp có hàm forward() rồi khai báo trong RUNTIMES.
"""
import math
from typing import List, Sequence

from model_registry import ModelEntry, ModelInvalid

UNK_ID = 1
SPECIAL_IDS = 5  # mã 0-4: đệm, UNK, kết thúc, mở đầu, che


class ArtRuntime:
    """ART (HuggingFace: config.json + model.safetensors)."""

    def __init__(self, entry: ModelEntry):
        # Nạp torch tại đây để máy chỉ chạy mô hình bảng không cần cài torch
        import torch
        from model_architecture.hf import LogBertForSequenceClassification

        self._torch = torch
        self.device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
        self.model = LogBertForSequenceClassification.from_pretrained(str(entry.path))
        self.model.eval()
        self.model.to(self.device)
        self.vocab_size = int(getattr(self.model.config, "vocab_size", 0)) or entry.vocab_size
        # Bảng nhúng thiết bị là cố định: thiết bị mô hình chưa từng học dùng chung vị trí [UNK]
        self.device_count = next((m.num_embeddings for n, m in self.model.named_modules()
                                  if n.split(".")[-1] == "device" and hasattr(m, "num_embeddings")), None)

    @staticmethod
    def _known(rows, limit):
        return [[v if 0 <= v < limit else UNK_ID for v in row] for row in rows] if limit else rows

    def forward(self, input_ids: Sequence[Sequence[int]], device_ids: Sequence[Sequence[int]]) -> List[List[float]]:
        torch = self._torch
        ids = torch.tensor(self._known(input_ids, self.vocab_size), dtype=torch.long, device=self.device)
        devs = torch.tensor(self._known(device_ids, self.device_count), dtype=torch.long, device=self.device)
        with torch.no_grad():
            return self.model(input_ids=ids, device_ids=devs).logits.detach().cpu().tolist()


class LogRegRuntime:
    """Hồi quy logistic trên số lần xuất hiện của từng mã khái niệm trong cửa sổ.

    model.npz gồm coef (vocab_size,), intercept (1,), scale (vocab_size,). Đặc trưng: x[t] = f(số lần t xuất hiện) * scale[t],
    f theo manifest["features"]["transform"]: "count", "log1p" hoặc "binary". Mã đặc biệt 0-4 không được tính, trừ [UNK].
    """

    TRANSFORMS = ("count", "log1p", "binary")

    def __init__(self, entry: ModelEntry):
        import numpy as np

        self._np = np
        self.device = "cpu"
        features = entry.manifest.get("features") or {}
        self.transform = features.get("transform", "log1p")
        if self.transform not in self.TRANSFORMS:
            raise ModelInvalid(f"features.transform phải là một trong {', '.join(self.TRANSFORMS)}")
        # allow_pickle=False: tệp trọng số không thể chạy mã khi nạp
        with np.load(entry.weights, allow_pickle=False) as data:
            missing = {"coef", "intercept", "scale"} - set(data.files)
            if missing:
                raise ModelInvalid(f"{entry.weights.name} thiếu: {', '.join(sorted(missing))}")
            self.coef = data["coef"].astype(np.float64).ravel()
            self.scale = data["scale"].astype(np.float64).ravel()
            intercept = data["intercept"].astype(np.float64).ravel()
        if self.coef.shape != self.scale.shape or intercept.shape != (1,):
            raise ModelInvalid("Kích thước coef, scale, intercept không khớp nhau")
        if not (np.isfinite(self.coef).all() and np.isfinite(self.scale).all() and np.isfinite(intercept).all()):
            raise ModelInvalid("Trọng số có giá trị không hữu hạn")
        self.intercept = float(intercept[0])
        self.vocab_size = int(self.coef.size)
        if entry.vocab_size is not None and entry.vocab_size != self.vocab_size:
            raise ModelInvalid(f"manifest.json khai báo {entry.vocab_size} mã nhưng trọng số có {self.vocab_size} mã")

    def forward(self, input_ids: Sequence[Sequence[int]], device_ids: Sequence[Sequence[int]]) -> List[List[float]]:
        np = self._np
        out = []
        for row in input_ids:
            ids = np.asarray(row, dtype=np.int64)
            ids = np.where((ids < 0) | (ids >= self.vocab_size), UNK_ID, ids)
            ids = ids[(ids >= SPECIAL_IDS) | (ids == UNK_ID)]
            codes, counts = np.unique(ids, return_counts=True)
            if self.transform == "binary":
                x = np.ones_like(counts, dtype=np.float64)
            elif self.transform == "log1p":
                x = np.log1p(counts.astype(np.float64))
            else:
                x = counts.astype(np.float64)
            z = float((x * self.scale[codes] * self.coef[codes]).sum() + self.intercept)
            out.append([0.0, z])  # softmax([0, z])[1] = sigmoid(z)
        return out


RUNTIMES = {"art": ArtRuntime, "logreg": LogRegRuntime}


def load_runtime(entry: ModelEntry):
    """Nạp trọng số và chạy thử một chuỗi ngắn; chỉ trả về bộ chạy đã cho kết quả hợp lệ."""
    if entry.type not in RUNTIMES:
        raise ModelInvalid(f"Loại mô hình '{entry.type}' chưa được hỗ trợ (có: {', '.join(sorted(RUNTIMES))})")
    try:
        runtime = RUNTIMES[entry.type](entry)
        logits = runtime.forward([[3, 5, 6, 5]], [[1, 1, 1, 1]])
    except ModelInvalid:
        raise
    except Exception as exc:  # tệp hỏng, thiếu thư viện, sai kiến trúc...
        raise ModelInvalid(f"Không nạp được mô hình: {type(exc).__name__}: {exc}") from exc
    if len(logits) != 1 or len(logits[0]) != 2 or not all(math.isfinite(v) for v in logits[0]):
        raise ModelInvalid("Mô hình phải trả đúng 2 logits hữu hạn cho mỗi chuỗi")
    return runtime
