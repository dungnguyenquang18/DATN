"""Inference and gauge-invariant root-cause attribution helpers for LogBERT."""
from collections import defaultdict
from typing import Dict, List, Optional, Sequence, Tuple, Union

import torch

from .config import ModelConfig
from .model import LogBertClassifier
from .vocab import DeviceVocab, WordVocab

DeviceIdsInput = Union[Sequence[int], Sequence[Sequence[int]]]

PAD_INDEX = 0
UNK_INDEX = 1
EOS_INDEX = 2
SOS_INDEX = 3
MASK_INDEX = 4
SPECIAL_IDS = frozenset({PAD_INDEX, UNK_INDEX, EOS_INDEX, SOS_INDEX, MASK_INDEX})


def load_model(model_path: str, cfg=None, device: Optional[torch.device] = None) -> LogBertClassifier:
    """Load LogBertClassifier from model_final.pt or a training checkpoint."""
    state = torch.load(model_path, map_location="cpu", weights_only=False)
    if "optimizer" in state and cfg is not None:
        model_cfg = cfg.model
    else:
        model_cfg = ModelConfig(**state["config"])

    model = LogBertClassifier(model_cfg)
    model.load_state_dict(state["model"])
    model.eval()
    if device is not None:
        model.to(device)
    return model


def encode_tokens(token_sequences: Sequence[Sequence[str]], vocab: WordVocab) -> List[List[int]]:
    """Convert raw log-template string sequences to vocabulary token IDs."""
    return [[vocab.stoi.get(tok, vocab.unk_index) for tok in seq] for seq in token_sequences]


def _align_device_row(dev_row: Sequence[int], target_len: int, prepend_sos: bool) -> List[int]:
    if not dev_row:
        return [PAD_INDEX] * target_len
    seq = list(dev_row)
    if prepend_sos:
        seq = [seq[0]] + seq
    if len(seq) < target_len:
        seq = seq + [PAD_INDEX] * (target_len - len(seq))
    return seq[:target_len]


def _extract_device_ids_per_seq(device_ids: Optional[DeviceIdsInput]) -> Optional[List[int]]:
    if device_ids is None:
        return None
    out: List[int] = []
    for item in device_ids:
        if isinstance(item, (list, tuple)):
            out.append(int(item[0]) if item else PAD_INDEX)
        else:
            out.append(int(item))
    return out


def prepare_tensors(
    input_ids: Sequence[Sequence[int]],
    device_ids: Optional[DeviceIdsInput] = None,
    max_seq_len: Optional[int] = None,
    prepend_sos: bool = False,
    device: Optional[torch.device] = None,
) -> Tuple[torch.Tensor, torch.Tensor]:
    """Validate, optionally prepend SOS, cap to max_seq_len, and pad a batch."""
    if not input_ids:
        raise ValueError("input_ids batch must not be empty")
    if device_ids is not None and len(device_ids) != len(input_ids):
        raise ValueError("input_ids and device_ids must have the same batch size")

    prepared_ids: List[List[int]] = []
    for idx, seq in enumerate(input_ids):
        if not seq:
            raise ValueError(f"Sequence at index {idx} must not be empty")
        row = [SOS_INDEX] + list(seq) if prepend_sos else list(seq)
        if max_seq_len is not None:
            row = row[:max_seq_len]
        prepared_ids.append(row)

    cap = max(len(r) for r in prepared_ids)
    padded_ids = [r + [PAD_INDEX] * (cap - len(r)) for r in prepared_ids]

    if device_ids is None:
        padded_devs = [[PAD_INDEX] * cap for _ in prepared_ids]
    else:
        padded_devs = []
        for dev_item in device_ids:
            if isinstance(dev_item, (list, tuple)):
                padded_devs.append(_align_device_row(dev_item, cap, prepend_sos=prepend_sos))
            else:
                padded_devs.append([int(dev_item)] * cap)

    t_ids = torch.tensor(padded_ids, dtype=torch.long, device=device)
    t_devs = torch.tensor(padded_devs, dtype=torch.long, device=device)
    return t_ids, t_devs


