"""Đưa log của mọi nguồn về một chuẩn chung và gán mã khái niệm.

    dòng log thô --adapter--> LogRecord(ts, device, severity, message)
                 --normalize--> "error link NUM down on IPV4"        (che giá trị biến thiên)
                 --LogParser--> mã khái niệm trong dictionary.json   (mẫu lạ -> [UNK])

Dùng chung cho lúc huấn luyện (tools/prepare_logs.py) và lúc vận hành (API /models/{name}/parse) để hai bên không lệch nhau.
Chỉ khai phá từ điển mới cần thư viện drain3; gán mã thì không.
"""
import json
import re
from collections import defaultdict
from dataclasses import dataclass
from datetime import datetime, timezone
from functools import lru_cache
from pathlib import Path
from typing import Iterable, List, Optional

SPECIALS = ["<pad>", "<unk>", "<eos>", "<sos>", "<mask>"]
UNK_ID = 1
WILDCARD = "<*>"
MAX_TOKENS = 60  # cắt thông điệp quá dài (dump, stack trace): phần đầu đủ để nhận dạng loại sự kiện

SEVERITIES = ["emergency", "alert", "critical", "error", "warning", "notice", "info", "debug"]  # vị trí = mức của syslog
_SEVERITY_ALIASES = {
    "emerg": 0, "panic": 0, "fatal": 2, "failure": 3, "crit": 2, "severe": 3, "err": 3, "warn": 4, "information": 6,
    "informational": 6, "trace": 7, "verbose": 7, **{name: i for i, name in enumerate(SEVERITIES)},
}


@dataclass
class LogRecord:
    ts: float  # giây Unix
    device: str
    message: str
    severity: Optional[int] = None  # 0 (nặng nhất) - 7
    incident: bool = False  # dòng này đánh dấu sự cố, chỉ có ở dữ liệu có nhãn


def severity_of(text) -> Optional[int]:
    """Nhận tên mức ('ERROR', 'warn'...) hoặc số 0-7."""
    s = str(text).strip().lower()
    return int(s) if s in "01234567" and len(s) == 1 else _SEVERITY_ALIASES.get(s)


# Thứ tự quan trọng: mẫu cụ thể trước, số trần sau cùng
_MASKS = [(re.compile(p, re.I), r) for p, r in [
    (r"\b\d{4}-\d{2}-\d{2}[T .-]\d{2}[:.]\d{2}[:.]\d{2}(?:[.,]\d+)?(?:Z|[+-]\d{2}:?\d{2})?", " TIME "),
    (r"\b[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}\b", " UUID "),
    (r"\b(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b", " MAC "),
    (r"\b\d{1,3}(?:\.\d{1,3}){3}(?::\d+|/\d+)?\b", " IP "),
    (r"(?<![\w:])(?:[0-9a-f]{0,4}:){3,7}[0-9a-f]{0,4}(?![\w:])", " IP "),
    (r"\[\d+\]", " PID "),
    (r"\b[a-z]{1,4}-?\d+(?:/\d+)+(?:[.:]\d+)*\b", " IFACE "),
    (r"(?<!\w)(?:[a-z]:)?(?:[\\/][\w.+-]+){2,}[\\/]?", " PATH "),
    (r"\b0x[0-9a-f]+\b", " HEX "),
    (r"\b(?=[0-9a-f]*\d)(?=[0-9a-f]*[a-f])[0-9a-f]{8,}\b", " HEX "),
    (r"(?<![\w.])[-+]?\d+(?:[.,:/]\d+)*(?:%|[munk]?s|[kmgt]i?b|[km]?hz)?(?!\w)", " NUM "),
    (r"\d+", "#"),  # số nằm trong từ: r00 -> r#
]]
_SEPARATORS = re.compile(r"[\s=,;:()\[\]{}\"'|<>]+")


