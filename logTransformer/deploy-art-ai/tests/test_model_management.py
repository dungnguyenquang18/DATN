"""Kiểm thử quản lý mô hình của AI server. Không cần torch: ART được thay bằng bộ chạy giả, hồi quy logistic chạy thật.

    pip install fastapi slowapi httpx pytest numpy python-dotenv
    pytest logTransformer/deploy-art-ai/tests
"""
import importlib
import io
import json
import math
import os
import sys
import zipfile
from pathlib import Path

import numpy as np
import pytest
from fastapi.testclient import TestClient

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
os.environ["API_KEY"] = "k"
for _v in ("RATE_LIMIT_HEALTH", "RATE_LIMIT_FORWARD", "RATE_LIMIT_ADMIN"):
    os.environ[_v] = "10000/minute"

import fastapi_infer  # noqa: E402
import runtimes  # noqa: E402

H = {"x-api-key": "k"}


def make_logreg(root: Path, name: str, weight: float, vocab: int = 20, manifest=None, stats=None):
    d = root / name
    d.mkdir(parents=True)
    coef = np.zeros(vocab)
    coef[7] = weight
    np.savez(d / "model.npz", coef=coef, intercept=np.array([-1.0]), scale=np.full(vocab, 0.5))
    m = {"type": "logreg", "vocab_size": vocab, "features": {"transform": "count"}, "recommended_threshold": 0.4,
         "dictionary_version": "v1", "metrics": {"f1": 0.5}}
    m.update(manifest or {})
    (d / "manifest.json").write_text(json.dumps(m), encoding="utf-8")
    if stats is not None:
        (d / "concept_stats.json").write_text(json.dumps(stats), encoding="utf-8")
    return d


@pytest.fixture()
def server(tmp_path, monkeypatch):
    """Khởi động app với biến môi trường cho trước."""
    clients = []

    def start(**env):
        for k in ("MODELS_DIR", "MODEL_DIR", "MODEL_NAME"):
            monkeypatch.delenv(k, raising=False)
        for k, v in env.items():
            monkeypatch.setenv(k, str(v))
        c = TestClient(fastapi_infer.app)
        c.__enter__()
        clients.append(c)
        return c

    yield start
    for c in clients:
        c.__exit__(None, None, None)


def prob(client, tokens, **extra):
    r = client.post("/forward", json={"input_ids": [tokens], "device_ids": [[1] * len(tokens)], **extra}, headers=H)
    assert r.status_code == 200, r.text
    a, b = r.json()["logits"][0]
    return math.exp(b) / (math.exp(a) + math.exp(b))


