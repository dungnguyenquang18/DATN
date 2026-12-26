"""Chuẩn hóa log, khai phá từ điển, dựng cửa sổ và API nhận log thô."""
import json
import sys
from pathlib import Path

import numpy as np
import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from log_parser import SPECIALS, UNK_ID, LogParser, normalize, parse_bgl, parse_jsonl, parse_syslog, severity_of  # noqa: E402
from tests.test_model_management import H, make_logreg, server  # noqa: E402,F401
from tools.prepare_logs import build_windows  # noqa: E402


@pytest.mark.parametrize("a,b", [
    ("link ge-0/0/1.100 down, took 12ms", "link xe-1/2/33 down, took 7 ms"),
    ("peer 10.0.0.1:179 lost", "peer 172.16.96.116 lost"),
    ("rpd[123]: core at 0x0b85eee0", "rpd[9]: core at 0xff"),
    ("open /var/run/a failed", "open /etc/b.d/c failed"),
])
def test_cung_su_kien_khac_gia_tri_thanh_mot(a, b):
    assert normalize(a, 3).replace("NUM ms", "NUM") == normalize(b, 3).replace("NUM ms", "NUM")


def test_muc_nghiem_trong_dung_dau():
    assert normalize("disk full", 2) == "critical disk full"
    assert [severity_of(x) for x in ("ERROR", "warn", "5", 3, "la", "", 9)] == [3, 4, 5, 3, None, None, None]


def test_bgl_khong_lot_nhan_vao_noi_dung():
    line = "KERNDTLB 1117838570 2005.06.03 R02-M1-N0-C:J12-U11 2005-06-03-15.42.50.675872 R02-M1-N0-C:J12-U11 RAS KERNEL FATAL data TLB error interrupt"
    r = parse_bgl(line)
    assert (r.device, r.severity, r.incident, r.message) == ("R02-M1", 2, True, "RAS KERNEL data TLB error interrupt")
    assert not parse_bgl("-" + line[8:]).incident
    assert parse_bgl("dòng hỏng") is None


def test_syslog_va_jsonl():
    r = parse_syslog("<189>Nov 21 01:02:03 pe-01 ppman[99]: keepalive lost", 2025)
    assert (r.device, r.severity, r.ts) == ("pe-01", 5, 1763686923)
    r = parse_syslog("<165>1 2025-11-21T01:02:03+07:00 r1 rpd 12 - - link down")
    assert (r.device, r.message, r.ts) == ("r1", "rpd link down", 1763686923 - 7 * 3600)
    r = parse_jsonl('{"ts":"2025-11-21T01:02:03Z","device":"a","message":"m","severity":"error","incident":true}')
    assert (r.ts, r.severity, r.incident) == (1763686923, 3, True)
    assert parse_syslog("???") is None and parse_jsonl("{}") is None


def test_khai_pha_giu_up_va_down_rieng():
    pytest.importorskip("drain3")
    from log_parser import mine_dictionary
    lines = [normalize(f"interface port{c} is {s} now", 4) for c in "abcd" for s in ("up", "down")]
    d = mine_dictionary(lines)
    p = LogParser(d)
    assert d[:5] == SPECIALS and len(d) == 7
    assert p.concept("interface portz is up now", 4) != p.concept("interface portz is down now", 4)
    assert UNK_ID not in {p._match(x) for x in lines}
    assert p.concept("chưa từng thấy", 4) == UNK_ID


def test_uu_tien_mau_cu_the():
    p = LogParser(SPECIALS + ["link <*> <*>", "link <*> down", "link a down"])
    assert [p._match(x) for x in ("link a down", "link b down", "link b up", "link b")] == [7, 6, 5, UNK_ID]


