from pathlib import Path
from fastapi.testclient import TestClient
import pytest
import torch

from fastapi_infer import create_app
from logbert.config import ModelConfig
from logbert.model import LogBertClassifier


@pytest.fixture()
def api_bundle(tmp_path, word_vocab, device_vocab):
    mcfg = ModelConfig(
        vocab_size=len(word_vocab),
        hidden=32,
        layers=1,
        attn_heads=2,
        max_seq_len=64,
        is_device=True,
        num_devices=len(device_vocab),
    )
    torch.manual_seed(0)
    model = LogBertClassifier(mcfg)
    model_path = tmp_path / "model_final.pt"
    torch.save({"model": model.state_dict(), "config": vars(mcfg)}, model_path)

    vocab_path = tmp_path / "vocab.pkl"
    dev_vocab_path = tmp_path / "dev_vocab.pkl"
    word_vocab.save_vocab(str(vocab_path))
    device_vocab.save_vocab(str(dev_vocab_path))

    return {
        "model": model,
        "model_path": str(model_path),
        "vocab_path": str(vocab_path),
        "device_vocab_path": str(dev_vocab_path),
        "vocab": word_vocab,
    }


def test_health_and_auth(api_bundle):
    app = create_app(
        model_path=api_bundle["model_path"],
        vocab_path=api_bundle["vocab_path"],
        api_key="test-secret",
    )
    with TestClient(app) as client:
        r = client.get("/health")
        assert r.status_code == 200
        body = r.json()
        assert body["status"] == "ok"
        assert body["model_loaded"] is True
        assert body["vocab_loaded"] is True
        # thông tin để BE kiểm tra khớp phiên bản (NFR03): tên tệp trọng số, không kèm đường dẫn
        assert body["model_file"] == Path(api_bundle["model_path"]).name
        assert body["vocab_size"] == len(api_bundle["vocab"])

        # Missing / invalid API key
        assert client.post("/forward", json={"input_ids": [[3, 5, 6]]}).status_code == 401
        assert client.post(
            "/rootcause",
            json={"input_ids": [[3, 5, 6]]},
            headers={"x-api-key": "wrong"},
        ).status_code == 401


def test_forward_matches_model_and_pads_ragged(api_bundle):
    app = create_app(
        model_path=api_bundle["model_path"],
        vocab_path=api_bundle["vocab_path"],
        api_key="test-secret",
    )
    headers = {"x-api-key": "test-secret"}
    seq_a = [3, 5, 6, 7]
    seq_b = [3, 8, 9]

    model = api_bundle["model"]
    model.eval()
    with torch.no_grad():
        t_ids = torch.tensor([seq_a, seq_b + [0]], dtype=torch.long)
        t_devs = torch.tensor([[1, 1, 1, 1], [2, 2, 2, 0]], dtype=torch.long)
        expected = model(input_ids=t_ids, device_ids=t_devs)["logits"].tolist()

    with TestClient(app) as client:
        r = client.post(
            "/forward",
            json={"input_ids": [seq_a, seq_b], "device_ids": [[1, 1, 1, 1], [2, 2, 2]]},
            headers=headers,
        )
        assert r.status_code == 200
        data = r.json()
        assert len(data["logits"]) == 2
        for got_row, exp_row in zip(data["logits"], expected):
            assert torch.allclose(torch.tensor(got_row), torch.tensor(exp_row), atol=1e-5)
        assert all(abs(sum(p) - 1.0) < 1e-5 for p in data["probs"])

        # Omitted device_ids also works
        r2 = client.post("/forward", json={"input_ids": [seq_a]}, headers=headers)
        assert r2.status_code == 200
        assert len(r2.json()["pred_proba"]) == 1

        # Empty batch -> 400
        assert client.post("/forward", json={"input_ids": []}, headers=headers).status_code == 400


def test_rootcause_margin_decomposition_and_tokens(api_bundle):
    app = create_app(
        model_path=api_bundle["model_path"],
        vocab_path=api_bundle["vocab_path"],
        api_key="test-secret",
    )
    headers = {"x-api-key": "test-secret"}
    vocab = api_bundle["vocab"]

    with TestClient(app) as client:
        # 1) Exact margin decomposition: sum(c_t) + bias_margin == logit_margin
        r = client.post(
            "/rootcause",
            json={
                "input_ids": [[3, 5, 6, 5, 10]],
                "top_k": 2,
                "aggregate_by_token": True,
                "return_all_positions": True,
            },
            headers=headers,
        )
        assert r.status_code == 200
        res = r.json()["results"][0]
        assert len(res["top_positions"]) == 2
        assert len(res["top_tokens"]) == 2
        total_c = sum(p["score"] for p in res["positions"])
        assert total_c + res["bias_margin"] == pytest.approx(res["logit_margin"], abs=1e-5)
        assert res["top_positions"][0]["score"] >= res["top_positions"][1]["score"]
        assert res["top_tokens"][0]["total_score"] >= res["top_tokens"][1]["total_score"]

        # 2) String tokens input (auto-prepends SOS and decodes tokens)
        toks = [vocab.itos[5], vocab.itos[6], vocab.itos[5]]
        r_tok = client.post(
            "/rootcause",
            json={"tokens": [toks], "top_k": 5, "return_all_positions": True},
            headers=headers,
        )
        assert r_tok.status_code == 200
        res_tok = r_tok.json()["results"][0]
        assert [p["token"] for p in res_tok["positions"]] == toks
        assert [p["position"] for p in res_tok["positions"]] == [0, 1, 2]
        assert sum(p["score"] for p in res_tok["positions"]) + res_tok["bias_margin"] == pytest.approx(
            res_tok["logit_margin"], abs=1e-5
        )

        # 3) Invalid request (neither input_ids nor tokens) -> 400
        assert client.post("/rootcause", json={}, headers=headers).status_code == 400


