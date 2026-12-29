# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Pure-PyTorch reimplementation of the DeviceIncidents **LogBERT** pipeline — a
BERT-style transformer for **anomaly/incident detection over device log
sequences**. It deliberately removes the HuggingFace dependency: the old
`Trainer` + `BucketTrainer` + 4 `TrainerCallback`s and
`LogBertForSequenceClassification` are replaced by a hand-written `Trainer`
loop and a plain `LogBertClassifier` whose `forward` returns a dict (not a
`SequenceClassifierOutput`). When editing, the design intent is to stay
behavior-compatible with that old repo — several comments point at the exact
old file/line being mirrored, and the empirical constants (e.g. the `0.68` DDP
LR scale, `alpha_causal_lm=0.1`, `max_grad_norm=1.0`) are kept on purpose.

## Environment & commands

Shared venv (Python 3.12, has torch/pytest): `/home/dungnq/study/5Y1S/meobtnx/.venv`

```bash
source /home/dungnq/study/5Y1S/meobtnx/.venv/bin/activate
# or call the interpreter directly for one-off commands:
/home/dungnq/study/5Y1S/meobtnx/.venv/bin/python
```

- **Run all tests:** `pytest` (config in `pytest.ini`; `-q`, `testpaths=tests`)
- **Single test:** `pytest tests/test_model.py -v` or `pytest tests/test_model.py::test_name`
- **End-to-end smoke test (no real data, runs in seconds):** `bash run_smoke.sh`
  — this generates synthetic data, trains, predicts, and plots against
  `configs/smoke.py`. Use it to verify the whole flow after changes. The
  `make_mock_data.py` and `visualize_weights.py` lines are commented out in the
  script; run the former once first if `mock_data/` is empty:
  `python scripts/make_mock_data.py --out mock_data/ --seed 0`.
