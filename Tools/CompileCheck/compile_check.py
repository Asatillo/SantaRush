#!/usr/bin/env python3
"""Offline compile check for the SantaRush Unity project (no Unity Editor/license needed).

Compiles every assembly definition in Assets/ (plus the package assemblies they depend
on: Input System, uGUI/TextMeshPro, Test Framework) with Roslyn against the real Unity
engine reference DLLs, in two passes:

  player  - Windows standalone player defines, runtime assemblies only
  editor  - UNITY_EDITOR + UNITY_INCLUDE_TESTS, all assemblies incl. Editor/test ones

It mimics Unity's asmdef rules (references by name/GUID, includePlatforms,
defineConstraints, versionDefines, precompiledReferences, Editor folders for loose
scripts). It is a fast safety net, not a replacement for opening the project in Unity.

Usage: python3 Tools/CompileCheck/compile_check.py [--unity-data DIR] [--pass player|editor|all]
Run Tools/CompileCheck/fetch_unity.sh first to populate the Unity reference cache.
Exit code is non-zero if any project assembly fails to compile.
"""
import argparse
import glob
import json
import os
import re
import shutil
import subprocess
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
UNITY_VERSION = "6000.3.30f1"
DEFAULT_CACHE = os.path.expanduser(os.environ.get("SANTARUSH_UNITY_CACHE", "~/.cache/santarush-unity/" + UNITY_VERSION))

# Assembly names used by some packages that are provided by differently named asmdefs.
ALIASES = {
    "Unity.ugui": ["UnityEngine.UI", "Unity.TextMeshPro"],
    "Unity.ugui.Editor": ["UnityEditor.UI", "Unity.TextMeshPro.Editor"],
}
# Package folders (relative to the cache) that are compiled from source when referenced.
PACKAGE_DIRS = {
    "com.unity.ugui": "BuiltInPackages/com.unity.ugui",
    "com.unity.inputsystem": "packages/com.unity.inputsystem",
    "com.unity.test-framework": "BuiltInPackages/com.unity.test-framework",
}
IMPLICIT_UI_RUNTIME = ["UnityEngine.UI"]
IMPLICIT_UI = {"UnityEngine.UI", "UnityEditor.UI", "Unity.InternalAPIEngineBridge.004", "UnityEngine.TestRunner", "UnityEditor.TestRunner"}
PACKAGE_SKIP_DIRS = {"Tests", "Samples~", "Documentation~", "DocCodeSamples.Tests"}


def version_tuple(v):
    """'6000.3.0a6' -> (6000, 3, 0, 1, 6); f/p releases sort after a/b."""
    m = re.match(r"^(\d+)(?:\.(\d+))?(?:\.(\d+))?([abfpx])?(\d+)?", v.strip())
    if not m:
        return (0,)
    rank = {"a": 0, "b": 1, "f": 2, "p": 3, "x": 2, None: 2}[m.group(4)]
    return (int(m.group(1)), int(m.group(2) or 0), int(m.group(3) or 0), rank, int(m.group(5) or 0))


def version_matches(expr, version):
    expr = expr.strip()
    if not expr:
        return True
    v = version_tuple(version)
    m = re.match(r"^([\[\(])\s*([^,]*)\s*,\s*([^\]\)]*)\s*([\]\)])$", expr)
    if m:
        lo, hi = m.group(2), m.group(3)
        if lo:
            if m.group(1) == "[" and v < version_tuple(lo):
                return False
            if m.group(1) == "(" and v <= version_tuple(lo):
                return False
        if hi:
            if m.group(4) == "]" and v > version_tuple(hi):
                return False
            if m.group(4) == ")" and v >= version_tuple(hi):
                return False
        return True
    if expr.startswith("[") and expr.endswith("]"):
        return v == version_tuple(expr[1:-1])
    return v >= version_tuple(expr)