def test_cua_so_va_nhan_dung_dinh_nghia():
    """Log lúc 100 s, sự cố lúc 1700 s: τ - 15' < 100 s <= τ và τ + 5' < 1700 s <= τ + 20' chỉ đúng với τ = 600, 900."""
    dev, ts = np.array([0, 0, 1]), np.array([100.0, 1700.0, 9000.0])
    X, t, d, y, y_now = build_windows(dev, ts, np.array([5, 6, 7]), [(0, 1700.0)], 10)
    rows = {(int(a), int(b)): int(c) for a, b, c in zip(d, t, y)}
    assert {k: v for k, v in rows.items() if k[1] <= 900} == {(0, 300): 0, (0, 600): 1, (0, 900): 1}
    assert all(v == 0 for k, v in rows.items() if k[1] > 900)
    assert [int(b) for a, b, c in zip(d, t, y_now) if c] == [1800, 2100, 2400]
    assert max(t) + 1200 <= 9000 + 300


def test_api_nhan_log_tho(tmp_path, server):  # noqa: F811
    d = make_logreg(tmp_path, "co", 1.0, vocab=8)
    (d / "dictionary.json").write_text(json.dumps(SPECIALS + ["error link <*> down", "info ok", "x"]), encoding="utf-8")
    make_logreg(tmp_path, "khong", 1.0)
    c = server(MODELS_DIR=tmp_path)
    body = {"messages": [{"message": "link ge-0/0/1 down", "severity": 3}, {"message": "ok", "severity": 6}, {"message": "lạ"}]}
    assert c.post("/models/co/parse", json=body, headers=H).json() == {"concepts": [5, 6, 1]}
    assert c.post("/models/co/parse", json=body).status_code == 401
    # mô hình không có từ điển vẫn nhận log thô, chỉ là không hiểu dòng nào
    assert c.post("/models/khong/parse", json=body, headers=H).json() == {"concepts": [1, 1, 1]}
    assert [m["accepts_raw_logs"] for m in c.get("/models", headers=H).json()["models"]] == [True, False]


def test_tron_vong_tu_log_tho_den_mo_hinh(tmp_path, server, monkeypatch):  # noqa: F811
    """Hệ thống lạ, log jsonl: dựng dữ liệu, huấn luyện, nạp lên server rồi dự báo từ log thô."""
    pytest.importorskip("drain3")
    import math

    from tools import prepare_logs, train_site
    rng = np.random.default_rng(0)
    rows = []
    for k in range(3000):
        bad = k % 40 < 3
        rows.append({"ts": 1_700_000_000 + k * 600, "device": "db-01", "severity": "error" if bad else "info", "incident": bad,
                     "message": f"replica {rng.integers(99)} connection lost" if bad else f"checkpoint took {rng.integers(999)}ms"})
    (tmp_path / "log.jsonl").write_text("\n".join(map(json.dumps, rows)), encoding="utf-8")

    def run(module, *argv):
        monkeypatch.setattr(sys, "argv", ["x", *map(str, argv)])
        monkeypatch.setattr(sys, "stdout", type("Out", (), {"reconfigure": lambda *a, **k: None, "write": lambda s, x: len(x), "flush": lambda s: None})())
        module.main()

    run(prepare_logs, tmp_path / "log.jsonl", "--format", "jsonl", "--out", tmp_path / "data")
    run(train_site, tmp_path / "data", "--dictionary-version", "db-v1", "--out", tmp_path / "models" / "db")
    c = server(MODELS_DIR=tmp_path / "models", MODEL_NAME="db")

    def prob(*messages):
        ids = c.post("/models/db/parse", json={"messages": [{"message": m, "severity": s} for m, s in messages]}, headers=H).json()["concepts"]
        assert UNK_ID not in ids
        a, b = c.post("/forward", json={"input_ids": [ids], "device_ids": [[1] * len(ids)]}, headers=H).json()["logits"][0]
        return 1 / (1 + math.exp(a - b))

    assert prob(("replica 7 connection lost", 3)) > 0.5 > prob(("checkpoint took 12ms", 6))
