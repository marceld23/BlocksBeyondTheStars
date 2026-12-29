"""Compiles all client scripts of this worktree with Unity's own compiler, without starting Unity (about a minute, mostly the libraries).

  uv run --no-project python tools/workbench/job_queue.py light <who> -- uv run --no-project python tools/workbench/client_compile_check.py
  options: --reference <worktree>   where Unity has compiled the client once before (its client/Library holds the command file);
                                    default: this worktree, else <main checkout>-preview, else the main checkout
           --no-libraries           the shared libraries are built already
           --target windows|web     as in that player instead of in the Editor: its platform defines, no UnityEditor, and for the
                                    browser no Velopack ("works in the Editor, broken in the build")

It finds what "dotnet build" cannot see: the scripts under client/Assets are not part of the solution. It is no replacement for the local
player build before a merge (assets, shaders, code stripping, plugins of a platform).
"""
import argparse
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
SCRIPTS = ROOT / "client/Assets/BlocksBeyondTheStars/Scripts"
LIBRARIES = ("Client.Core", "GameServer", "Networking", "Persistence", "Shared", "WorldGeneration")
COMMAND_FILE = "Library/Bee/artifacts"
EDITOR_DEFINES = {"UNITY_EDITOR", "UNITY_EDITOR_64", "UNITY_EDITOR_WIN", "UNITY_INCLUDE_TESTS"}
DESKTOP_DEFINES = {"PLATFORM_STANDALONE", "PLATFORM_STANDALONE_WIN", "UNITY_STANDALONE", "UNITY_STANDALONE_WIN", "ENABLE_MONO", "ENABLE_MICROPHONE"}
WEB_DEFINES = ("UNITY_WEBGL", "PLATFORM_WEBGL", "UNITY_WEBGL_API", "ENABLE_IL2CPP")


def main_checkout():
    out = subprocess.run(["git", "-C", str(ROOT), "rev-parse", "--path-format=absolute", "--git-common-dir"], check=True, capture_output=True, text=True)
    return pathlib.Path(out.stdout.strip()).parent


def command_file(asked):
    main = main_checkout()
    for tree in [pathlib.Path(asked)] if asked else [ROOT, main.with_name(main.name + "-preview"), main]:
        found = sorted((tree / "client" / COMMAND_FILE).glob("*.dag/BlocksBeyondTheStars.Client.rsp"), key=os.path.getmtime)
        if found:
            return tree.resolve() / "client", found[-1]
    sys.exit("No worktree has a compiled client yet: open client/ in Unity once, or name one with --reference.")


def editor_data():
    out = subprocess.run(["pwsh", "-NoProfile", "-File", str(ROOT / "scripts/resolve-unity.ps1")], check=True, capture_output=True, text=True)
    return pathlib.Path(out.stdout.strip().splitlines()[-1]).parent / "Data"


def build_libraries():
    for name in LIBRARIES:
        done = subprocess.run(["dotnet", "build", f"src/BlocksBeyondTheStars.{name}", "-c", "Release", "-f", "netstandard2.1", "-v", "q", "-nologo"], cwd=ROOT, check=False)
        if done.returncode:
            sys.exit(done.returncode)


def fresh_libraries():
    found = {}
    for name in LIBRARIES:
        builds = sorted((ROOT / f"src/BlocksBeyondTheStars.{name}/bin").glob(f"*/netstandard2.1/BlocksBeyondTheStars.{name}.dll"), key=os.path.getmtime)
        if not builds:
            sys.exit(f"There is no netstandard2.1 build of {name}: run without --no-libraries.")
        found[f"BlocksBeyondTheStars.{name}.dll"] = builds[-1]
    return found


def response(reference, rsp, sources, output):
    """Unity's own command file with this worktree's scripts and libraries in place of the reference's."""
    libraries, lines = fresh_libraries(), []
    for line in rsp.read_text(encoding="utf-8").splitlines():
        if re.match(r'^"Assets/(BlocksBeyondTheStars|ZzPreviewTool)/[^"]+\.cs"$', line) or line.startswith(("-out:", "-refout:", "-analyzer:", "/additionalfile:")):
            continue
        library = re.match(r'^-r:"Assets/Plugins/(BlocksBeyondTheStars\.[\w.]+\.dll)"$', line)
        if library and library[1] in libraries:
            lines.append(f'-r:"{libraries[library[1]].as_posix()}"')
            continue
        lines.append(re.sub(r'^(-r:)?"((?:Library|Assets|Packages)/[^"]+)"$', lambda m: f'{m[1] or ""}"{(reference / m[2]).as_posix()}"', line))
    return lines + [f'"{p.as_posix()}"' for p in sources] + [f'-out:"{output.as_posix()}"']


def for_player(lines, target):
    """The command file as the player of that platform compiles it."""
    gone = EDITOR_DEFINES | (DESKTOP_DEFINES if target == "web" else set())
    kept = []
    for line in lines:
        if line.startswith("-define:") and line.removeprefix("-define:") in gone:
            continue
        if re.match(r'^-r:"[^"]*/UnityEditor[^"/]*\.dll"$', line) or (target == "web" and re.search(r'/Velopack\.dll"$', line)):
            continue
        kept.append(line)
    return kept + [f"-define:{d}" for d in (WEB_DEFINES if target == "web" else ())]


def main():
    options = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    options.add_argument("--reference")
    options.add_argument("--no-libraries", action="store_true")
    options.add_argument("--target", choices=("editor", "windows", "web"), default="editor")
    asked = options.parse_args()
    reference, rsp = command_file(asked.reference)
    data = editor_data()
    if not asked.no_libraries:
        build_libraries()
    sources, start = sorted(SCRIPTS.rglob("*.cs")), time.time()
    with tempfile.TemporaryDirectory(prefix="client_compile_") as folder:
        mine = pathlib.Path(folder) / "client.rsp"
        lines = response(reference, rsp, sources, pathlib.Path(folder) / "client.dll")
        mine.write_text("\n".join(lines if asked.target == "editor" else for_player(lines, asked.target)), encoding="utf-8")
        compiler, dotnet = next(iter(data.rglob("csc.dll"))), next(iter(data.rglob("dotnet.exe")))
        run = subprocess.run([str(dotnet), str(compiler), "-noconfig", f"@{mine}"], check=False, capture_output=True, text=True, encoding="utf-8", errors="replace")
    errors = [line for line in (run.stdout + run.stderr).splitlines() if "error" in line]
    print("\n".join(errors[:60]))
    print(f"{asked.target}: {len(sources)} files, {len(errors)} errors, compiler exit {run.returncode}, {time.time() - start:.0f} s (command file: {rsp})")
    return 1 if errors or run.returncode else 0


if __name__ == "__main__":
    sys.exit(main())
