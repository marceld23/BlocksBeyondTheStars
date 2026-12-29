"""Compiles the URP passes of the given shaders with Windows' own d3dcompiler (ps_5_0 / vs_5_0). No Unity start, seconds instead of minutes.

  uv run --no-project python tools/workbench/shader_check.py <shader name without .shader> [more names]

The packages (URP, core) are read from a worktree whose client/Library exists: this one, else <main checkout>-preview, else the main
checkout; BBTS_SHADER_PACKAGES names another client folder. It finds errors and warnings of the desktop variants. It says nothing about
WebGL, Vulkan, Metal or the look.
"""

import ctypes as C
import os
import pathlib
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor

ROOT = pathlib.Path(__file__).resolve().parents[2]
SH = ROOT / "client/Assets/BlocksBeyondTheStars/Shaders"


def package_folder():
    if os.environ.get("BBTS_SHADER_PACKAGES"):
        return pathlib.Path(os.environ["BBTS_SHADER_PACKAGES"])
    git = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "--path-format=absolute", "--git-common-dir"], check=True, capture_output=True, text=True)
    main = pathlib.Path(git.stdout.strip()).parent
    for tree in (ROOT, main.with_name(main.name + "-preview"), main):
        if (tree / "client/Library/PackageCache").exists():
            return tree / "client"
    sys.exit("No worktree has client/Library/PackageCache yet: open client/ in Unity once.")


def built_in_packages():
    found = subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "scripts/resolve-unity.ps1")], check=True, capture_output=True, text=True)
    return pathlib.Path(found.stdout.strip().splitlines()[-1]).parent / "Data/Resources/PackageManager/BuiltInPackages"


W, BUILTIN = package_folder(), built_in_packages()


def resolve(name, base):
    if name.startswith("Packages/"):
        pkg, rest = name[9:].split("/", 1)
        for root in [*(W / "Library/PackageCache").glob(pkg + "@*"), W / "Library/PackageCache" / pkg, BUILTIN / pkg]:
            if (root / rest).exists():
                return root / rest
        return None
    for d in (base, SH):
        if (d / name).exists():
            return (d / name).resolve()
    return None


def noarg():
    found = set()
    for d in [
        *(W / "Library/PackageCache").glob("com.unity.render-pipelines.core@*"),
        *(W / "Library/PackageCache").glob("com.unity.render-pipelines.universal@*"),
    ]:
        for f in d.rglob("*.hlsl"):
            found |= set(re.findall(rb"(?m)^[ \t]*#[ \t]*define[ \t]+(\w+)\(\)", f.read_bytes()))
    return [(n, None) for n in found]


NOARG = noarg()
INC = re.compile(r'^[ \t]*#[ \t]*include(?:_with_pragmas)?[ \t]+"([^"]+)"', re.MULTILINE)
D3D = C.WinDLL("d3dcompiler_47")
HR = C.c_long
OPEN = C.WINFUNCTYPE(HR, C.c_void_p, C.c_int, C.c_char_p, C.c_void_p, C.POINTER(C.c_void_p), C.POINTER(C.c_uint))
CLOSE = C.WINFUNCTYPE(HR, C.c_void_p, C.c_void_p)


class VT(C.Structure):
    _fields_ = [("Open", OPEN), ("Close", CLOSE)]


class INCLUDE(C.Structure):
    _fields_ = [("vt", C.POINTER(VT))]


class MACRO(C.Structure):
    _fields_ = [("n", C.c_char_p), ("d", C.c_char_p)]


def blob(p):
    if not p:
        return b""
    vt = C.cast(C.cast(p, C.POINTER(C.c_void_p))[0], C.POINTER(C.c_void_p))
    ptr = C.WINFUNCTYPE(C.c_void_p, C.c_void_p)(vt[3])(p)
    n = C.WINFUNCTYPE(C.c_size_t, C.c_void_p)(vt[4])(p)
    return C.string_at(ptr, n)