@lru_cache(maxsize=200_000)
def normalize(message: str, severity: Optional[int] = None) -> str:
    """Che giá trị biến thiên, tách từ, đặt mức nghiêm trọng (nếu biết) lên đầu. Kết quả không phụ thuộc hệ thống nguồn."""
    text = message[:4000]
    for pattern, repl in _MASKS:
        text = pattern.sub(repl, text)
    tokens = [t.strip(".!?-") for t in _SEPARATORS.split(text)]
    # Dãy giá trị cùng loại dài ngắn khác nhau ("NUM NUM NUM") gộp làm một, nếu không mỗi độ dài thành một mẫu
    out = [] if severity is None else [SEVERITIES[severity]]
    for t in tokens:
        if t and not (t.isupper() and out and out[-1] == t and t in {"NUM", "HEX", "IP", "PATH"}):
            out.append(t)
        if len(out) >= MAX_TOKENS:
            break
    return " ".join(out)


# ---- Đọc nguồn log ----

_BGL_FIELDS = 9
_SYSLOG_3164 = re.compile(r"^(?:<(\d{1,3})>)?([A-Z][a-z]{2}\s+\d{1,2}\s\d{2}:\d{2}:\d{2})(?:\s(\d{4}))?\s(\S+)\s(.*)$", re.S)
_SYSLOG_5424 = re.compile(r"^<(\d{1,3})>\d+\s(\S+)\s(\S+)\s(\S+)\s(\S+)\s(\S+)\s(?:-|(?:\[.*?\])+)\s?(.*)$", re.S)


def parse_bgl(line: str) -> Optional[LogRecord]:
    """BlueGene/L (Loghub). Cột đầu là nhãn: tách riêng, tuyệt đối không đưa vào nội dung. Thiết bị = khối R??-M?."""
    p = line.rstrip("\r\n").split(None, _BGL_FIELDS)
    if len(p) < _BGL_FIELDS or not p[1].isdigit():
        return None
    message = f"{p[6]} {p[7]} {p[9] if len(p) > 9 else ''}"
    return LogRecord(float(p[1]), "-".join(p[3].split("-")[:2]), message, severity_of(p[8]), p[0] != "-")


def parse_syslog(line: str, year: Optional[int] = None) -> Optional[LogRecord]:
    """Syslog RFC 5424 và RFC 3164. RFC 3164 không có năm và múi giờ: dùng năm truyền vào (mặc định năm nay), coi là UTC."""
    line = line.rstrip("\r\n")
    m = _SYSLOG_5424.match(line)
    if m:
        try:
            ts = datetime.fromisoformat(m[2].replace("Z", "+00:00"))
        except ValueError:
            return None
        ts = ts if ts.tzinfo else ts.replace(tzinfo=timezone.utc)
        return LogRecord(ts.timestamp(), m[3], f"{m[4]} {m[7]}", int(m[1]) % 8)
    m = _SYSLOG_3164.match(line)
    if not m:
        return None
    try:
        ts = datetime.strptime(f"{m[3] or year or datetime.now(timezone.utc).year} {m[2]}", "%Y %b %d %H:%M:%S")
    except ValueError:
        return None
    return LogRecord(ts.replace(tzinfo=timezone.utc).timestamp(), m[4], m[5], int(m[1]) % 8 if m[1] else None)


def parse_jsonl(line: str) -> Optional[LogRecord]:
    """Mỗi dòng {"ts": giây Unix hoặc ISO 8601, "device", "message", "severity"?, "incident"?}: cửa vào cho mọi nguồn khác."""
    try:
        d = json.loads(line)
        ts = d["ts"]
        if isinstance(ts, str):
            t = datetime.fromisoformat(ts.replace("Z", "+00:00"))
            ts = (t if t.tzinfo else t.replace(tzinfo=timezone.utc)).timestamp()
        return LogRecord(float(ts), str(d["device"]), str(d["message"]), severity_of(d.get("severity", "")), bool(d.get("incident", False)))
    except (ValueError, KeyError, TypeError):
        return None


ADAPTERS = {"bgl": parse_bgl, "syslog": parse_syslog, "jsonl": parse_jsonl}


