"""Adds or changes text keys in all 14 files data/locales/*.json of this worktree, one caller at a time (file lock).

  uv run --no-project python tools/workbench/locale_keys.py <file.json>

file.json: {"after": "<existing key to insert behind>", "keys": {"<key>": {"en": "...", "de": "...", ... all 14 languages}}}

A key that exists keeps its place and gets the new text. Nothing is written unless every language is there and every file still parses.
The texts themselves are written by hand (or checked by hand): this tool only puts them in place.
"""
import json
import msvcrt
import os
import pathlib
import sys
import time

LANGUAGES = ["en", "de", "es", "fr", "it", "ja", "ko", "nl", "pl", "pt", "ru", "tr", "uk", "zh"]
LOCALES = pathlib.Path(__file__).resolve().parents[2] / "data" / "locales"


def line_of(lines, key):
    return next((i for i, line in enumerate(lines) if line.startswith(f'  "{key}":')), None)


def edited(path, after, keys, language):
    lines = path.read_text(encoding="utf-8").split("\n")
    anchor = line_of(lines, after)
    if anchor is None:
        sys.exit(f"{language}: the key {after} is not there")
    new = []
    for key, texts in keys.items():
        line = f"  {json.dumps(key)}: {json.dumps(texts[language], ensure_ascii=False)},"
        at = line_of(lines, key)
        if at is None:
            new.append(line)
        else:
            lines[at] = line if lines[at].endswith(",") else line[:-1]
    if new:
        if not lines[anchor].endswith(","):  # behind the last key of the file
            lines[anchor] += ","
            new[-1] = new[-1][:-1]
        lines[anchor + 1:anchor + 1] = new
    text = "\n".join(lines)
    json.loads(text)
    return text


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    job = json.loads(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8"))
    for key, texts in job["keys"].items():
        missing = [language for language in LANGUAGES if not texts.get(language)]
        if missing:
            sys.exit(f"{key}: missing {', '.join(missing)}")
    state = pathlib.Path(os.environ["LOCALAPPDATA"]) / "bbts-workbench"
    state.mkdir(parents=True, exist_ok=True)
    with open(state / "locale_keys.lock", "a+") as lock:
        while True:
            try:
                lock.seek(0)
                msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
                break
            except OSError:
                time.sleep(0.3)
        texts = {LOCALES / f"{language}.json": edited(LOCALES / f"{language}.json", job["after"], job["keys"], language) for language in LANGUAGES}
        for path, text in texts.items():
            path.write_text(text, encoding="utf-8", newline="\n")
    print(f"{len(job['keys'])} keys in {len(texts)} files")
    return 0


if __name__ == "__main__":
    sys.exit(main())
