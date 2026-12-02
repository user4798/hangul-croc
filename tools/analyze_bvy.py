"""Breevy 약어 파일(.bvy) 분석 스크립트.

사용법:
    python tools/analyze_bvy.py private/abbreviations.bvy

결과는 private/analysis/ 에 저장된다 (개인 데이터이므로 git 기록 제외).
제외 폴더(EXCLUDE_FOLDERS)의 내용은 읽기만 하고 집계·출력하지 않는다.
"""

from __future__ import annotations

import json
import re
import sys
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from datetime import datetime
from pathlib import Path

EXCLUDE_FOLDERS = {"pws"}          # 비밀번호 폴더: 집계에서 완전히 제외
IMPORTED_FOLDERS = {"Typo AutoCorrections"}  # Breevy 기본 제공 세트

# Breevy 속성 값 해석 (실행 파일 도움말 문자열과 분포로 추정)
CASE_MODE = {"0": "정확히 일치", "1": "대소문자 무시", "2": "대소문자 맞춤(Adapt)"}
TRIGGER_MODE = {"3": "즉시 확장(추정)", "5": "단어 끝 문자 후 확장(추정)"}

# ── 두벌식 자판: 영문 키 → 한글 자모 ─────────────────────────
KEY2JAMO = dict(zip(
    "qwertyuiopasdfghjklzxcvbnmQWERTOP",
    "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡㅃㅉㄸㄲㅆㅒㅖ",
))
CHO = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ"
JUNG = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ"
JONG = ["", *"ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ"]
VOWEL_PAIRS = {"ㅗㅏ": "ㅘ", "ㅗㅐ": "ㅙ", "ㅗㅣ": "ㅚ", "ㅜㅓ": "ㅝ", "ㅜㅔ": "ㅞ", "ㅜㅣ": "ㅟ", "ㅡㅣ": "ㅢ"}
FINAL_PAIRS = {"ㄱㅅ": "ㄳ", "ㄴㅈ": "ㄵ", "ㄴㅎ": "ㄶ", "ㄹㄱ": "ㄺ", "ㄹㅁ": "ㄻ", "ㄹㅂ": "ㄼ",
               "ㄹㅅ": "ㄽ", "ㄹㅌ": "ㄾ", "ㄹㅍ": "ㄿ", "ㄹㅎ": "ㅀ", "ㅂㅅ": "ㅄ"}


def is_vowel(j: str) -> bool:
    return j in JUNG


def compose_hangul(keys: str) -> tuple[str, bool]:
    """영문 키 순서를 두벌식으로 조합한다. (결과, 완전한 음절로만 이루어졌는지)"""
    jamo = [KEY2JAMO.get(k) for k in keys]
    if not jamo or None in jamo:
        return "", False
    out, ok, i, n = [], True, 0, len(jamo)
    while i < n:
        c = jamo[i]
        if c in CHO and i + 1 < n and is_vowel(jamo[i + 1]):
            v = jamo[i + 1]
            i += 2
            if i < n and VOWEL_PAIRS.get(v + jamo[i]):
                v = VOWEL_PAIRS[v + jamo[i]]
                i += 1
            f = ""
            # 받침: 다음 글자가 모음이면 다음 음절의 초성이 되므로 받침으로 쓰지 않음
            if i < n and jamo[i] in JONG and not (i + 1 < n and is_vowel(jamo[i + 1])):
                f = jamo[i]
                i += 1
                if i < n and FINAL_PAIRS.get(f + jamo[i]) and not (i + 1 < n and is_vowel(jamo[i + 1])):
                    f = FINAL_PAIRS[f + jamo[i]]
                    i += 1
            out.append(chr(0xAC00 + (CHO.index(c) * 21 + JUNG.index(v)) * 28 + JONG.index(f)))
        else:
            out.append(c)
            ok = False
            i += 1
    return "".join(out), ok


def parse_date(h: str | None) -> datetime | None:
    """Breevy 날짜 형식: MM DD YYYY(2바이트) hh mm ss 를 16진수로 붙여 씀."""
    if not h or len(h) != 14:
        return None
    try:
        b = bytes.fromhex(h)
        return datetime(int.from_bytes(b[2:4], "big"), b[0], b[1], b[4], b[5], b[6])
    except ValueError:
        return None


HANGUL = re.compile(r"[가-힣ㄱ-ㅎㅏ-ㅣ]")
EMOJI = re.compile(r"[\U0001F000-\U0001FAFF\u2600-\u27BF\uFE0F]")
MACRO = re.compile(r"%\(([A-Za-z]+)[^)]*\)")
DATECODE = re.compile(r"%([a-zA-Z])")


def prefix_style(abbr: str) -> str:
    if abbr.startswith(";;"):
        return ";; 시작"
    if abbr.startswith(";"):
        return "; 시작"
    if len(abbr) >= 2 and abbr[0] == abbr[1] and abbr[0].isalpha():
        return "첫 글자 두 번"
    if abbr[:1].isupper():
        return "대문자 시작"
    if not abbr[:1].isalnum():
        return "기타 기호 시작"
    return "접두어 없음"