# ---- Từ điển ----

# Drain3 coi hai dòng chỉ khác một từ là cùng mẫu, nên "link up" và "link down" sẽ thành "link <*>" và mất đúng phần
# quan trọng nhất. Các dòng khác nhau về những từ này được khai phá riêng.
STATE_WORDS = frozenset("""up down on off ok fail fails failed failing failure error errors err fault fatal critical alarm lost loss
    dead alive timeout timedout expired unreachable reachable refused denied rejected aborted abort crash crashed panic killed
    corrupted corrected uncorrectable invalid missing degraded restored recovered cleared raised enabled disabled active inactive
    online offline connected disconnected open opened close closed start started stop stopped established idle success successful
    not no unable cannot exceeded overflow full master backup removed inserted add added delete deleted""".split())


def _state_key(normalized: str) -> tuple:
    tokens = normalized.split()
    return (tokens[0],) + tuple(t for t in map(str.lower, tokens[1:]) if t in STATE_WORDS)


def mine_dictionary(normalized: Iterable[str], similarity: float = 0.7, depth: int = 4) -> List[str]:
    """Khai phá mẫu bằng Drain3 từ các thông điệp đã chuẩn hóa. Trả về từ điển, vị trí = mã khái niệm.

    Giá trị biến thiên đã được che trước nên ngưỡng tương đồng đặt cao: thấp hơn sẽ gom các sự kiện khác nghĩa thành "<*> <*>".
    """
    from drain3 import TemplateMiner
    from drain3.template_miner_config import TemplateMinerConfig

    config = TemplateMinerConfig()
    config.drain_sim_th = similarity
    config.drain_depth = depth
    config.drain_max_children = 200
    config.profiling_enabled = False
    # Dòng giống hệt nhau không làm mẫu thay đổi nên chỉ cần đưa mỗi dòng một lần
    groups = defaultdict(dict)
    for line in normalized:
        if line:
            groups[_state_key(line)][line] = None
    templates = {}
    for key in sorted(groups):
        miner = TemplateMiner(config=config)
        for line in groups[key]:
            miner.add_log_message(line)
        templates.update(dict.fromkeys(c.get_template() for c in miner.drain.clusters))
    return SPECIALS + list(templates)


class LogParser:
    """Gán mã theo từ điển cố định. Nhiều mẫu cùng khớp thì chọn mẫu ít ký tự đại diện nhất (cụ thể nhất)."""

    def __init__(self, templates: List[str]):
        self.templates = templates
        self._exact = {}
        self._by_length = defaultdict(list)
        for i, template in enumerate(templates):
            if i < len(SPECIALS):
                continue
            tokens = template.split()
            if WILDCARD not in tokens:
                self._exact.setdefault(template, i)
            else:
                fixed = [(k, t) for k, t in enumerate(tokens) if t != WILDCARD]
                self._by_length[len(tokens)].append((len(tokens) - len(fixed), i, fixed))
        for group in self._by_length.values():
            group.sort(key=lambda x: x[:2])
        self._cached = lru_cache(maxsize=200_000)(self._match)

    @classmethod
    def load(cls, path) -> "LogParser":
        templates = json.loads(Path(path).read_text(encoding="utf-8"))
        if not isinstance(templates, list) or not all(isinstance(t, str) for t in templates) or templates[:5] != SPECIALS:
            raise ValueError(f"{Path(path).name} phải là mảng chuỗi, bắt đầu bằng {SPECIALS}")
        return cls(templates)

    def _match(self, normalized: str) -> int:
        hit = self._exact.get(normalized)
        if hit is not None:
            return hit
        tokens = normalized.split()
        for wildcards, i, fixed in self._by_length.get(len(tokens), ()):
            if fixed and all(tokens[k] == t for k, t in fixed):
                return i
        return UNK_ID

    def concept(self, message: str, severity: Optional[int] = None) -> int:
        return self._cached(normalize(message, severity))