def test_rootcause_gauge_invariance(tmp_path, word_vocab, device_vocab):
    """Flipping signs of (pool.score, cls_head.weight) preserves c_t scores exactly."""
    mcfg = ModelConfig(
        vocab_size=len(word_vocab), hidden=32, layers=1, attn_heads=2, max_seq_len=64
    )
    torch.manual_seed(1)
    model = LogBertClassifier(mcfg)
    p1 = tmp_path / "m1.pt"
    torch.save({"model": model.state_dict(), "config": vars(mcfg)}, p1)

    with torch.no_grad():
        model.pool.score.weight.neg_()
        model.pool.score.bias.neg_()
        model.cls_head.weight.neg_()
    p2 = tmp_path / "m2.pt"
    torch.save({"model": model.state_dict(), "config": vars(mcfg)}, p2)

    payload = {"input_ids": [[3, 5, 7, 9, 11]], "return_all_positions": True}
    headers = {"x-api-key": "k"}

    with TestClient(create_app(model_path=str(p1), api_key="k")) as c1:
        r1 = c1.post("/rootcause", json=payload, headers=headers).json()["results"][0]
    with TestClient(create_app(model_path=str(p2), api_key="k")) as c2:
        r2 = c2.post("/rootcause", json=payload, headers=headers).json()["results"][0]

    assert r1["logit_margin"] == pytest.approx(r2["logit_margin"], abs=1e-5)
    for a, b in zip(r1["positions"], r2["positions"]):
        assert a["score"] == pytest.approx(b["score"], abs=1e-5)


def test_config_path_autoloads_model_and_vocab(tmp_path, word_vocab, device_vocab):
    out_dir = tmp_path / "outputs" / "exp1"
    out_dir.mkdir(parents=True)
    mcfg = ModelConfig(
        vocab_size=len(word_vocab), hidden=32, layers=1, attn_heads=2, max_seq_len=64
    )
    model = LogBertClassifier(mcfg)
    torch.save({"model": model.state_dict(), "config": vars(mcfg)}, out_dir / "model_final.pt")
    word_vocab.save_vocab(str(out_dir / "vocab.pkl"))
    device_vocab.save_vocab(str(out_dir / "dev_vocab.pkl"))

    cfg_file = tmp_path / "exp1.py"
    cfg_file.write_text(f"""
from logbert.config import ModelConfig, DataConfig, TrainConfig
model = ModelConfig(vocab_size=0, hidden=32, layers=1, attn_heads=2, max_seq_len=64)
data = DataConfig(train_dir="unused", vocab_path=r"{out_dir / 'vocab.pkl'}",
                  device_vocab_path=r"{out_dir / 'dev_vocab.pkl'}")
train = TrainConfig(output_dir=r"{out_dir}")
""")
    with TestClient(create_app(config_path=str(cfg_file), api_key="k")) as client:
        h = client.get("/health").json()
        assert h["model_loaded"] is True and h["vocab_loaded"] is True
        r = client.post(
            "/rootcause",
            json={"tokens": [[word_vocab.itos[5], word_vocab.itos[6]]], "top_k": 2},
            headers={"x-api-key": "k"},
        )
        assert r.status_code == 200
        assert len(r.json()["results"][0]["top_tokens"]) == 2


def test_batch_device_index_echo_and_chunking(api_bundle):
    app = create_app(
        model_path=api_bundle["model_path"],
        vocab_path=api_bundle["vocab_path"],
        api_key="test-secret",
    )
    headers = {"x-api-key": "test-secret"}
    batch_seqs = [[3, 5, 6, 7], [3, 8, 9], [3, 10, 11, 12, 13]]
    dev_indices = [2, 3, 4]

    with TestClient(app) as client:
        # 1D device_ids (one index per sequence) + mini-batch chunking (batch_size=2)
        rf_full = client.post(
            "/forward",
            json={"input_ids": batch_seqs, "device_ids": dev_indices},
            headers=headers,
        ).json()
        rf_chunk = client.post(
            "/forward",
            json={"input_ids": batch_seqs, "device_ids": dev_indices, "batch_size": 2},
            headers=headers,
        ).json()

        assert rf_full["device_ids"] == [2, 3, 4]
        assert rf_chunk["device_ids"] == [2, 3, 4]
        # API must echo device indexes only: never decode them into host/IP names,
        # and never pick a decision threshold (that belongs to the backend).
        assert "devices" not in rf_full
        assert "preds" not in rf_full
        for a, b in zip(rf_full["pred_proba"], rf_chunk["pred_proba"]):
            assert a == pytest.approx(b, abs=1e-5)
        for a, b in zip(rf_full["logits"], rf_chunk["logits"]):
            assert torch.allclose(torch.tensor(a), torch.tensor(b), atol=1e-5)

        rr = client.post(
            "/rootcause",
            json={
                "input_ids": batch_seqs,
                "device_ids": dev_indices,
                "top_k": 2,
                "batch_size": 2,
            },
            headers=headers,
        )
        assert rr.status_code == 200
        res_list = rr.json()["results"]
        assert [r["device_id"] for r in res_list] == [2, 3, 4]
        assert "device" not in res_list[0]
        assert "pred_label" not in res_list[0]