def _decode_device(device_id: int, device_vocab: Optional[DeviceVocab]) -> Optional[str]:
    if device_vocab is None:
        return None
    if 0 <= device_id < len(device_vocab.itos):
        return device_vocab.itos[device_id]
    return device_vocab.itos[device_vocab.unk_index]


def forward_sequences(
    model: LogBertClassifier,
    input_ids: Sequence[Sequence[int]],
    device_ids: Optional[DeviceIdsInput] = None,
    device_vocab: Optional[DeviceVocab] = None,
    prepend_sos: bool = False,
    batch_size: Optional[int] = None,
    device: Optional[torch.device] = None,
) -> Dict[str, Optional[list]]:
    """Run model forward pass in eval mode and return logits, probs, and predictions."""
    if not input_ids:
        raise ValueError("input_ids batch must not be empty")
    if device_ids is not None and len(device_ids) != len(input_ids):
        raise ValueError("input_ids and device_ids must have the same batch size")

    chunk_size = len(input_ids) if (batch_size is None or batch_size <= 0) else batch_size
    logits_all: list = []
    probs_all: list = []
    pred_proba_all: list = []
    preds_all: list = []

    for start in range(0, len(input_ids), chunk_size):
        end = start + chunk_size
        sub_devs = device_ids[start:end] if device_ids is not None else None
        t_ids, t_devs = prepare_tensors(
            input_ids=input_ids[start:end],
            device_ids=sub_devs,
            max_seq_len=model.cfg.max_seq_len,
            prepend_sos=prepend_sos,
            device=device,
        )
        with torch.no_grad():
            out = model(input_ids=t_ids, device_ids=t_devs)
            logits = out["logits"]
            probs = torch.softmax(logits, dim=-1)
            preds = logits.argmax(dim=-1)

        logits_all.extend(logits.detach().cpu().tolist())
        probs_all.extend(probs.detach().cpu().tolist())
        pred_proba_all.extend(probs[:, 1].detach().cpu().tolist())
        preds_all.extend(preds.detach().cpu().tolist())

    seq_dev_ids = _extract_device_ids_per_seq(device_ids)
    seq_devices = (
        [_decode_device(d, device_vocab) for d in seq_dev_ids]
        if (seq_dev_ids is not None and device_vocab is not None)
        else None
    )

    return {
        "logits": logits_all,
        "probs": probs_all,
        "pred_proba": pred_proba_all,
        "preds": preds_all,
        "device_ids": seq_dev_ids,
        "devices": seq_devices,
    }


def _decode_token(token_id: int, vocab: Optional[WordVocab]) -> Optional[str]:
    if vocab is None:
        return None
    if 0 <= token_id < len(vocab.itos):
        return vocab.itos[token_id]
    return vocab.itos[vocab.unk_index]