def compile_one(src, name, entry, stage, extra, keep):
    dirs, bufs = {}, {}

    def op(this, typ, fn, parent, out, n):
        f = fn.decode()
        base = dirs.get(parent, SH)
        p = resolve(f, base)
        if p is None:
            keep.append(f"missing include {f}")
            return -2147467259
        data = p.read_bytes().replace(b"#include_with_pragmas", b"#include").lstrip(b"\xef\xbb\xbf")
        data = re.sub(rb"(?m)^[ \t]*#pragma (?!pack|warning).*$", b"", data)
        for nm, val in NOARG:
            data = re.sub(rb"(?m)^([ \t]*#[ \t]*define[ \t]+" + nm + rb")\(\)", rb"\1", data)
            data = re.sub(rb"\b" + nm + rb"\(\)", nm, data)
        b = C.create_string_buffer(data, len(data) + 1)
        a = C.addressof(b)
        bufs[a] = b
        dirs[a] = p.parent
        out[0] = a
        n[0] = len(data)
        return 0

    o, c = OPEN(op), CLOSE(lambda t, d: 0)
    vt = VT(o, c)
    inc = INCLUDE(C.pointer(vt))
    defs = [
        ("SHADER_API_D3D11", "1"),
        ("UNITY_COMPILER_HLSL", "1"),
        ("UNITY_VERSION", "60007000"),
        ("SHADER_TARGET", "50"),
        ("SHADER_AVAILABLE_COMPUTE", "1"),
        ("SHADER_STAGE_" + ("FRAGMENT" if stage == "ps" else "VERTEX"), "1"),
        ("UNITY_REVERSED_Z", "1"),
        ("UNITY_UV_STARTS_AT_TOP", "1"),
        ("SHADER_API_DESKTOP", "1"),
    ] + [(k, "1") for k in extra]
    m = (MACRO * (len(defs) + 1))(*[MACRO(k.encode(), v.encode()) for k, v in defs], MACRO(None, None))
    code, err = C.c_void_p(), C.c_void_p()
    s = src.encode()
    hr = D3D.D3DCompile(
        s, C.c_size_t(len(s)), name.encode(), m, C.byref(inc), entry.encode(), (stage + "_5_0").encode(), 1 << 12, 0, C.byref(code), C.byref(err)
    )
    return hr, blob(err).decode(errors="replace")


def passes(path):
    t = path.read_text(encoding="utf-8")
    parts = re.split(r"(?m)^\s*SubShader\b", t)
    urp = next((p for p in parts[1:] if "UniversalPipeline" in p), None)
    if urp is None:
        return
    share = "\n".join(re.findall(r"HLSLINCLUDE(.*?)ENDHLSL", t, re.DOTALL))
    for n, body in enumerate(re.findall(r"HLSLPROGRAM(.*?)ENDHLSL", urp, re.DOTALL)):
        yield n, share + body


def job(a):
    path, n, src, extra = a
    out = []
    for stage, key in (("vs", "vertex"), ("ps", "fragment")):
        m = re.search(r"#pragma\s+" + key + r"\s+(\w+)", src)
        if not m:
            continue
        body = re.sub(r"(?m)^[ \t]*#pragma .*$", "", src).replace("#include_with_pragmas", "#include")
        keep = []
        hr, msg = compile_one(body, path.name, m[1], stage, extra, keep)
        lines = [l for l in msg.splitlines() if ("error" in l or path.name in l or "Assets" in l)][:3]
        out.append(
            (
                f"{'ok  ' if hr >= 0 else 'FAIL'} {path.name} pass {n} {stage} {'+'.join(extra)}",
                hr,
                keep + (lines if hr < 0 else [l for l in lines if "warning" in l]),
            )
        )
    return out


if __name__ == "__main__":
    names = sys.argv[1:]
    if not names:
        sys.exit(__doc__)
    jobs = []
    for nm in names:
        for n, src in passes(SH / (nm + ".shader")):
            jobs.append((SH / (nm + ".shader"), n, src, ()))
            if "_MAIN_LIGHT_SHADOWS" in src:
                jobs.append((SH / (nm + ".shader"), n, src, ("_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT")))
    bad = 0
    with ThreadPoolExecutor(4) as ex:
        for res in ex.map(job, jobs):
            for head, hr, lines in res:
                bad += hr < 0
                if hr < 0 or lines:
                    print(head, *["   " + l[:230] for l in lines], sep="\n")
    print(f"{len(jobs)} pass variants, {bad} failed")
    sys.exit(1 if bad or not jobs else 0)
