"""Kho mô hình trên đĩa: mỗi phiên bản là một thư mục con của MODELS_DIR.

    MODELS_DIR/
      art-v2/        config.json, model.safetensors, concept_stats.json, manifest.json (tùy chọn)
      logreg-test/   manifest.json, model.npz, concept_stats.json

manifest.json (tùy chọn với ART, bắt buộc với loại khác):
    {"type": "art" | "logreg", "weights": "model.npz", "vocab_size": 8120, "dictionary_version": "v1",
     "description": "...", "recommended_threshold": 0.5,
     "metrics": {"precision": 0.9, "recall": 0.7, "f1": 0.8, "auc_roc": 0.95}}

Module này chỉ đọc thông tin, không nạp trọng số (xem runtimes.py).
"""
import hashlib
import json
import re
import shutil
import tempfile
import threading
import zipfile
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any, Callable, Dict, List, Optional

NAME_PATTERN = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,99}$")
ART_WEIGHTS = ("model.safetensors", "pytorch_model.bin")
MANIFEST = "manifest.json"
CONCEPT_STATS = "concept_stats.json"
DICTIONARY = "dictionary.json"  # tùy chọn: để gán mã cho log thô

# Tệp được phép tải lên. Không nhận .bin/.pt: đó là pickle, nạp vào là chạy được mã tùy ý trên AI server
UPLOAD_JSON = {MANIFEST, "config.json", CONCEPT_STATS, DICTIONARY}
UPLOAD_WEIGHTS = (".safetensors", ".npz")

_hash_cache: Dict[tuple, str] = {}
_hash_lock = threading.Lock()


class ModelNotFound(Exception):
    """Không có thư mục mô hình với tên đã cho."""


class ModelInvalid(Exception):
    """Thư mục mô hình thiếu tệp hoặc khai báo sai."""


class ModelExists(Exception):
    """Đã có mô hình khác dùng tên này."""


@dataclass
class ModelEntry:
    name: str
    path: Path
    type: str
    weights: Path
    vocab_size: Optional[int]
    manifest: Dict[str, Any] = field(default_factory=dict)

    @property
    def sha256(self) -> str:
        return file_sha256(self.weights)

    @property
    def concept_stats_path(self) -> Optional[Path]:
        p = self.path / CONCEPT_STATS
        return p if p.is_file() else None

    @property
    def dictionary_path(self) -> Optional[Path]:
        p = self.path / DICTIONARY
        return p if p.is_file() else None

    def describe(self) -> Dict[str, Any]:
        metrics = self.manifest.get("metrics")
        return {
            "name": self.name,
            "type": self.type,
            "model_file": self.weights.name,  # chỉ lộ tên tệp, không lộ đường dẫn
            "sha256": self.sha256,
            "vocab_size": self.vocab_size,
            "has_concept_stats": self.concept_stats_path is not None,
            "accepts_raw_logs": self.dictionary_path is not None,
            "dictionary_version": self.manifest.get("dictionary_version"),
            "description": self.manifest.get("description"),
            "recommended_threshold": self.manifest.get("recommended_threshold"),
            "metrics": metrics if isinstance(metrics, dict) else {},
            "error": None,
        }


def file_sha256(path: Path) -> str:
    """Mã băm của tệp, nhớ lại theo (đường dẫn, thời điểm sửa, kích thước) để không băm lại mỗi lần hỏi."""
    st = path.stat()
    key = (str(path), st.st_mtime_ns, st.st_size)
    with _hash_lock:
        if key in _hash_cache:
            return _hash_cache[key]
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    with _hash_lock:
        _hash_cache[key] = h.hexdigest()
        return _hash_cache[key]


def _same_files(a: Path, b: Path) -> bool:
    names = {p.name for p in a.iterdir()}
    return names == {p.name for p in b.iterdir()} and all(file_sha256(a / n) == file_sha256(b / n) for n in names)


def _read_json(path: Path) -> Dict[str, Any]:
    try:
        data = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, ValueError) as exc:
        raise ModelInvalid(f"Không đọc được {path.name}: {exc}") from exc
    if not isinstance(data, dict):
        raise ModelInvalid(f"{path.name} phải là một đối tượng JSON")
    return data


def _positive_int(value: Any) -> Optional[int]:
    return value if isinstance(value, int) and not isinstance(value, bool) and value > 0 else None


def read_entry(path: Path, name: Optional[str] = None) -> ModelEntry:
    """Đọc thông tin một thư mục mô hình; thiếu tệp hoặc khai báo sai thì báo ModelInvalid."""
    manifest = _read_json(path / MANIFEST) if (path / MANIFEST).is_file() else {}
    kind = str(manifest.get("type", "art")).lower()

    declared = manifest.get("weights")
    if declared is not None:
        # Chỉ nhận tên tệp nằm ngay trong thư mục mô hình
        if not isinstance(declared, str) or Path(declared).name != declared or "\\" in declared:
            raise ModelInvalid("Trường 'weights' trong manifest.json phải là tên tệp, không kèm đường dẫn")
        candidates = [declared]
    else:
        candidates = ["model.npz"] if kind == "logreg" else list(ART_WEIGHTS)
    weights = next((path / c for c in candidates if (path / c).is_file()), None)
    if weights is None:
        raise ModelInvalid(f"Thiếu tệp trọng số ({' hoặc '.join(candidates)})")

    vocab_size = _positive_int(manifest.get("vocab_size"))
    if vocab_size is None and (path / "config.json").is_file():
        vocab_size = _positive_int(_read_json(path / "config.json").get("vocab_size"))
    return ModelEntry(name or path.name, path, kind, weights, vocab_size, manifest)


