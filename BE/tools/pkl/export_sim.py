"""
Xuất dữ liệu phát lại cho simulator từ file ngày của dataset (cửa sổ 15 phút trượt mỗi 5 phút).

Mỗi thiết bị được tách thành các ĐOẠN 5 PHÚT liên tiếp: cửa sổ k chứa các token của đoạn k-2, k-1, k nên đoạn k là phần
của cửa sổ k KHÔNG nằm trong cửa sổ k-1 (phần đầu cửa sổ k trùng phần đuôi cửa sổ k-1). Mỗi đoạn mang nhãn sự cố của cửa sổ kết thúc tại nó.
Tự kiểm tra: ghép 3 đoạn liền nhau phải ra đúng cửa sổ gốc; in tỉ lệ khớp.

CHẠY TRONG CONTAINER CÁCH LY:
  docker run --rm --network none --read-only -v <noc-data>:/data:ro -v <tools>:/tools:ro -v <out>:/out art-pkl-inspect \
      python -I /tools/export_sim.py /data/test_org/2025-12-21.pkl /out/sim-2025-12-21.json.gz
Cần /data/dev_vocab.pkl để đổi mã thiết bị sang IP.
"""
import gzip
import json
import pickle
import sys
from collections import defaultdict
from datetime import timezone, timedelta

SAFE = {('collections', 'OrderedDict'), ('collections', 'defaultdict'), ('collections', 'Counter'),
        ('builtins', 'set'), ('builtins', 'dict'), ('builtins', 'list'), ('builtins', 'tuple'), ('builtins', 'frozenset')}


class Stub:
    def __init__(self, *a, **k): pass
    def __setstate__(self, s): self._state = s


class Loader(pickle.Unpickler):
    def find_class(self, module, name):
        if (module, name) in SAFE:
            return super().find_class(module, name)
        return type(name, (Stub,), {})


src, dst = sys.argv[1], sys.argv[2]
dev_itos = Loader(open('/data/dev_vocab.pkl', 'rb')).load()._state['itos']
windows = pickle.load(open(src, 'rb'))   # file ngày của dataset là list/DataFrame thuần, không có lớp tự định nghĩa

STEP = timedelta(minutes=5)
by_dev = defaultdict(list)
for toks, ts, dev, label, _templates in windows:
    by_dev[int(dev)].append((ts.astimezone(timezone.utc), [int(t) for t in toks], int(label)))

devices, total_pairs, pairs_ok, no_overlap, rebuilt_ok, rebuilt_n = [], 0, 0, 0, 0, 0
for dev, ws in sorted(by_dev.items()):
    ws.sort(key=lambda w: w[0])
    chunks = []          # (ts_end, tokens, label)
    for i, (ts, toks, lab) in enumerate(ws):
        prev = ws[i - 1] if i else None
        if prev is not None and ts - prev[0] == STEP:
            p = prev[1]
            # các độ dài trùng hợp lệ o (toks[:o] == p[-o:]). Phần trùng thật = đoạn k-2 + đoạn k-1 nên ưu tiên giá trị đó
            # nếu hợp lệ (chuỗi lặp làm nhiều o cùng khớp); không biết thì lấy o lớn nhất.
            cand = [k for k in range(min(len(toks), len(p)), 0, -1) if toks[:k] == p[-k:]]
            expected = None
            if i >= 2 and ws[i - 1][0] - ws[i - 2][0] == STEP:
                expected = len(chunks[i - 2][1]) + len(chunks[i - 1][1])
            o = expected if expected in cand else (cand[0] if cand else 0)
            total_pairs += 1
            if o == 0:
                no_overlap += 1
            new = toks[o:]
        else:
            new = toks          # đầu ngày hoặc có khoảng trống: dùng nguyên cửa sổ
        chunks.append((ts, new, lab))

    # kiểm tra: ghép lại 3 đoạn liên tiếp (đúng 5 phút một đoạn) phải ra cửa sổ gốc
    for i in range(2, len(chunks)):
        if chunks[i][0] - chunks[i - 2][0] == 2 * STEP and chunks[i - 1][0] - chunks[i - 2][0] == STEP:
            rebuilt_n += 1
            if chunks[i - 2][1] + chunks[i - 1][1] + chunks[i][1] == ws[i][1]:
                rebuilt_ok += 1

    devices.append({
        'ext': dev,
        'ip': dev_itos[dev] if dev < len(dev_itos) else 'unknown-%d' % dev,
        'chunks': [{'t': ts.strftime('%Y-%m-%dT%H:%M:%SZ'), 'c': toks, 'y': lab} for ts, toks, lab in chunks],
    })

out = {'source': src.split('/')[-1], 'stepMinutes': 5, 'devices': devices}
with gzip.open(dst, 'wt', encoding='utf8') as f:
    json.dump(out, f, separators=(',', ':'))

n_chunks = sum(len(d['chunks']) for d in devices)
n_inc = sum(1 for d in devices for c in d['chunks'] if c['y'])
print('devices', len(devices), 'chunks', n_chunks, 'incident chunks', n_inc,
      'devices with incident', sum(1 for d in devices if any(c['y'] for c in d['chunks'])))
print('cap cua so lien tiep', total_pairs, 'khong tim thay phan trung', no_overlap)
print('ghep lai 3 doan == cua so goc: %d/%d' % (rebuilt_ok, rebuilt_n))
