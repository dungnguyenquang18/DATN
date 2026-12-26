"""
Xuất từ vựng mẫu log (vocab.pkl) và danh sách thiết bị (dev_vocab.pkl) ra file SQL để nạp vào CSDL.

CHẠY TRONG CONTAINER CÁCH LY (pickle có thể chạy mã khi nạp, không bao giờ mở trực tiếp trên máy):
  docker run --rm --network none --read-only -v <noc-data>:/data:ro -v <tools>:/tools:ro -v <out>:/out art-pkl-inspect \
      python -I /tools/export_vocab.py

Hai file pkl tham chiếu lớp tự định nghĩa (model_architecture.*) nên dùng bộ nạp thay lớp lạ bằng lớp rỗng, không import mã nào.
Ra:
  /out/vocab.sql   upsert vào từ điển ĐẦU TIÊN (Id nhỏ nhất) + cập nhật IP thiết bị. Chỉ dùng khi khởi tạo hệ thống: nó ghi đè nội dung từ điển đó.
  /out/vocab.json  mảng mẫu log theo thứ tự mã. Từ điển của mô hình mới thì nhập tệp này trên trang Phiên bản mô hình, không chạy SQL.
  /out/vocab_stats.txt
"""
import json
import pickle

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


def load(path):
    return Loader(open(path, 'rb')).load()._state


def q(s):
    return "'" + s.replace("'", "''") + "'"


vocab = load('/data/vocab.pkl')
devs = load('/data/dev_vocab.pkl')
itos, dev_itos = vocab['itos'], devs['itos']

out = ['\\set ON_ERROR_STOP on', 'BEGIN;',
       "UPDATE \"LogDictionaries\" SET \"ConceptCount\" = %d, \"LastModifiedAt\" = now() WHERE \"Id\" = (SELECT min(\"Id\") FROM \"LogDictionaries\");" % len(itos),
       'CREATE TEMP TABLE st(cid int, content text);']
for i in range(0, len(itos), 500):
    rows = ','.join('(%d,%s)' % (j, q(itos[j])) for j in range(i, min(i + 500, len(itos))))
    out.append('INSERT INTO st VALUES %s;' % rows)
out.append('''INSERT INTO "LogTemplates"("DictionaryId","ConceptId","Content","GuidId","CreatedAt","LastModifiedAt")
 SELECT (SELECT min("Id") FROM "LogDictionaries"), cid, content, gen_random_uuid(), now(), now() FROM st
 ON CONFLICT ("DictionaryId","ConceptId") DO UPDATE SET "Content" = EXCLUDED."Content", "LastModifiedAt" = now();''')

# IP thật của thiết bị: chỉ sửa thiết bị đã có (ExternalId = chỉ số trong dev_vocab) và chưa bị IP đó chiếm
out.append('CREATE TEMP TABLE sd(ext int, ip text);')
real = [(i, dev_itos[i]) for i in range(2, len(dev_itos))]
for i in range(0, len(real), 500):
    out.append('INSERT INTO sd VALUES %s;' % ','.join('(%d,%s)' % (e, q(ip)) for e, ip in real[i:i + 500]))
out.append('''UPDATE "Devices" d SET "Ip" = sd.ip, "LastModifiedAt" = now() FROM sd
 WHERE d."ExternalId" = sd.ext AND d."Ip" <> sd.ip AND NOT EXISTS (SELECT 1 FROM "Devices" o WHERE o."Ip" = sd.ip);''')
out.append('SELECT (SELECT count(*) FROM "LogTemplates") AS templates, (SELECT count(*) FROM "Devices" WHERE "Ip" NOT LIKE \'10.0.%\') AS devices_real_ip;')
out.append('COMMIT;')
open('/out/vocab.sql', 'w', encoding='utf8').write('\n'.join(out) + '\n')
json.dump(list(itos), open('/out/vocab.json', 'w', encoding='utf8'), ensure_ascii=False)
open('/out/vocab_stats.txt', 'w').write('concepts=%d devices=%d specials=%s\n' % (len(itos), len(dev_itos) - 2, itos[:5]))
print('concepts', len(itos), 'devices', len(dev_itos) - 2)