- **Train:** `python scripts/train.py --config configs/<exp>.py`
- **Train (DDP):** `torchrun --nproc_per_node=2 scripts/train.py --config configs/<exp>.py`
- **Predict/eval:** `python scripts/predict.py --config configs/<exp>.py --model outputs/<exp>/model_final.pt`
- **Plots:** `python scripts/plot_loss.py --history outputs/<exp>/history.json --output-dir outputs/<exp>/plots/`
  and `python scripts/visualize_weights.py --model outputs/<exp>/model_final.pt --output-dir outputs/<exp>/plots/`
  (the latter renders `AttentionPooling`'s per-token `alpha` for root-cause analysis).

`mock_data/` and `outputs/` are gitignored — safe to delete and regenerate.

## Configuration model

There are **no hyperparameter CLI flags**. An experiment is one Python file in
`configs/` that instantiates the three dataclasses from `logbert/config.py`:
`ModelConfig`, `DataConfig`, `TrainConfig`. `scripts/train.py` imports the file
by path (`load_config_module`) and requires the module-level names `model`,
`data`, `train`. To create an experiment, copy `configs/default.py` and edit in
place. `configs/smoke.py` is the tiny-model reference for local runs.

Two config fields are placeholders filled at runtime, not in the file:
`model.vocab_size = len(vocab)` and `model.num_devices = len(device_vocab)`.
Leave them `0`/`1` in configs.

## Architecture & data flow

**Data (`logbert/data/`, `logbert/vocab.py`):**
- Input is `.pkl` "parts" of log sequences loaded via `load_pkl_dir` (globs
  `**/*.pkl`, concatenates). Each item is a tuple normalized by
  `_normalize_tuple` into `(tokens, window, device, label)`; the code tolerates
  2–5-element variants (a missing label becomes `-1`).
- Vocabs are also pickles from the old repo. `WordVocab`/`DeviceVocab.load_vocab`
  use a custom `_RenamingUnpickler` that remaps old
  `model_architecture.vocab_builder.*` class paths onto `logbert/vocab.py` — so
  those class names must keep existing here. Reserved ids: `pad=0, unk=1,
  eos=2, sos=3, mask=4`.
- `LogSequenceDataset.__getitem__` prepends SOS and (optionally) BERT-masks
  input tokens. It does **not** build labels — `LogCollator` builds the causal
  next-token target (`tokens[1:] + [eos]`) and pads a batch to its longest
  sequence (capped at `seq_len`). `dataset.lengths` (token count + 1 for SOS) is
  the contract consumed by the sampler.
- `BucketBatchSampler` sorts by length into batches to minimize padding, then
  shuffles batch order. **DDP-critical:** it pads the batch list to a multiple
  of `world_size` (repeating batches) so every rank yields the same batch count
  — mismatched counts previously caused `cudaErrorIllegalAddress`.

**Model (`logbert/model/`):** `LogBertClassifier` (in `logbert.py`) wraps:
- `BERT` backbone = `BERTEmbedding` (token + sinusoidal positional, optional
  device embedding) + N `TransformerBlock`s. `causal=True` makes attention
  causal, turning the LM head into a true autoregressive next-log predictor.
- `AttentionPooling` — content-based pooling over the length axis producing
  `[B,H]` plus per-token importance weights `alpha` (the successor to the old
  `Interpolate + linear1`; used for root-cause analysis). It masks the SOS
  position and pads, and is initialized to behave as average pooling at step 0
  (`init_as_avg_pooling`).
- Two heads: `cls_head` (sequence classification, `num_labels=2`) and optional
  `causal_lm_head` (`CausalLogModel`). Total loss = `loss_cls + alpha_causal_lm *
  loss_causal`. `forward` returns
  `{logits, loss, loss_cls, loss_causal, attn_weights}`.
- Weight init mirrors the old HF `post_init` (normal(0, 0.02), zero bias),
  applied *after* the pooling avg-init on purpose.
- `set_class_weight` registers a `class_weight` buffer used **only in train
  mode**; `_save_final` strips it from `model_final.pt` so a fresh model can
  `load_state_dict` without an unexpected-key error.
- `embedding._safe_clamp_indices` clamps out-of-range token/device ids to
  prevent CUDA illegal-memory access under DDP (keep this — it's a real crash
  guard, not defensive noise).

**Training (`logbert/training/`):** `Trainer.fit` is a plain top-to-bottom loop:
gradient accumulation (`grad_accum_steps`), optional bf16 autocast (CUDA only),
grad clipping, `AdamW` + warmup scheduler (`linear`/`cosine`/
`constant_with_warmup`), end-of-epoch or step-interval eval/save, and eval-loss
early stopping. Under DDP it wraps the model, scales LR by `world_size * 0.68`,
and `all_reduce`s eval metrics. Logging writes both `history.json` (consumed by
`plot_loss.py`) and TensorBoard. `log_every`/`eval_every`/`save_every` are in
optimizer steps; `0` means "at end of epoch".

**Checkpoints (`training/checkpoint.py`):** single `.pt` files holding
weights + optimizer + scheduler + counters + RNG state (python/numpy/torch/cuda),
written atomically via a `.tmp` rename. Rotated to `save_total_limit`. Two
different artifacts exist: rotating `checkpoints/ckpt_step_N.pt` (full resume
state; set `TrainConfig.resume_from` to one to resume) vs. `model_final.pt`
(weights + config only, for inference). `predict.py`/`load_model` distinguishes
them by the presence of an `"optimizer"` key.

**Eval outputs (`scripts/predict.py`, `logbert/metrics.py`):** runs inference on
`data.test_dir`, writes `predictions.parquet` (ip/timestamp/pred_proba/labels,
timestamps in `Asia/Ho_Chi_Minh`) plus ROC-AUC, precision-coverage gain chart,
and confusion-matrix PNGs next to the model.

## Conventions & gotchas

- Scripts add the repo root to `sys.path` at import time; `predict.py`
  additionally imports `load_config_module` from `train.py`, so run scripts from
  the repo root.
- Some comments and docstrings are in Vietnamese (esp. `AttentionPooling`) —
  keep them; they carry design intent.
- Identifiers use `causal`/`causal_lm` (renamed from the old `mlm`/`mask_lm`);
  don't reintroduce the old names.
- Tests cover every module (`tests/test_*.py`) and mostly run on CPU with mock
  data — run `pytest` and `bash run_smoke.sh` before claiming a change works.
- `docs/superpowers/specs/` and `docs/superpowers/plans/` hold the written
  design docs behind past changes (e.g. the `AttentionPooling` spec). Read the
  relevant one before reworking a component it covers.