def unity_defines(editor):
    major, minor = 6000, 3
    d = {"DEBUG", "TRACE", "UNITY_6000_3_30", "UNITY_6000_3", "UNITY_6000", "UNITY_64", "PLATFORM_ARCH_64",
         "ENABLE_INPUT_SYSTEM", "ENABLE_MONO", "NET_STANDARD_2_0", "NET_STANDARD_2_1", "NET_STANDARD",
         "NETSTANDARD2_1", "NETSTANDARD", "CSHARP_7_3_OR_NEWER", "CSHARP_7_OR_LATER", "ENABLE_PROFILER",
         "UNITY_ASSERTIONS", "DEVELOPMENT_BUILD" if not editor else "UNITY_EDITOR",
         "UNITY_STANDALONE_WIN", "UNITY_STANDALONE", "PLATFORM_STANDALONE_WIN", "PLATFORM_STANDALONE",
         "ENABLE_PHYSICS", "UNITY_POST_PROCESSING_STACK_V2"}
    d.discard("UNITY_POST_PROCESSING_STACK_V2")
    for y, n in [(5, 6), (2017, 4), (2018, 4), (2019, 4), (2020, 3), (2021, 3), (2022, 3), (2023, 3)]:
        for i in range(1, n + 1):
            d.add("UNITY_%d_%d_OR_NEWER" % (y, i))
    d.add("UNITY_5_3_OR_NEWER")
    for i in range(0, minor + 1):
        d.add("UNITY_6000_%d_OR_NEWER" % i)
    if editor:
        d |= {"UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_WIN", "UNITY_INCLUDE_TESTS"}
    return d


def constraint_ok(c, defines):
    for alt in c.split("||"):
        alt = alt.strip()
        if alt.startswith("!"):
            if alt[1:].strip() not in defines:
                return True
        elif alt in defines:
            return True
    return False


class Asm:
    def __init__(self, path, is_package):
        self.path = path
        self.dir = os.path.dirname(path)
        with open(path, encoding="utf-8-sig") as f:
            self.data = json.load(f)
        self.name = self.data["name"]
        self.is_package = is_package
        self.guid = None
        meta = path + ".meta"
        if os.path.exists(meta):
            m = re.search(r"^guid:\s*([0-9a-f]+)", open(meta).read(), re.M)
            self.guid = m.group(1) if m else None
        self.sources = []

    @property
    def editor_only(self):
        return self.data.get("includePlatforms") == ["Editor"]


def walk_sources(root, asm_dirs, skip_dirs=()):
    """Yield (path, owning_dir) for .cs files, honoring nested asmdef boundaries."""
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames[:] = [d for d in dirnames if not d.startswith(".") and not d.endswith("~") and d not in skip_dirs]
        for fn in filenames:
            if fn.endswith(".cs"):
                yield os.path.join(dirpath, fn)


def owner_dir(path, asm_dirs):
    d = os.path.dirname(path)
    while True:
        if d in asm_dirs:
            return d
        parent = os.path.dirname(d)
        if parent == d:
            return None
        d = parent