def explain_root_cause(
    model: LogBertClassifier,
    input_ids: Sequence[Sequence[int]],
    device_ids: Optional[DeviceIdsInput] = None,
    vocab: Optional[WordVocab] = None,
    device_vocab: Optional[DeviceVocab] = None,
    prepend_sos: bool = False,
    top_k: Optional[int] = 10,
    aggregate_by_token: bool = True,
    return_all_positions: bool = False,
    exclude_special_tokens: bool = False,
    batch_size: Optional[int] = None,
    device: Optional[torch.device] = None,
) -> List[dict]:
    """Compute gauge-invariant per-token root-cause scores c_t = s_t * g(h_t).

    Since AttentionPooling sums s_t * h_t without softmax, the anomaly logit
    margin decomposes additively over valid positions t > 0:
        logit[1] - logit[0] = sum_t c_t + (cls_head.bias[1] - cls_head.bias[0])
    where g(h_t) = (cls_head.weight[1] - cls_head.weight[0]) · h_t.
    """
    if not input_ids:
        raise ValueError("input_ids batch must not be empty")
    if device_ids is not None and len(device_ids) != len(input_ids):
        raise ValueError("input_ids and device_ids must have the same batch size")

    seq_dev_ids = _extract_device_ids_per_seq(device_ids)
    chunk_size = len(input_ids) if (batch_size is None or batch_size <= 0) else batch_size
    results: List[dict] = []

    for start in range(0, len(input_ids), chunk_size):
        end = start + chunk_size
        sub_devs = device_ids[start:end] if device_ids is not None else None
        t_ids, t_devs = prepare_tensors(
            input_ids=input_ids[start:end],
            device_ids=sub_devs,
            max_seq_len=model.cfg.max_seq_len,
            prepend_sos=prepend_sos,
            device=device,
        )

        with torch.no_grad():
            out = model(input_ids=t_ids, device_ids=t_devs, return_hidden=True)
            logits = out["logits"]
            probs = torch.softmax(logits, dim=-1)
            preds = logits.argmax(dim=-1)
            alpha = out["attn_weights"]                # [B, L], 0 on SOS & PAD
            hidden = out["hidden_states"]              # [B, L, H]

            w_diff = model.cls_head.weight[1] - model.cls_head.weight[0]
            b_diff = float((model.cls_head.bias[1] - model.cls_head.bias[0]).item())
            g = torch.einsum("blh,h->bl", hidden, w_diff)  # [B, L]
            c = alpha * g                                   # [B, L]

        ids_cpu = t_ids.detach().cpu().tolist()
        logits_cpu = logits.detach().cpu().tolist()
        probs_cpu = probs.detach().cpu().tolist()
        preds_cpu = preds.detach().cpu().tolist()
        alpha_cpu = alpha.detach().cpu().tolist()
        g_cpu = g.detach().cpu().tolist()
        c_cpu = c.detach().cpu().tolist()

        for b in range(len(ids_cpu)):
            seq_ids = ids_cpu[b]
            seq_alpha = alpha_cpu[b]
            seq_g = g_cpu[b]
            seq_c = c_cpu[b]

            positions = []
            token_agg: Dict[int, dict] = defaultdict(lambda: {
                "count": 0,
                "total_score": 0.0,
                "max_score": float("-inf"),
            })

            for pos in range(1, len(seq_ids)):
                tok_id = seq_ids[pos]
                if tok_id <= PAD_INDEX:
                    continue
                if exclude_special_tokens and tok_id in SPECIAL_IDS:
                    continue
                score = float(seq_c[pos])
                entry = {
                    "position": pos - 1 if prepend_sos else pos,
                    "token_id": tok_id,
                    "token": _decode_token(tok_id, vocab),
                    "score": score,
                    "attn_weight": float(seq_alpha[pos]),
                    "direction_score": float(seq_g[pos]),
                }
                positions.append(entry)

                agg = token_agg[tok_id]
                agg["count"] += 1
                agg["total_score"] += score
                if score > agg["max_score"]:
                    agg["max_score"] = score

            ranked_positions = sorted(positions, key=lambda x: x["score"], reverse=True)
            if top_k is not None:
                ranked_positions = ranked_positions[:top_k]

            top_tokens = []
            if aggregate_by_token:
                for tok_id, agg in token_agg.items():
                    count = agg["count"]
                    top_tokens.append({
                        "token_id": tok_id,
                        "token": _decode_token(tok_id, vocab),
                        "count": count,
                        "total_score": agg["total_score"],
                        "mean_score": agg["total_score"] / count,
                        "max_score": agg["max_score"],
                    })
                top_tokens.sort(key=lambda x: x["total_score"], reverse=True)
                if top_k is not None:
                    top_tokens = top_tokens[:top_k]

            dev_id = seq_dev_ids[start + b] if seq_dev_ids is not None else None
            item = {
                "device_id": dev_id,
                "device": _decode_device(dev_id, device_vocab) if dev_id is not None else None,
                "pred_label": int(preds_cpu[b]),
                "pred_proba": float(probs_cpu[b][1]),
                "logits": [float(logits_cpu[b][0]), float(logits_cpu[b][1])],
                "logit_margin": float(logits_cpu[b][1] - logits_cpu[b][0]),
                "bias_margin": b_diff,
                "top_positions": ranked_positions,
                "top_tokens": top_tokens,
                "positions": positions if return_all_positions else None,
            }
            results.append(item)

    return results
