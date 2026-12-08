#!/usr/bin/env python3
"""Create missing Unity .meta files under Assets/ (for authoring without the Editor).

Unity normally generates these. When files are added from a machine without the
Editor, run `python3 Tools/generate_meta.py` before committing so every asset has a
stable GUID. Existing .meta files are never modified. `--check` exits non-zero if
any asset is missing its .meta (used by CI).
"""
import os
import sys
import uuid

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets")

FOLDER = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
MONO = """fileFormatVersion: 2
guid: {guid}
MonoImporter:
  externalObjects: {{}}
  serializedVersion: 2
  defaultReferences: []
  executionOrder: 0
  icon: {{instanceID: 0}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
ASMDEF = """fileFormatVersion: 2
guid: {guid}
AssemblyDefinitionImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
TEXT = """fileFormatVersion: 2
guid: {guid}
TextScriptImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
DEFAULT = """fileFormatVersion: 2
guid: {guid}
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""
BY_EXT = {".cs": MONO, ".asmdef": ASMDEF, ".asmref": ASMDEF, ".md": TEXT, ".txt": TEXT, ".json": TEXT}


def hidden(name):
    return name.startswith(".") or name.endswith("~")


def missing():
    out = []
    for dirpath, dirnames, filenames in os.walk(ROOT):
        dirnames[:] = sorted(d for d in dirnames if not hidden(d))
        for name in dirnames + sorted(filenames):
            if hidden(name) or name.endswith(".meta"):
                continue
            path = os.path.join(dirpath, name)
            if not os.path.exists(path + ".meta"):
                out.append(path)
    return out


def main():
    paths = missing()
    if "--check" in sys.argv:
        for p in paths:
            print("missing .meta:", os.path.relpath(p, os.path.join(ROOT, "..")))
        sys.exit(1 if paths else 0)
    for p in paths:
        template = FOLDER if os.path.isdir(p) else BY_EXT.get(os.path.splitext(p)[1].lower(), DEFAULT)
        with open(p + ".meta", "w", newline="\n") as f:
            f.write(template.format(guid=uuid.uuid4().hex))
        print("created", os.path.relpath(p + ".meta", os.path.join(ROOT, "..")))


if __name__ == "__main__":
    main()
