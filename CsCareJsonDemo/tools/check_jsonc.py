#!/usr/bin/env python3
# Kiểm tra cú pháp JSONC: bỏ comment // và /* */ rồi parse.
import json, re, sys, glob, os

def strip_jsonc(text):
    text = re.sub(r'/\*.*?\*/', '', text, flags=re.S)
    text = re.sub(r'(^|\s)//.*$', r'\1', text, flags=re.M)
    return text

root = os.path.join(os.path.dirname(__file__), '..', 'DemoData')
files = sorted(glob.glob(os.path.join(root, '**', '*.jsonc'), recursive=True))
ok, fail = 0, 0
for f in files:
    with open(f, encoding='utf-8') as fh:
        raw = fh.read()
    try:
        json.loads(strip_jsonc(raw))
        print('PASS', os.path.relpath(f, root))
        ok += 1
    except Exception as e:
        print('FAIL', os.path.relpath(f, root), '->', e)
        fail += 1
print('\nTotal: %d PASS, %d FAIL' % (ok, fail))
sys.exit(1 if fail else 0)