def find_csc():
    dotnet = shutil.which("dotnet") or os.path.expanduser("~/.dotnet/dotnet")
    root = os.path.dirname(os.path.realpath(dotnet))
    cands = sorted(glob.glob(os.path.join(root, "sdk", "*", "Roslyn", "bincore", "csc.dll")))
    if not cands:
        sys.exit("csc.dll not found; install the .NET 8 SDK")
    return dotnet, cands[-1]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--unity-data", default=DEFAULT_CACHE)
    ap.add_argument("--pass", dest="passes", default="all", choices=["player", "editor", "all"])
    ap.add_argument("--out", default=os.path.join(REPO, "Tools", "CompileCheck", "bin"))
    ap.add_argument("-v", "--verbose", action="store_true")
    args = ap.parse_args()
    ud = os.path.abspath(args.unity_data)
    if not os.path.isdir(os.path.join(ud, "Managed")):
        sys.exit("Unity reference cache not found at %s; run Tools/CompileCheck/fetch_unity.sh" % ud)

    manifest = json.load(open(os.path.join(REPO, "Packages", "manifest.json")))["dependencies"]
    dotnet, csc = find_csc()

    asms = {}
    assets = os.path.join(REPO, "Assets")
    for p in glob.glob(os.path.join(assets, "**", "*.asmdef"), recursive=True):
        a = Asm(p, False)
        asms[a.name] = a
    for pkg, rel in PACKAGE_DIRS.items():
        if pkg not in manifest:
            continue
        root = os.path.join(ud, rel)
        for p in glob.glob(os.path.join(root, "**", "*.asmdef"), recursive=True):
            parts = set(os.path.relpath(p, root).split(os.sep))
            if parts & PACKAGE_SKIP_DIRS or any(x.endswith("~") for x in parts):
                continue
            a = Asm(p, True)
            asms.setdefault(a.name, a)
    by_guid = {a.guid: a for a in asms.values() if a.guid}

    # Assign sources (nested asmdef folders belong to the nested assembly).
    asm_dirs = {a.dir: a for a in asms.values()}
    loose_runtime, loose_editor = [], []
    for p in walk_sources(assets, asm_dirs):
        d = owner_dir(p, asm_dirs)
        if d:
            asm_dirs[d].sources.append(p)
        else:
            rel = os.path.relpath(p, assets).split(os.sep)
            (loose_editor if "Editor" in rel[:-1] else loose_runtime).append(p)
    for pkg, rel in PACKAGE_DIRS.items():
        root = os.path.join(ud, rel)
        if os.path.isdir(root):
            for p in walk_sources(root, asm_dirs, PACKAGE_SKIP_DIRS):
                d = owner_dir(p, asm_dirs)
                if d and asm_dirs[d].is_package:
                    asm_dirs[d].sources.append(p)

    managed = os.path.join(ud, "Managed")
    engine_refs = sorted(glob.glob(os.path.join(managed, "UnityEngine", "UnityEngine.*.dll")))
    editor_refs = sorted(glob.glob(os.path.join(managed, "UnityEngine", "UnityEditor.*.dll")))
    editor_refs += [os.path.join(managed, "UnityEditor.Graphs.dll")]
    std_refs = [os.path.join(ud, "NetStandard", "ref", "2.1.0", "netstandard.dll")]
    std_refs += sorted(glob.glob(os.path.join(ud, "NetStandard", "compat", "2.1.0", "shims", "netfx", "*.dll")))
    precompiled = {
        "nunit.framework.dll": os.path.join(ud, "BuiltInPackages", "com.unity.ext.nunit", "net40", "unity-custom", "nunit.framework.dll"),
    }
    for n in ["Mono.Cecil.dll", "Mono.Cecil.Pdb.dll", "Mono.Cecil.Mdb.dll", "Mono.Cecil.Rocks.dll"]:
        precompiled[n] = os.path.join(managed, n.replace("Mono.", "Unity."))

    passes = ["player", "editor"] if args.passes == "all" else [args.passes]
    failed_project = False
    for ps in passes:
        editor = ps == "editor"
        defines = unity_defines(editor)
        outdir = os.path.join(args.out, ps)
        os.makedirs(outdir, exist_ok=True)
        built = {}
        status = {}

        def resolve_refs(a):
            # Unity references uGUI from every assembly that does not opt out of engine references.
            names = [] if a.data.get("noEngineReferences") or a.name in IMPLICIT_UI else list(IMPLICIT_UI_RUNTIME)
            if editor and not a.data.get("noEngineReferences") and a.name not in IMPLICIT_UI:
                names.append("UnityEditor.UI")
            for r in a.data.get("references", []):
                if r.startswith("GUID:"):
                    t = by_guid.get(r[5:])
                    if t:
                        names.append(t.name)
                else:
                    names.extend(ALIASES.get(r, [r]))
            return [n for n in names if n in asms]

        def active(a):
            if a.editor_only and not editor:
                return False
            inc = a.data.get("includePlatforms") or []
            exc = a.data.get("excludePlatforms") or []
            if inc and "Editor" not in inc and "WindowsStandalone64" not in inc and not editor:
                return False
            if not editor and "WindowsStandalone64" in exc:
                return False
            if editor and "Editor" in exc:
                return False
            local = defines | version_defines(a)
            return all(constraint_ok(c, local) for c in a.data.get("defineConstraints", []))

        def version_defines(a):
            out = set()
            for vd in a.data.get("versionDefines", []):
                n, e = vd["name"], vd.get("expression", "")
                if n == "Unity":
                    ok = version_matches(e, UNITY_VERSION)
                elif n.startswith("com.unity.modules."):
                    ok = n in manifest or n in ("com.unity.modules.unityanalytics",) and False
                elif n in manifest:
                    ok = version_matches(e, manifest[n]) if re.match(r"^[\d\[\(]", manifest[n]) else True
                else:
                    ok = False
                if ok:
                    out.add(vd["define"])
            return out

        def compile_asm(name, sources, refs_names, data, is_package, stack=()):
            if name in status:
                return status[name]
            status[name] = None
            out = os.path.join(outdir, name + ".dll")
            if os.path.exists(out):
                os.remove(out)
            ref_paths = []
            failed_refs = []
            for r in refs_names:
                if r in stack:
                    continue
                if build(r, stack + (name,)):
                    if r in built:
                        ref_paths.append(built[r])
                elif r in asms and active(asms[r]) and status.get(r) is False:
                    failed_refs.append(r)
            if failed_refs:
                failed = failed_refs[0]
                tag = "pkg " if is_package else "proj"
                print("[%s] %-6s %-45s SKIPPED (dependency %s failed to compile offline)" % (ps, tag, name, failed))
                status[name] = False
                return False
            local = defines | version_defines_for(data)
            if name.startswith("Unity.TextMeshPro") and version_tuple(UNITY_VERSION) >= version_tuple("6000.0"):
                local.add("TEXTCORE_FONT_ENGINE_1_5_OR_NEWER")
            prec = []
            if data.get("overrideReferences"):
                for pr in data.get("precompiledReferences", []):
                    if pr in precompiled:
                        prec.append(precompiled[pr])
            if "TestAssemblies" in data.get("optionalUnityReferences", []):
                prec.append(precompiled["nunit.framework.dll"])
            refs = std_refs + engine_refs + (editor_refs if editor else []) + prec + ref_paths
            rsp = os.path.join(outdir, name + ".rsp")
            with open(rsp, "w") as f:
                f.write("-nologo\n-target:library\n-nostdlib+\n-langversion:9.0\n-deterministic\n-debug-\n")
                f.write("-nowarn:1701,1702,0618,0649,0169,0414,0067,0105,1591,8632\n")
                if data.get("allowUnsafeCode"):
                    f.write("-unsafe+\n")
                f.write('-out:"%s"\n' % out)
                f.write("-define:%s\n" % ";".join(sorted(local)))
                for r in refs:
                    if os.path.exists(r):
                        f.write('-r:"%s"\n' % r)
                for s in sources:
                    f.write('"%s"\n' % s)
            if not sources:
                status[name] = True
                tag = "pkg " if is_package else "proj"
                print("[%s] %-6s %-45s OK (0 files, no sources)" % (ps, tag, name))
                return True
            res = subprocess.run([dotnet, csc, "@" + rsp], capture_output=True, text=True)
            ok = res.returncode == 0
            lines = [l for l in (res.stdout + "\n" + res.stderr).splitlines() if l.strip()]
            errs = [l for l in lines if re.search(r"\berror CS\d+", l)]
            warns = [l for l in lines if re.search(r"\bwarning CS\d+", l)]
            tag = "pkg " if is_package else "proj"
            print("[%s] %-6s %-45s %s (%d files, %d warnings)" % (ps, tag, name, "OK" if ok else "FAILED", len(sources), len(warns)))
            if not is_package or args.verbose:
                for l in (errs + warns if not is_package else errs)[:200]:
                    print("    " + l.replace(REPO + os.sep, ""))
            elif not ok:
                for l in errs[:20]:
                    print("    " + l)
            status[name] = ok
            if ok:
                built[name] = out
            return ok

        def version_defines_for(data):
            fake = type("X", (), {})()
            fake.data = data
            return version_defines(fake)

        def build(name, stack=()):
            a = asms.get(name)
            if a is None or not active(a):
                return False
            return compile_asm(name, a.sources, resolve_refs(a), a.data, a.is_package, stack)

        project = [a for a in asms.values() if not a.is_package]
        for a in sorted(project, key=lambda x: x.name):
            if not active(a):
                continue
            if not build(a.name):
                failed_project = True
        auto = [a.name for a in project if a.data.get("autoReferenced", True) and active(a) and a.name in built]
        auto += [n for n in ("UnityEngine.UI", "Unity.TextMeshPro", "Unity.InputSystem") if build(n)]
        if editor:
            auto += [n for n in ("UnityEditor.UI", "Unity.TextMeshPro.Editor") if build(n)]
        if loose_runtime:
            if not compile_asm("Assembly-CSharp", loose_runtime, auto, {}, False):
                failed_project = True
        if editor and loose_editor:
            if not compile_asm("Assembly-CSharp-Editor", loose_editor, auto + (["Assembly-CSharp"] if "Assembly-CSharp" in built else []), {}, False):
                failed_project = True
    print("RESULT:", "FAILED" if failed_project else "OK")
    sys.exit(1 if failed_project else 0)


if __name__ == "__main__":
    main()