def collect(root: ET.Element):
    """(폴더 이름, 종류, 요소) 를 순회한다. 제외 폴더는 건너뛴다."""
    def walk(el, folder):
        for ch in el:
            if ch.tag == "f":
                name = ch.get("n", "")
                if name in EXCLUDE_FOLDERS:
                    continue
                yield from walk(ch, name)
            elif ch.tag in ("a", "p", "w"):
                yield folder, {"a": "텍스트", "p": "프로그램 실행", "w": "웹사이트 실행"}[ch.tag], ch
    yield from walk(root, "(최상위)")


def main(path: str) -> None:
    src = Path(path)
    out_dir = Path("private/analysis")
    out_dir.mkdir(parents=True, exist_ok=True)
    root = ET.fromstring(src.read_text(encoding="utf-8"))

    entries = []
    for folder, kind, el in collect(root):
        abbr = el.get("a", "")
        exp = el.get("e", "") if kind == "텍스트" else (el.get("p") or el.get("u") or "")
        entries.append({
            "folder": folder, "kind": kind, "abbr": abbr, "exp": exp, "desc": el.get("d", ""),
            "case": el.get("c", ""), "trigger": el.get("t", ""),
            "created": parse_date(el.get("x")), "modified": parse_date(el.get("y")),
        })

    own = [e for e in entries if e["folder"] not in IMPORTED_FOLDERS]
    imported = [e for e in entries if e["folder"] in IMPORTED_FOLDERS]
    own_text = [e for e in own if e["kind"] == "텍스트"]
    L: list[str] = []
    w = L.append

    w("# Breevy 약어 사용 분석\n")
    w(f"- 원본: `{src.name}` / 분석 시각: {datetime.now():%Y-%m-%d %H:%M}")
    w(f"- 제외 폴더: {', '.join(sorted(EXCLUDE_FOLDERS))} (집계·출력하지 않음)\n")

    w("## 1. 전체 규모\n")
    w(f"- 전체 항목: **{len(entries)}개**")
    w(f"- 기본 제공 오타 교정 세트: {len(imported)}개")
    w(f"- **직접 만든 항목: {len(own)}개** (텍스트 {len(own_text)}, 실행기 {len(own) - len(own_text)})\n")
    w("| 폴더 | 텍스트 | 프로그램 | 웹사이트 | 합계 |\n|---|---|---|---|---|")
    by_folder = defaultdict(Counter)
    for e in entries:
        by_folder[e["folder"]][e["kind"]] += 1
    for f, c in sorted(by_folder.items(), key=lambda x: -sum(x[1].values())):
        w(f"| {f} | {c['텍스트']} | {c['프로그램 실행']} | {c['웹사이트 실행']} | {sum(c.values())} |")

    w("\n## 2. 오타 교정 세트 사용 여부\n")
    base = Counter(e["created"] for e in imported).most_common(1)
    base_dt = base[0][0] if base else None
    touched = [e for e in imported if e["modified"] and base_dt and e["modified"] != base_dt]
    w(f"- 일괄 등록 시점: {base_dt:%Y-%m-%d}" if base_dt else "- 일괄 등록 시점: 알 수 없음")
    w(f"- 이후 직접 수정한 항목: {len(touched)}개")
    for e in touched[:15]:
        w(f"  - `{e['abbr']}` → {e['exp'][:40]!r}")

    w("\n## 3. 설정 값 분포 (직접 만든 텍스트 약어)\n")
    for label, key, names in (("대소문자 모드", "case", CASE_MODE), ("확장 방식", "trigger", TRIGGER_MODE)):
        w(f"- {label}: " + ", ".join(f"{names.get(k, k)} {v}개" for k, v in Counter(e[key] for e in own_text).most_common()))
    w(f"- (참고) 오타 교정 세트 확장 방식: " + ", ".join(f"{TRIGGER_MODE.get(k, k)} {v}개" for k, v in Counter(e['trigger'] for e in imported).most_common()))

    w("\n## 4. 약어를 만드는 방식\n")
    w("### 접두어 스타일\n")
    for k, v in Counter(prefix_style(e["abbr"]) for e in own).most_common():
        w(f"- {k}: {v}개")
    w("\n### 한글 단어를 영문 키로 친 약어 (두벌식 해석)\n")
    kor = []
    for e in own:
        letters = e["abbr"].lstrip(";").lstrip()
        letters = re.sub(r"[^A-Za-z]", "", letters)
        word, ok = compose_hangul(letters)
        if ok and len(letters) >= 2:
            hit = word in e["exp"] or word in e["desc"]
            kor.append((e["abbr"], word, hit))
    w(f"- 완전한 한글 음절로 해석되는 약어: {len(kor)}개 (그중 바뀔 내용·설명에 그 단어가 실제로 들어 있는 것: {sum(h for *_, h in kor)}개)")
    w("- 영어 단어가 우연히 한글로 해석되는 경우도 있으므로 ✔ 표시가 확실한 것입니다.\n")
    for a, word, hit in sorted(kor, key=lambda x: (not x[2], x[0]))[:60]:
        w(f"  - `{a}` → {word} {'✔' if hit else ''}")

    w("\n### 같은 내용에 약어를 여러 개 붙인 경우\n")
    groups = defaultdict(list)
    for e in own_text:
        if e["exp"].strip():
            groups[e["exp"]].append(e["abbr"])
    dups = sorted([(k, v) for k, v in groups.items() if len(v) > 1], key=lambda x: -len(x[1]))
    w(f"- {len(dups)}묶음, 약어 {sum(len(v) for _, v in dups)}개\n")
    for exp, abbrs in dups[:40]:
        short = exp.replace("\n", "⏎")[:40]
        w(f"  - {', '.join(f'`{a}`' for a in abbrs)} → {short!r}")

    w("\n### 다른 약어의 앞부분과 겹치는 약어 (즉시 확장 시 충돌 위험)\n")
    abbrs = sorted({e["abbr"] for e in own_text if e["abbr"]})
    conflicts = [(a, b) for a in abbrs for b in abbrs if a != b and b.startswith(a)]
    w(f"- {len(conflicts)}쌍\n")
    for a, b in conflicts[:40]:
        w(f"  - `{a}` ⊂ `{b}`")

    w("\n## 5. 바뀔 내용의 성격 (직접 만든 텍스트 약어)\n")
    feats = Counter()
    lengths = []
    for e in own_text:
        x = e["exp"]
        lengths.append(len(x))
        feats["한글 포함"] += bool(HANGUL.search(x))
        feats["이모지 포함"] += bool(EMOJI.search(x))
        feats["여러 줄"] += "\n" in x
        feats["매크로/날짜 코드 포함"] += bool(MACRO.search(x) or DATECODE.search(x))
        feats["%(cursor) 커서 위치 지정"] += "%(cursor)" in x.lower()
        feats["기호만 (영문·한글·숫자 없음)"] += bool(x.strip()) and not re.search(r"[A-Za-z0-9가-힣]", x)
        feats["마크다운 머리글(#)"] += x.lstrip().startswith("#")
    for k, v in feats.most_common():
        w(f"- {k}: {v}개")
    if lengths:
        lengths.sort()
        w(f"- 길이: 중앙값 {lengths[len(lengths)//2]}자, 최대 {lengths[-1]}자, 100자 초과 {sum(l > 100 for l in lengths)}개")

    w("\n## 6. 사용 중인 매크로\n")
    mc, dc = Counter(), Counter()
    for e in own_text:
        mc.update(m.group(1) for m in MACRO.finditer(e["exp"]))
        dc.update(DATECODE.findall(MACRO.sub("", e["exp"])))
    w("- `%(이름 ...)` 형식: " + (", ".join(f"`{k}` {v}회" for k, v in mc.most_common()) or "없음"))
    w("- `%글자` 날짜·시간 코드: " + (", ".join(f"`%{k}` {v}회" for k, v in dc.most_common()) or "없음"))

    w("\n## 7. 언제 만들고 고쳤나 (직접 만든 항목)\n")
    cy = Counter(e["created"].year for e in own if e["created"])
    my = Counter(e["modified"].year for e in own if e["modified"])
    w("| 연도 | 새로 만든 수 | 마지막 수정 수 |\n|---|---|---|")
    for y in sorted(set(cy) | set(my)):
        w(f"| {y} | {cy.get(y, 0)} | {my.get(y, 0)} |")

    w("\n## 8. 실행기\n")
    for e in own:
        if e["kind"] != "텍스트":
            w(f"- [{e['kind']}] `{e['abbr']}` — {e['desc'] or ''}")

    w("\n## 9. 직접 만든 텍스트 약어 전체 목록\n")
    w("| 폴더 | 약어 | 설명 | 바뀔 내용(앞 50자) |\n|---|---|---|---|")
    for e in sorted(own_text, key=lambda e: (e["folder"], e["abbr"])):
        esc = lambda s: s.replace("|", "\\|").replace("\n", "⏎")
        w(f"| {e['folder']} | `{esc(e['abbr'])}` | {esc(e['desc'])[:30]} | {esc(e['exp'])[:50]} |")

    (out_dir / "report.md").write_text("\n".join(L) + "\n", encoding="utf-8")
    stats = {
        "total": len(entries), "imported": len(imported), "own": len(own), "own_text": len(own_text),
        "folders": {f: dict(c) for f, c in by_folder.items()},
        "prefix_styles": Counter(prefix_style(e["abbr"]) for e in own),
        "korean_typed": len(kor), "korean_typed_confirmed": sum(h for *_, h in kor),
        "duplicate_groups": len(dups), "prefix_conflicts": len(conflicts),
        "features": feats, "macros": mc, "date_codes": dc,
    }
    (out_dir / "stats.json").write_text(json.dumps(stats, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"완료: {out_dir/'report.md'} (직접 만든 항목 {len(own)}개, 전체 {len(entries)}개)")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "private/abbreviations.bvy")