class ModelRegistry:
    def __init__(self, root: Path, builtin: Optional[Path] = None):
        """builtin: mô hình dựng sẵn trong image (MODEL_DIR), được liệt kê cùng kho; thư mục trùng tên trong kho được ưu tiên."""
        self.root = Path(root)
        self.builtin = Path(builtin) if builtin and Path(builtin).is_dir() and NAME_PATTERN.match(Path(builtin).name) else None

    def _folder(self, name: str) -> Path:
        # Tên đến từ request: chặn '..', dấu gạch chéo và liên kết trỏ ra ngoài MODELS_DIR
        if not NAME_PATTERN.match(name or ""):
            raise ModelNotFound(f"Tên mô hình không hợp lệ: {name!r}")
        path = self.root / name
        if self.builtin and name == self.builtin.name and not path.is_dir():
            return self.builtin
        if not path.is_dir() or path.resolve().parent != self.root.resolve():
            raise ModelNotFound(f"Không có mô hình '{name}' trên AI server")
        return path

    def get(self, name: str) -> ModelEntry:
        return read_entry(self._folder(name))

    def add(self, name: str, archive: Path, max_bytes: int, verify: Callable[[ModelEntry], Any]) -> ModelEntry:
        """Thêm mô hình từ tệp zip. Giải nén và nạp thử ở thư mục tạm, đạt mới đổi tên vào kho nên kho không bao giờ có mô hình dở dang."""
        if not NAME_PATTERN.match(name or ""):
            raise ModelInvalid("Tên mô hình chỉ gồm chữ không dấu, số, dấu chấm, gạch ngang, gạch dưới")
        target = self.root / name
        temp = Path(tempfile.mkdtemp(prefix=".upload-", dir=self.root))  # tên bắt đầu bằng dấu chấm nên không bị liệt kê
        try:
            try:
                with zipfile.ZipFile(archive) as z:
                    items = z.infolist()
                    if sum(i.file_size for i in items) > max_bytes:
                        raise ModelInvalid(f"Mô hình vượt quá {max_bytes >> 20} MB")
                    for i in items:
                        if not (i.filename in UPLOAD_JSON or (NAME_PATTERN.match(i.filename) and i.filename.endswith(UPLOAD_WEIGHTS))):
                            raise ModelInvalid(f"Không nhận tệp '{i.filename}'. Chỉ nhận {', '.join(sorted(UPLOAD_JSON))} và trọng số "
                                               f"{' hoặc '.join(UPLOAD_WEIGHTS)}")
                        with z.open(i) as src, open(temp / i.filename, "wb") as dst:
                            shutil.copyfileobj(src, dst)
            except zipfile.BadZipFile as exc:
                raise ModelInvalid("Tệp tải lên bị hỏng") from exc
            if target.exists() or (self.builtin and name == self.builtin.name):
                # Gửi lại đúng các tệp cũ (đăng ký lỗi giữa chừng rồi thử lại) thì coi như đã có
                if target.is_dir() and _same_files(target, temp):
                    return self.get(name)
                raise ModelExists(f"AI server đã có mô hình khác tên '{name}'. Hãy đặt tên khác")
            verify(read_entry(temp, name))
            temp.chmod(0o755)
            temp.rename(target)
            return self.get(name)
        finally:
            shutil.rmtree(temp, ignore_errors=True)

    def names(self) -> List[str]:
        found = {self.builtin.name} if self.builtin else set()
        if self.root.is_dir():
            found |= {p.name for p in self.root.iterdir() if p.is_dir() and NAME_PATTERN.match(p.name)}
        return sorted(found)

    def describe_all(self) -> List[Dict[str, Any]]:
        """Liệt kê mọi mô hình; thư mục lỗi vẫn hiện kèm lý do để quản trị viên biết mà sửa."""
        out = []
        for name in self.names():
            try:
                out.append(self.get(name).describe())
            except (ModelInvalid, ModelNotFound, OSError) as exc:
                out.append({"name": name, "type": None, "model_file": None, "sha256": None, "vocab_size": None,
                            "has_concept_stats": False, "dictionary_version": None, "description": None,
                            "recommended_threshold": None, "metrics": {}, "error": str(exc)})
        return out


def read_concept_stats(entry: ModelEntry) -> Dict[str, float]:
    """P(sự cố | mã) đi kèm mô hình; bỏ các giá trị không phải xác suất."""
    if entry.concept_stats_path is None:
        return {}
    out = {}
    for key, value in _read_json(entry.concept_stats_path).items():
        if key.isdigit() and isinstance(value, (int, float)) and not isinstance(value, bool) and 0 <= value <= 1:
            out[key] = float(value)
    return out