def test_nap_nong_doi_ket_qua_va_health(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    make_logreg(tmp_path, "b", -2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    # 2 lần mã 7: z = 2 * 0.5 * 2 - 1 = 1
    assert prob(c, [7, 7, 8]) == pytest.approx(1 / (1 + math.exp(-1)))
    before = c.get("/health", headers=H).json()
    assert (before["model_name"], before["model_type"], before["registry"]) == ("a", "logreg", True)

    r = c.post("/models/b/load", headers=H)
    assert r.status_code == 200 and r.json()["model_name"] == "b"
    assert prob(c, [7, 7, 8]) == pytest.approx(1 / (1 + math.exp(3)))
    assert c.get("/health", headers=H).json()["model_sha256"] != before["model_sha256"]


def test_nap_loi_giu_ban_cu(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    make_logreg(tmp_path, "sai-vocab", 1.0, manifest={"vocab_size": 99})
    (tmp_path / "hong").mkdir()
    (tmp_path / "hong" / "manifest.json").write_text('{"type":"logreg"}')
    (tmp_path / "hong" / "model.npz").write_bytes(b"khong phai npz")
    make_logreg(tmp_path, "loai-la", 1.0, manifest={"type": "xgboost"})
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    for bad in ("sai-vocab", "hong", "loai-la"):
        assert c.post(f"/models/{bad}/load", headers=H).status_code == 422
        assert c.post(f"/models/{bad}/check", headers=H).status_code == 422
    assert c.get("/health", headers=H).json()["model_name"] == "a"
    assert prob(c, [7, 7]) > 0.7


def test_check_khong_doi_ban_dang_chay(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    make_logreg(tmp_path, "b", -2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    assert c.post("/models/b/check", headers=H).json()["name"] == "b"
    assert c.get("/health", headers=H).json()["model_name"] == "a"


def test_forward_tu_choi_khi_khac_mo_hinh_mong_doi(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    body = {"input_ids": [[7]], "device_ids": [[1]]}
    assert c.post("/forward", json={**body, "model": "b"}, headers=H).status_code == 409
    assert c.post("/forward", json={**body, "model": "a"}, headers=H).status_code == 200


@pytest.mark.parametrize("name", ["..", "%2e%2e", "..%5cngoai", "khong-co", ".an"])
def test_chan_ten_ngoai_kho(tmp_path, server, name):
    make_logreg(tmp_path / "kho", "a", 2.0)
    make_logreg(tmp_path, "ngoai", 2.0)
    c = server(MODELS_DIR=tmp_path / "kho", MODEL_NAME="a")
    assert c.post(f"/models/{name}/load", headers=H).status_code in (404, 405)
    assert c.get("/health", headers=H).json()["model_name"] == "a"


def test_weights_khong_duoc_tro_ra_ngoai(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    make_logreg(tmp_path, "b", 2.0, manifest={"weights": "../a/model.npz"})
    c = server(MODELS_DIR=tmp_path)
    assert c.post("/models/b/load", headers=H).status_code == 422


def test_can_api_key(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    assert c.get("/models").status_code == 401
    assert c.get("/models/a/concept-stats").status_code == 401
    assert c.post("/models/a/load", headers={"x-api-key": "sai"}).status_code == 401
    assert c.post("/models/a/check").status_code == 401


def test_liet_ke_kem_thong_tin_va_loi(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0, stats={"7": 0.9, "8": 5, "x": 0.1})
    (tmp_path / "rong").mkdir()
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    body = c.get("/models", headers=H).json()
    a, rong = body["models"]
    assert body["active"] == "a"
    assert a["recommended_threshold"] == 0.4 and a["metrics"] == {"f1": 0.5} and a["has_concept_stats"]
    assert a["error"] is None and len(a["sha256"]) == 64
    assert "trọng số" in rong["error"]
    # giá trị không phải xác suất hoặc khóa không phải mã bị bỏ
    assert c.get("/models/a/concept-stats", headers=H).json() == {"7": 0.9}


def test_khoi_dong_khi_mo_hinh_mac_dinh_hong_van_song(tmp_path, server):
    make_logreg(tmp_path, "a", 2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="khong-co")
    assert c.get("/health", headers=H).json()["model_loaded"] is False
    assert c.post("/forward", json={"input_ids": [[7]], "device_ids": [[1]]}, headers=H).status_code == 503
    assert c.post("/models/a/load", headers=H).status_code == 200


def test_thay_tep_cung_ten_thi_nap_lai(tmp_path, server):
    d = make_logreg(tmp_path, "a", 2.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    old = c.get("/health", headers=H).json()["model_sha256"]
    np.savez(d / "model.npz", coef=np.zeros(20), intercept=np.array([0.0]), scale=np.ones(20))
    os.utime(d / "model.npz", ns=(1, 1))
    new = c.post("/models/a/load", headers=H).json()["model_sha256"]
    assert new != old and prob(c, [7]) == pytest.approx(0.5)


def test_che_do_cu_mot_mo_hinh(tmp_path, server):
    """Không đặt MODELS_DIR: chạy như trước, API quản lý báo chưa bật."""
    d = make_logreg(tmp_path, "a", 2.0)
    c = server(MODEL_DIR=d)
    h = c.get("/health", headers=H).json()
    assert h["model_loaded"] and h["registry"] is False and h["model_name"] is None
    assert c.get("/models", headers=H).status_code == 501
    assert prob(c, [7, 7], model="bat-ky") > 0.7  # không biết tên nên không chặn


def test_mo_hinh_dung_san_trong_image(tmp_path, server):
    """Nâng cấp từ bản một mô hình: đặt thêm MODELS_DIR vẫn chạy mô hình cũ, và chọn lại được sau khi đổi."""
    builtin = make_logreg(tmp_path / "image", "goc", 2.0)
    make_logreg(tmp_path / "kho", "moi", -2.0)
    c = server(MODELS_DIR=tmp_path / "kho", MODEL_DIR=builtin)
    assert c.get("/health", headers=H).json()["model_name"] == "goc"
    assert [m["name"] for m in c.get("/models", headers=H).json()["models"]] == ["goc", "moi"]
    assert c.post("/models/moi/load", headers=H).status_code == 200
    assert c.post("/models/goc/load", headers=H).json()["model_name"] == "goc"


def test_art_doc_config_va_nap_qua_runtime(tmp_path, server, monkeypatch):
    class FakeArt:
        device, vocab_size = "cpu", 8120

        def __init__(self, entry):
            assert (entry.path / "config.json").is_file()

        def forward(self, ids, devs):
            return [[0.0, 2.0] for _ in ids]

    monkeypatch.setitem(runtimes.RUNTIMES, "art", FakeArt)
    d = tmp_path / "art-v2"
    d.mkdir()
    (d / "config.json").write_text('{"vocab_size": 8120}')
    (d / "model.safetensors").write_bytes(b"x")
    c = server(MODELS_DIR=tmp_path)
    assert c.get("/models", headers=H).json()["models"][0]["vocab_size"] == 8120
    r = c.post("/models/art-v2/load", headers=H).json()
    assert (r["model_type"], r["model_file"], r["vocab_size"]) == ("art", "model.safetensors", 8120)


def test_logreg_khop_sklearn_va_xu_ly_ma_dac_biet(tmp_path):
    from sklearn.linear_model import LogisticRegression
    rng = np.random.default_rng(0)
    seqs = [rng.integers(5, 20, size=rng.integers(1, 40)).tolist() for _ in range(200)]
    X = np.array([[np.log1p(s.count(t)) for t in range(20)] for s in seqs])
    y = np.array([int(s.count(7) >= 2) for s in seqs])
    scale = 1 / np.maximum(X.max(axis=0), 1e-9)
    scale[X.max(axis=0) == 0] = 0
    clf = LogisticRegression().fit(X * scale, y)
    d = make_logreg(tmp_path, "m", 0, manifest={"features": {"transform": "log1p"}})
    np.savez(d / "model.npz", coef=clf.coef_[0], intercept=clf.intercept_, scale=scale)
    rt = importlib.import_module("runtimes").load_runtime(importlib.import_module("model_registry").read_entry(d))
    z = np.array([r[1] for r in rt.forward(seqs, seqs)])
    np.testing.assert_allclose(1 / (1 + np.exp(-z)), clf.predict_proba(X * scale)[:, 1], rtol=1e-9)
    # mã đệm/mở đầu bị bỏ qua, mã ngoài từ điển tính là [UNK]
    assert rt.forward([[0, 3, 7]], [[0]]) == rt.forward([[7]], [[0]])
    assert rt.forward([[7, 999]], [[0]]) == rt.forward([[7, 1]], [[0]])


def test_ma_va_thiet_bi_la_thanh_unk():
    known = runtimes.ArtRuntime._known
    assert known([[3, 5, 8119], [8120, -1]], 8120) == [[3, 5, 8119], [1, 1]]
    assert known([[100001]], None) == [[100001]]


def zipped(folder: Path, **extra) -> bytes:
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w") as z:
        for p in folder.iterdir():
            z.write(p, p.name)
        for n, data in extra.items():
            z.writestr(n.replace("__", "."), data)
    return buf.getvalue()


def test_day_mo_hinh_len_roi_dung_ngay(tmp_path, server):
    store = tmp_path / "store"
    make_logreg(store, "a", 0.0)
    src = make_logreg(tmp_path / "src", "x", 4.0)
    c = server(MODELS_DIR=store, MODEL_NAME="a")
    r = c.put("/models/moi", content=zipped(src), headers=H)
    assert r.status_code == 200 and r.json()["name"] == "moi", r.text
    assert c.get("/health", headers=H).json()["model_name"] == "a"  # chỉ thêm vào kho, không đổi bản đang chạy
    assert c.post("/models/moi/load", headers=H).json()["model_name"] == "moi"
    assert c.put("/models/moi", content=zipped(src), headers=H).status_code == 200  # gửi lại y hệt
    other = make_logreg(tmp_path / "src", "y", 1.0)
    assert c.put("/models/moi", content=zipped(other), headers=H).status_code == 409


def test_tu_choi_tep_khong_hop_le_va_khong_de_lai_rac(tmp_path, server):
    store = tmp_path / "store"
    make_logreg(store, "a", 0.0)
    src = make_logreg(tmp_path / "src", "x", 4.0)
    c = server(MODELS_DIR=store, MODEL_NAME="a")
    ok = zipped(src)
    for body in (b"khong phai zip", zipped(src, pytorch_model__bin=b"x"), zipped(src, **{"../thoat.json": b"{}"}), zipped(src, ma__py=b"x"),
                 zipped(make_logreg(tmp_path / "hong", "z", 1.0, manifest={"vocab_size": 5}))):
        assert c.put("/models/moi", content=body, headers=H).status_code == 422
    assert c.put("/models/.an", content=ok, headers=H).status_code == 422
    assert c.put("/models/moi", content=ok).status_code == 401
    assert sorted(p.name for p in store.iterdir()) == ["a"]


def test_nguoi_ngoai_khong_thay_thong_tin_trien_khai(tmp_path, server):
    make_logreg(tmp_path, "a", 0.0)
    c = server(MODELS_DIR=tmp_path, MODEL_NAME="a")
    for headers in ({}, {"x-api-key": "sai"}):
        assert c.get("/health", headers=headers).json() == {"status": "ok", "model_loaded": True}
    for path in ("/docs", "/redoc", "/openapi.json"):
        assert c.get(path).status_code == 404
