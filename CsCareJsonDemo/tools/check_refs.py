#!/usr/bin/env python3
# Kiểm tra toàn vẹn tham chiếu danh mục sau khi seed:
#  - chitieu.manhom  phải tồn tại trong cs_dm_nhom
#  - chitieu.type_dm (khi kieunhap=DM) phải có giá trị trong cs_dm_giatri[type=type_dm]
#  - nhom.maso_cha (nếu có) phải tồn tại
#  - phieu.cot[].giatri key phải là chỉ tiêu hợp lệ và áp dụng cho maloai của phiếu
import json, re, os, glob, sys

ROOT = os.path.join(os.path.dirname(__file__), '..', 'DemoData')

def load(path):
    with open(path, encoding='utf-8') as fh:
        raw = fh.read()
    raw = re.sub(r'/\*.*?\*/', '', raw, flags=re.S)
    raw = re.sub(r'(^|\s)//.*$', r'\1', raw, flags=re.M)
    return json.loads(raw)

def t(name):
    return load(os.path.join(ROOT, 'Tables', name))

nhom = t('cs_dm_nhom.jsonc')
chitieu = t('cs_dm_chitieu.jsonc')
giatri = t('cs_dm_giatri.jsonc')
mahoa = t('cs_dm_mahoa.jsonc')

nhom_ids = {n['maso'] for n in nhom}
giatri_types = {}
for g in giatri:
    giatri_types.setdefault(g['type'], set()).add(g['maso'])

errors = []

# 1. nhom.maso_cha
for n in nhom:
    if n.get('maso_cha') and n['maso_cha'] not in nhom_ids:
        errors.append("nhom '%s' -> maso_cha khong ton tai: %s" % (n['maso'], n['maso_cha']))

# 2. chitieu.manhom + type_dm
for c in chitieu:
    if c['manhom'] not in nhom_ids:
        errors.append("chitieu '%s' -> manhom khong ton tai: %s" % (c['maso'], c['manhom']))
    if c['kieunhap'] == 'DM':
        td = c.get('type_dm')
        if not td:
            errors.append("chitieu '%s' kieunhap=DM nhung thieu type_dm" % c['maso'])
        elif td not in giatri_types:
            errors.append("chitieu '%s' -> type_dm khong co gia tri nao: %s" % (c['maso'], td))

# 3. Thong ke
n_c1 = sum(1 for c in chitieu if 'CS_C1' in c.get('apdung', {}))
n_c23 = sum(1 for c in chitieu if 'CS_C23' in c.get('apdung', {}))

print("=== Thong ke danh muc ===")
print("Nhom      :", len(nhom))
print("Chi tieu  :", len(chitieu), "(CS_C1=%d, CS_C23=%d)" % (n_c1, n_c23))
print("Gia tri   :", len(giatri), "trong", len(giatri_types), "type:", ", ".join(sorted(giatri_types)))
print("Ma hoa    :", len(mahoa))

# 4. Kiem tra du lieu phieu mau
print("\n=== Kiem tra phieu mau ===")
chitieu_by_maloai = {}
for c in chitieu:
    for ml in c.get('apdung', {}):
        chitieu_by_maloai.setdefault(ml, set()).add(c['maso'])

for pf in sorted(glob.glob(os.path.join(ROOT, 'Phieu', '*.jsonc'))):
    p = load(pf)
    ml = p['maloai']
    valid = chitieu_by_maloai.get(ml, set())
    unknown = set()
    for cot in p.get('cot', []):
        for k in (cot.get('giatri') or {}):
            if k not in valid:
                unknown.add(k)
    name = os.path.basename(pf)
    if unknown:
        print("  %s (%s): %d cot - CHI TIEU LA: %s" % (name, ml, len(p.get('cot', [])), ", ".join(sorted(unknown))))
    else:
        print("  %s (%s): %d cot - OK" % (name, ml, len(p.get('cot', []))))

if errors:
    print("\n=== LOI THAM CHIEU (%d) ===" % len(errors))
    for e in errors:
        print("  -", e)
    sys.exit(1)
print("\nOK: khong co loi tham chieu danh muc.")
