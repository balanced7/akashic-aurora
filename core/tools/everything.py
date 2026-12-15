"""core/tools/everything.py -- the Search Everything (voidtools) search seam.

``find`` verb's search half: locate a file BY NAME anywhere on the machine, using
voidtools' Everything index — the index that already found tonight's lost Discord
attachment at ``C:\\Users\\L5\\AppData\\Local\\AkashicAurora\\worktrees\\sunshine-discord-split\\state\\inbound-media``
when every project-scoped search came up empty.

WHY THIS EXISTS, in one sentence: the house scans files inside ``E:\\AI-Setup``; a
conversation or attachment that lands in a stale worktree (or anywhere outside the
project root) is INVISIBLE to every existing read verb. Everything indexes ALL of
``C:\\Users\\L5\\`` in the background, so one name lookup answers "where is this file
REALLY" in milliseconds — the exact question that cost a whole session on 2026-09-23.

MECHANISM: Everything ships a CLI, ``es.exe`` (the "Everything command-line interface"
installed alongside ``Everything.exe``). No API key, no service to start — ``es.exe
<query>`` prints one full path per line. We shell to it. There is no Everything SDK
dependency in this module on purpose: ``es.exe`` is the stable, boring interface, and
the alternative (the Everything IPC SDK / HTTP server) needs a running Everything
service and a configured port.

FAIL-SOFT: if ``es.exe`` is missing (Everything not installed, or the CLI not added to
PATH), search() returns a RESULT object that says ``available=False`` with the reason,
never a KeyError-style crash — the tier must REFUSE, not return a false "no results"
the way a bare empty list would.

The seat-facing contract is ``SearchResult``: (``paths``, ``query``, ``ok``,
``error``). ``ok`` is True only when we actually asked Everything and it answered;
``ok=False`` + empty ``paths`` means WE failed to search (not "there is no such
file") — the distinction a silent empty list would destroy.
"""
from __future__ import annotations

import fnmatch
import json
import os
import shutil
import subprocess
import time
from dataclasses import dataclass, field
from typing import List, Optional

#: Everything's own suggested install roots (checked when it is not on PATH), built from the
#: OS's own env vars rather than drive literals -- unset (any non-Windows box) means skipped.
#: es.exe lives next to Everything.exe; if the user installed to a non-default dir
#: we still accept it via $PATH or the ES_EXE override.
_EVERYTHING_ROOTS = tuple(
    os.path.join(os.environ[var], "Everything")
    # %LOCALAPPDATA%\Everything FIRST: es.exe is a SEPARATE voidtools download from the
    # Everything app, so it does not appear beside Everything.exe unless someone put it there.
    # Installing it here needs no admin and leaves the vendor's Program Files directory alone.
    for var in ("LOCALAPPDATA", "ProgramFiles", "ProgramFiles(x86)")
    if os.environ.get(var)
)


@dataclass
class Hit:
    """One structured search hit: the full capability of es.exe per match.

    Surfacing the WHOLE tool (Daniil 2026-09-25): es.exe exposes per-hit properties
    (-size, -date-modified, -date-created, -date-accessed, -extension, -attributes,
    -run-count) that the bare-path wrapper was discarding. This record carries them so
    the `find` verb can answer "where is the file AND how old is it AND how big", which
    is the fuel for the inventory/provenance join (mtime ↔ file_edit events).
    """
    path: str
    name: str = ""
    size: Optional[int] = None
    date_modified: str = ""
    date_created: str = ""
    date_accessed: str = ""
    extension: str = ""
    attributes: str = ""
    run_count: Optional[int] = None
    raw: Optional[dict] = None

    @property
    def mtime(self) -> str:
        """Alias so the inventory combo reads 'mtime', not es.exe's 'date-modified'."""
        return self.date_modified


@dataclass
class SearchResult:
    query: str
    paths: List[str] = field(default_factory=list)
    ok: bool = False
    error: Optional[str] = None
    #: Structured per-hit records (the full capability surface). Populated when
    #: format='json' is requested; `paths` remains the bare-path projection for
    #: backward-compatible callers and rendering.
    hits: List[Hit] = field(default_factory=list)
    #: WHICH ENGINE ANSWERED. "everything" is the indexed whole-machine answer;
    #: "walk" is the bounded fallback. A caller that cannot tell them apart will read a
    #: bounded miss as machine-wide absence, which is the failure this whole module exists
    #: to prevent one layer down.
    engine: str = ""
    #: False when a budget (time or directory count) stopped the search early. An
    #: empty, NON-exhaustive result means "not found in what we managed to look at",
    #: never "not on this machine".
    exhaustive: bool = True
    scanned_dirs: int = 0
    roots: List[str] = field(default_factory=list)
    elapsed_s: float = 0.0
    #: How many returned names contained a byte that is not valid UTF-8 and were REPAIRED with
    #: a replacement character. Non-zero means those strings no longer round-trip to a real file,
    #: so a caller comparing them against a real path must not treat a mismatch as absence.
    #: It is a count rather than a flag because "one weird filename" and "the whole drive is
    #: mojibake" want different reactions. Zero is the overwhelmingly common case and costs
    #: nothing. See tests/test_everything_decode_failure_is_not_absence.py for why this exists:
    #: strict decoding used to drop the ENTIRE result set on one bad byte and report it as
    #: "Everything answered, nothing found".
    undecodable: int = 0

    @property
    def count(self) -> int:
        return len(self.paths)


def _run_es(argv, timeout):
    """Run es.exe and decode its output WITHOUT letting one bad byte destroy the answer.

    Returns (proc_returncode, text, stderr_text, repaired_count), or raises the same exceptions
    subprocess.run does so each caller keeps its own timeout/spawn handling.

    WHY THIS IS NOT `text=True`. Filenames on Windows are UTF-16 and es.exe emits them in the
    console code page; a name that is not valid UTF-8 makes a strict decode raise inside
    subprocess's own reader THREAD, where the exception cannot reach the caller. The caller then
    sees returncode 0 and an EMPTY stdout, and reports a confident "nothing found" for a search
    that actually matched. Measured on this machine: byte 0x89, and `find ".flp"` returning
    nothing while five FL Studio projects sat on the C: drive.

    So: capture bytes, decode once with errors="replace", and COUNT the repairs. Keeping a
    mangled name beats losing the search, because `find` is a locator and a path with one
    replacement character still tells a human where to look. But a repair is a real loss of
    fidelity, so it is counted and surfaced rather than performed silently -- a silent repair
    would only trade a loud wrong answer for a quiet one.
    """
    proc = subprocess.run(argv, capture_output=True, timeout=timeout or 15.0)

    def _dec(raw):
        if raw is None:
            return "", 0
        if isinstance(raw, str):                     # a caller or test handed us text already
            return raw, raw.count("�")
        txt = raw.decode("utf-8", errors="replace")
        return txt, txt.count("�")

    out, bad = _dec(getattr(proc, "stdout", None))
    err, _ = _dec(getattr(proc, "stderr", None))
    # Count NAMES repaired, not bytes: one mojibake filename is one problem, however many of
    # its bytes were bad.
    repaired = sum(1 for ln in out.splitlines() if "�" in ln)
    return proc.returncode, out, err, repaired


def resolve_es() -> Optional[str]:
    """Return the full path to ``es.exe``, or None if it cannot be found.

    Order: an explicit ``ES_EXE`` env override (for a non-default install), then
    PATH (``shutil.which``), then the default install roots. Never raises.
    """
    import os

    override = os.environ.get("ES_EXE")
    if override and shutil.which(override) is None:
        # ES_EXE may be an absolute path, not a bare name on PATH.
        if __import__("os").path.isfile(override):
            return override
    from_path = shutil.which("es") or shutil.which("es.exe") or (override and shutil.which(override))
    if from_path:
        return from_path
    for root in _EVERYTHING_ROOTS:
        candidate = __import__("os").path.join(root, "es.exe")
        if __import__("os").path.isfile(candidate):
            return candidate
    return None


#: The POSIX indexed finders, in preference order. ``fd`` is the modern fd-find (fast, respects
#: gitignore by default); ``locate`` is the older mlocate/plocate index tool. Either gives a
#: whole-machine name lookup WITHOUT a full walk — the Linux analogue of Everything. If none is
#: installed, the bounded walk (with POSIX roots) is the fallback, exactly as on Windows.
_POSIX_FINDERS = ("fd", "locate")


def resolve_platform_finder():
    """The right whole-machine finder for THIS platform, or None (walk it).

    Returns an ``(engine_label, path_or_None)`` tuple:

      - Windows  -> "everything" + es.exe path, when installed (Everything is Windows-only).
      - POSIX    -> "fd" or "locate" + the binary, in preference order, when installed.

    None means "no indexed finder; use the bounded walk" — the honest fallback, never a false
    "0 results". The engine label is what the `find` verb surfaces so whoever sets up Aurora
    (or reads a find answer) knows WHICH engine answered, and what to install to upgrade:
    Windows wants Everything + es.exe; Linux wants fd (or locate). Never raises.
    """
    es = resolve_es()
    if es is not None:
        return "everything", es
    import sys
    if sys.platform.startswith("win"):
        return "walk", None          # Windows, no Everything -> bounded walk (already Honest)
    for name in _POSIX_FINDERS:
        p = shutil.which(name)
        if p:
            return name, p
    return "walk", None


def describe_finder() -> str:
    """One line for the person/agent SETTING UP Aurora: what `find` does on THIS machine, and
    what to install to make it indexed (fast) rather than a bounded walk (slow, honest).

    This is the setup-facing companion to resolve_platform_finder(): the resolver chooses, this
    explains the choice and the upgrade path. One glance answers "why is find returning 'walk',
    and what do I install to fix it?" — the exact question a fresh Linux deploy hits first.
    """
    label, path = resolve_platform_finder()
    if label == "everything":
        return f"find engine: Everything index via es.exe ({path}) - whole-machine, fast"
    if label == "fd":
        return f"find engine: fd ({path}) - whole-machine name index, fast"
    if label == "locate":
        return f"find engine: locate ({path}) - whole-machine name index (may need 'updatedb')"
    import sys
    if sys.platform.startswith("win"):
        return ("find engine: bounded WALK - Everything is NOT installed. For indexed, "
                "whole-machine find, install 'Everything' (voidtools) and put es.exe on PATH.")
    return ("find engine: bounded WALK - neither fd nor locate is installed. For indexed, "
            "whole-machine find, install 'fd-find' (`apt install fd-find` / `brew install fd`) "
            "or 'locate' (`apt install plocate` + `sudo updatedb`).")



def _default_walk_roots() -> tuple:
    """Roots the fallback walks, in order. AKASHIC_SEARCH_ROOTS (absolute paths, os.pathsep-
    separated) replaces the defaults -- that is where a machine's own tool dirs belong (the
    original box added its C-drive Tools and ffmpeg folders here as literals). Deliberately
    NOT a bare volume root: a full-volume walk spends its entire budget in WinSxS / package
    caches and never reaches the places software actually installs to."""
    from core.paths import env_paths
    configured = env_paths("AKASHIC_SEARCH_ROOTS")
    if configured:
        return tuple(str(p) for p in configured)
    if os.name == "nt":
        return tuple(os.environ.get(v, "") for v in
                     ("LOCALAPPDATA", "APPDATA", "USERPROFILE", "ProgramFiles", "ProgramFiles(x86)"))
    # POSIX: per-user install dirs first (the ~/.local analogue of %LOCALAPPDATA%), then the
    # system's, then the rest of home LAST -- home is the budget sink (caches, projects), and
    # the walk's visited-set means the dirs already covered are not walked twice.
    home = os.path.expanduser("~")
    return (os.path.join(home, ".local"), os.path.join(home, "bin"), "/usr/local", "/opt",
            "/Applications", home)


_WALK_ROOTS = _default_walk_roots()

#: POSIX fallback roots (Linux/macOS), used when no Everything/indexed finder exists there.
#: These are the Windows _WALK_ROOTS' analogue, and the reason they exist is the same: a
#: bare ``/`` walk spends its whole budget in /usr/share, /proc, /sys and never reaches
#: where a project actually lives. $HOME first (most deployments clone into a home dir),
#: then the common build/tool roots. Every entry is filtered by os.path.isdir at walk time,
#: so platform-specific paths that do not exist are simply skipped, never errored.
_WALK_ROOTS_POSIX = (
    os.environ.get("HOME") or "",
    "/opt",
    "/srv",
    "/usr/local",
    "/workspaces",   # GitHub Codespaces / devcontainers mount here
    "/home",
)


def _platform_roots() -> tuple:
    """The walk roots for THIS platform. Windows keeps the Windows set; POSIX gets the POSIX
    set INSTEAD — a Linux `find` that walks only Windows paths returns a false "0 results",
    which is exactly the absence-lie this module exists to prevent."""
    import sys
    if sys.platform.startswith("win"):
        return _WALK_ROOTS
    return _WALK_ROOTS_POSIX

#: Directories with enormous fan-out and near-zero chance of holding a program a human
#: installed. Skipped by name at any depth. Each one is a budget sink, not a hiding place.
_WALK_SKIP = frozenset({
    "winsxs", "$recycle.bin", "system volume information", "node_modules",
    ".git", "__pycache__", "packages", "servicing", "installer", "assembly",
})



def _rank_exact_first(items, needle, *, sorted_by: str = "", key=None):
    """Exact basename matches first, for EVERY engine -- UNLESS the caller named a sort.

    Substring matching is Everything's own default and we keep it -- dropping it would lose
    real hits -- but unranked it buries the answer. Searching `es.exe` on this machine returns
    Cities.exe, WhoUses.exe, SetupAsusServices.exe and RemoveLicenses.exe, each of which
    genuinely contains the literal "es.exe". A reader skimming the first line of that list
    learns the opposite of the truth.

    ``sorted_by`` NAMES AN ORDER THE CALLER ASKED FOR, and then this is a no-op. Until
    2026-10-07 the ranking was unconditional, which made every ``--sort`` key and every
    ``--preset`` silently inert: the flag reached es.exe, es.exe answered in the requested
    order, and then this function replaced that answer with (exact-basename, path-length).
    Measured on the day it was found, ``--sort date-modified-descending`` returned
    10/6, 9/14, 8/26, 10/2, 8/26, 10/2, 9/24, 8/25 -- i.e. ascending PATH LENGTH, because the
    primary key tied on every row and the tiebreak did all the sorting.

    The ranking itself is not the bug and is kept. It exists because es.exe applies ``-n`` in
    ITS OWN order, so truncating can drop the exact match before we ever see it (see the
    over-fetch comment in ``search``). That hazard is real only when es.exe's order is
    arbitrary. With an explicit ``-sort`` the truncation happens in the REQUESTED order, so
    the thing the ranking protects against cannot occur.

    ``key`` extracts the path from each item, so ONE helper serves both the plain-path forms
    (strings) and the json/csv forms (``Hit`` objects). Four call sites had each grown their
    own inline copy of the sort expression, and a fix applied to one of them leaves ``--sort``
    working on some paths and broken on others -- the hardest version to notice. Keeping the
    decision here is the same argument this docstring already made about walk_search: fixing
    the instance and leaving the class open is the recurring defect, and a shared helper is
    the version that cannot drift apart.
    """
    if str(sorted_by or "").strip():
        return list(items)
    get = key or (lambda x: x)
    base = os.path.basename(str(needle or "").strip().lower())
    return sorted(items, key=lambda it: (os.path.basename(get(it)).lower() != base,
                                         len(get(it))))


#: es.exe's -sort keys (verified against -h); the named flag surfaces these verbatim.
#: Each key also accepts ``-ascending`` or ``-descending``.
#:
#: A BARE KEY IS DESCENDING. es.exe's help reads ``-sort <name[-ascending|-descending]>``, which
#: reads as though bare means ascending. It does not. Measured 2026-10-07 against es.exe itself::
#:
#:     es Transcript -sort date-created            -> 10/7, 10/7, 10/7, 10/6      DESCENDING
#:     es Transcript -sort date-created-ascending  -> 11/1/2025, 11/9/2025, ...   ascending
#:
#: So any ASCENDING intent must say ``-ascending`` out loud. The presets below did not, and
#: `oldest` returned the newest files while `smallest` returned the biggest -- the exact
#: opposite of their names, for as long as they had existed.
_SORT_KEYS = frozenset({
    "name", "path", "size", "extension", "date-created", "date-modified",
    "date-accessed", "attributes", "filelist-filename", "run-count",
    "date-recently-changed", "date-run",
})


def is_valid_sort_key(sort: str) -> bool:
    """Whether ``sort`` names a real es.exe -sort key, with optional -descending suffix.

    Kept beside _SORT_KEYS so the frozenset stays the raw verbatim list while this answers
    the user-facing question ('can I say --sort date-modified-descending?'). Descending is
    valid for every key es.exe knows, so the check is: strip a trailing '-descending' and
    the remainder must be a base key (internal dashes optional, matching es.exe's laxness)."""
    key = str(sort or "").strip().lower()
    key = key.replace("-", "")
    for suffix in ("descending", "ascending"):
        if key.endswith(suffix):
            key = key[: -len(suffix)]
    base = {k.replace("-", "") for k in _SORT_KEYS}
    return key in base


#: INTENT PRESETS (Daniil 2026-09-25): a goal vocabulary a non-expert can reach for without
#: knowing es.exe's -sort keys, plus the deep modes an expert wants one gesture away. Each
#: value is the flat kwargs ``search_page`` understands; ``resolve_preset`` folds the chosen
#: one in FIRST so an explicit flag always beats the preset (the preset is a default, not a
#: lock). ``recent``/``biggest`` map to DESCENDING sorts so the most-relevant hit is FIRST.
PRESETS = {
    "recent":   {"sort": "date-modified-descending"},
    "newest":   {"sort": "date-created-descending"},
    # -ascending stated EXPLICITLY on both: a bare es.exe key sorts DESCENDING (see the note
    # above _SORT_KEYS), so these two returned the exact opposite of their names until 2026-10-07.
    "oldest":   {"sort": "date-created-ascending"},
    "biggest":  {"sort": "size-descending"},
    "smallest": {"sort": "size-ascending"},
    # deep modes -- the capabilities the research pass found but a newcomer would never
    # name (-get-result-count / -get-total-size / journal are es.exe internals, not goals):
    "folders":  {"dirs_only": True},
    "files":    {"files_only": True},
    "recently-changed": {"sort": "date-recently-changed-descending"},
}


def resolve_preset(name: str):
    """Return the flat kwargs for a preset, or None (caller renders the loud refusal).

    Unknown -> None is deliberate: the CALLER owns the refusal text so the CLI, the MCP
    twin and the ToolBox can each phrase it for their own reader rather than thrice-baking
    one prose string into the seam. A preset is a DEFAULT: it must never lock out an
    explicit flag -- the caller applies explicit kwargs AFTER these."""
    return PRESETS.get(str(name or "").strip().lower())


def _parse_csv_hits(text: str) -> List[Hit]:
    """Parse es.exe -csv output into Hit records (the same shape _parse_json_hits yields).

    es.exe -csv emits a header row then one row per hit; the path is the ``Filename``
    column (full path) and the property columns vary with -add-columns. Tolerates BOTH a
    header row and a headerless projection, and skips the header by column name rather than
    by position so the parser survives a different -add-columns ordering. Fail-soft:
    malformed rows are dropped, never a crash.
    """
    import csv as _csv
    import io as _io
    hits: List[Hit] = []
    text = (text or "").strip()
    if not text:
        return hits
    reader = _csv.reader(_io.StringIO(text))
    rows = [r for r in reader if r]
    if not rows:
        return hits
    # Header present when the first row's first cell names the path column case-insensitively.
    header = None
    first = [c.strip() for c in rows[0]]
    if first and first[0].lower() in ("filename", "name", "full path", "path"):
        header = {c.lower(): i for i, c in enumerate(first)}
        rows = rows[1:]
    col = {}
    for key, idx in (header or {}).items():
        key2 = key.replace(" ", "_")
        col[key2] = idx
    # es.exe's natural column names -> Hit fields.
    name_of = {
        "filename": "path", "name": "name",
        "size": "size", "date_modified": "date_modified", "dm": "date_modified",
        "date_created": "date_created", "dc": "date_created",
        "date_accessed": "date_accessed", "da": "date_accessed",
        "extension": "extension", "ext": "extension",
        "attributes": "attributes", "attrib": "attributes",
        "run_count": "run_count",
    }
    def field(row, fname):
        idx = col.get(fname)
        if idx is not None and idx < len(row):
            return row[idx].strip()
        return ""
    for row in rows:
        if header is None:
            # headerless: first cell is the path (bare -csv emits 'filename' first by default)
            path = row[0].strip()
            rec = {"filename": path}
        else:
            rec = {r: field(row, i) for r, i in col.items()}
        path = rec.get("filename") or field(row, "filename") or (row[0].strip() if len(row) else "")
        if not path:
            continue
        h = Hit(path=path, name=os.path.basename(path))
        for hdr, idx in (col or {}).items():
            hf = name_of.get(hdr)
            if not hf:
                continue
            v = field(row, hdr)
            if hf == "size" and v.lstrip("-").isdigit():
                h.size = int(v)
            elif hf in ("date_modified", "date_created", "date_accessed"):
                setattr(h, hf, v)
            elif hf == "extension":
                h.extension = v
            elif hf == "attributes":
                h.attributes = v
            elif hf == "run_count" and v.lstrip("-").isdigit():
                h.run_count = int(v)
        hits.append(h)
    return hits


def _build_query_flags(*, regex=False, case=False, whole_word=False, dirs_only=False,
                       files_only=False, scope=None, attributes=None):
    """Map the clean named query flags to es.exe argv (module-level so it is pinnable).

    The grammar is es.exe's own (verified 1.1.0.38 -h): regex -> -r, case -> -i,
    whole-word -> -w, dirs-only -> /ad, files-only -> /a-d, scope -> -path <dir>,
    attributes -> /a<mask>. Returns a list of argv tokens, never a shell string (list
    argv means no injection surface).
    """
    argv = []
    if regex:
        argv.append("-r")
    if case:
        argv.append("-i")
    if whole_word:
        argv.append("-w")
    if dirs_only:
        argv.append("/ad")
    if files_only:
        argv.append("/a-d")
    if scope:
        argv.append("-path")
        argv.append(str(scope))
    if attributes:
        argv.append("/a" + str(attributes))
    return argv


def _parse_json_hits(text: str) -> List[Hit]:
    """Parse es.exe -json output into structured Hit records.

    es.exe -json emits a SINGLE JSON ARRAY (verified live against 1.1.0.38), each
    element a dict with `filename` (the full path) plus whatever columns were requested
    via -add-columns / the property flags (size, date_modified, date_created,
    date_accessed, extension, attributes, run_count). Fail-soft: malformed input yields
    an empty list, never a crash -- a bad record must not sink the structured result.

    Tolerates BOTH the array form and line-delimited JSON (defensive: different es.exe
    builds have emitted both; the array form is authoritative for 1.1.0.38).
    """
    hits: List[Hit] = []
    text = (text or "").strip()
    if not text:
        return hits

    # Primary: one JSON array (the documented 1.1.0.38 shape).
    try:
        decoded = json.loads(text)
        if isinstance(decoded, list):
            for rec in decoded:
                if isinstance(rec, dict) and _record_path(rec):
                    hits.append(_hit_from_record(rec))
            return hits
        if isinstance(decoded, dict) and _record_path(decoded):
            hits.append(_hit_from_record(decoded))
            return hits
    except (ValueError, TypeError):
        pass  # not a single JSON value -> fall through to line-delimited

    # Fallback: line-delimited JSON objects (older/newer es.exe or hand-shaped output).
    for line in text.splitlines():
        line = line.strip()
        if not line:
            continue
        try:
            rec = json.loads(line)
        except (ValueError, TypeError):
            continue
        if isinstance(rec, dict) and _record_path(rec):
            hits.append(_hit_from_record(rec))
    return hits


def _record_path(rec: dict) -> str:
    """The path field of an es.exe JSON record (key is `filename`, the only field -json
    emits unless columns are requested; tolerate the obvious aliases)."""
    return (rec.get("filename") or rec.get("full_path") or rec.get("path")
            or rec.get("name") or "")


def _hit_from_record(rec: dict) -> Hit:
    path = _record_path(rec)
    return Hit(
        path=path,
        name=rec.get("name") or os.path.basename(path),
        size=rec.get("size"),
        date_modified=rec.get("date_modified") or rec.get("dm") or "",
        date_created=rec.get("date_created") or rec.get("dc") or "",
        date_accessed=rec.get("date_accessed") or rec.get("da") or "",
        extension=rec.get("extension") or rec.get("ext") or "",
        attributes=rec.get("attributes") or rec.get("attrib") or "",
        run_count=rec.get("run_count") or rec.get("run-count"),
        raw=rec,
    )


def walk_search(query: str, *, max_results: int = None, match_path: bool = False,
                roots=None, budget_s: float = 25.0,
                max_dirs: int = 400_000) -> SearchResult:
    """The engine this module has when Everything is not installed.

    Everything is an INDEX; this is a walk. It is slower and it is bounded, and both of
    those facts are reported rather than hidden -- an empty bounded search is not an
    absence, and a caller told only "0 results" would conclude the file is not on the
    machine. That is the same mistake the search half of the web door was making the day
    this was written: reporting a wall as an empty world.

    Matching mirrors Everything's default: a bare term is a case-insensitive SUBSTRING of
    the file name. A term containing * or ? is treated as a glob instead.

    ``max_results`` is None/0 => no result cap (walk the whole budget); any other number
    stops after that many hits. The default is None so the bounded-and-honest walk does
    not silently page itself; the budget_s/max_dirs ceilings still apply and are reported
    via ``exhaustive``.
    """
    q = (query or "").strip()
    if not q:
        return SearchResult(query=query or "", ok=False, error="empty query", engine="walk")

    is_glob = any(ch in q for ch in "*?")
    needle = q.lower()
    started = time.monotonic()
    seen_roots, hits, scanned = [], [], 0
    visited = set()
    exhaustive = True
    cap = None if max_results is None or int(max_results) <= 0 else int(max_results)

    for root in (roots if roots is not None else _platform_roots()):
        if not root or not os.path.isdir(root):
            continue
        seen_roots.append(root)
        for dirpath, dirnames, filenames in os.walk(root, topdown=True, onerror=lambda e: None):
            if time.monotonic() - started > budget_s or scanned >= max_dirs:
                exhaustive = False
                break
            # Do not descend twice into the same real directory (junctions/symlinks on
            # Windows make USERPROFILE and LOCALAPPDATA overlap constantly).
            try:
                key = os.path.normcase(os.path.realpath(dirpath))
            except OSError:
                key = os.path.normcase(dirpath)
            if key in visited:
                dirnames[:] = []
                continue
            visited.add(key)
            scanned += 1
            dirnames[:] = [d for d in dirnames if d.lower() not in _WALK_SKIP]
            for name in filenames:
                hay = os.path.join(dirpath, name) if match_path else name
                hay_l = hay.lower()
                ok = fnmatch.fnmatch(hay_l, needle) if is_glob else (needle in hay_l)
                if ok:
                    hits.append(os.path.join(dirpath, name))
                    if cap is not None and len(hits) >= cap:
                        exhaustive = False
                        break
            if cap is not None and len(hits) >= cap:
                break
        if (cap is not None and len(hits) >= cap) or not exhaustive:
            break

    hits = _rank_exact_first(hits, needle)

    return SearchResult(query=q, paths=hits, ok=True, engine="walk",
                        exhaustive=exhaustive, scanned_dirs=scanned,
                        roots=seen_roots, elapsed_s=round(time.monotonic() - started, 2))


def _posix_finder_search(engine: str, binary: str, query: str, *,
                         max_results: int = 200, match_path: bool = False,
                         dirs_only: bool = False, files_only: bool = False,
                         scope: Optional[str] = None, regex: bool = False,
                         case: bool = False, timeout: float = 15.0) -> SearchResult:
    """Run a POSIX indexed finder (fd or locate) for `query` and return its paths.

    The Linux/macOS analogue of the es.exe half of `search`: a whole-machine NAME lookup
    that is faster than a walk WITHOUT depending on Everything. It maps the same clean flags
    to fd's grammar where trivially possible, and reports engine="fd" / "locate" so the
    `find` verb's render can tell the reader WHICH index answered (or that none existed and
    the walk was used instead).

    Fail-soft: a finder that is installed but errors (stale locate db, no permission) returns
    ok=False WITH the reason, never a false "no results" -- the same honest-refusal contract
    as the rest of this module. List argv, never a shell string.
    """
    q = (query or "").strip()
    if not q:
        return SearchResult(query=query or "", ok=False, error="empty query", engine=engine)
    if engine == "fd":
        # fd's grammar: fd [PATTERN] [PATH]; -t d (dirs) / -t f (files); -g for glob (case-sensitive);
        # -i case-insensitive; -p full-path (match against the whole path); -a show hidden too.
        argv = [binary, ".",
                "-a",            # include hidden files (Everything does not hide them either)
                "--max-results", str(int(max_results) or 2000)]
        if case:
            argv.append("-s")                    # fd's -s = case-sensitive
        else:
            argv.append("-i")                    # default match Like Everything: case-insensitive
        if match_path:
            argv.append("-p")                    # -p = full path, the fd analogue of -match-path
        if dirs_only:
            argv.append("-t"); argv.append("d")
        elif files_only:
            argv.append("-t"); argv.append("f")
        if regex:
            argv.append("-e"); argv.append(q)    # -e = regex pattern
        else:
            argv.append(q)
        if scope:
            argv.append(str(scope))
    else:  # locate
        argv = [binary, "-i"] if not case else [binary]
        if regex:
            argv.append("-r")
        argv.append(q)
        if max_results:
            argv.extend(["--limit", str(int(max_results))])
    try:
        proc = subprocess.run(argv, capture_output=True, timeout=timeout or 15.0)
    except subprocess.TimeoutExpired:
        return SearchResult(query=query, ok=False, engine=engine,
                            error=f"{engine} timed out after {timeout}s")
    except Exception:
        return SearchResult(query=query, ok=False, engine=engine,
                            error=f"{engine} could not run (missing or unavailable)")
    if proc.returncode != 0:
        return SearchResult(query=query, ok=False, engine=engine,
                            error=f"{engine} exited {proc.returncode}: "
                                  f"{(proc.stderr.decode('utf-8', 'replace') if hasattr(proc.stdout, 'decode') else str(proc.stderr))[:120]}")
    out = proc.stdout.decode("utf-8", "replace") if isinstance(proc.stdout, bytes) else str(proc.stdout)
    paths = [ln for ln in out.splitlines() if ln.strip()]
    if not paths:
        return SearchResult(query=query, paths=[], ok=True, engine=engine)
    ranked = _rank_exact_first(paths, q)
    cap = int(max_results) if max_results and int(max_results) > 0 else None
    return SearchResult(query=query, paths=ranked[:cap] if cap else ranked,
                        ok=True, engine=engine, exhaustive=(cap is None))


def search(query: str, *,
           max_results: int = 200,
           match_path: bool = False,
           sort_by_name: bool = True,
           timeout: float = 15.0,
           sort: str = "",
           columns: Optional[List[str]] = None,
           format: str = "",
           regex: bool = False,
           case: bool = False,
           whole_word: bool = False,
           dirs_only: bool = False,
           files_only: bool = False,
           scope: Optional[str] = None,
           attributes: Optional[str] = None) -> SearchResult:
    """Search the Everything index for ``query`` and return full paths.

    ``query`` is an Everything search — a bare word matches any substring of a file
    or folder name (case-insensitive). Wrap in spaces/wildcards for Everything's
    full syntax; we keep it boring: pass it through verbatim, no injection risk
    because we use a list argv, never a shell string.

    max_results caps output (default 200). match_path adds ``-match-path`` so the query is
    matched against the full path, not just the name. sort_by_name adds ``-s``, which ES sorts by FULL PATH (the
    parameter name predates the flag's documented meaning). A zero-timeout is not permitted (empty -> default).

    FULL CAPABILITY SURFACE (Daniil 2026-09-25) — the named params that map to es.exe:
      sort:       one of _SORT_KEYS, passed to -sort (replaces -s when set)
      columns:    list of property names -> -add-columns 'p;p;...'
      format:     'json' -> -json (structured per-hit records land in result.hits)
      regex/case/whole_word/dirs_only/files_only/scope/attributes -> the query grammar.
    """
    if not query or not query.strip():
        return SearchResult(query=query or "", ok=False, error="empty query")

    es = resolve_es()
    if es is None:
        # FALL BACK RATHER THAN REFUSE. The previous behaviour was an honest refusal --
        # it said plainly that no search had run -- but an honest refusal is still a door
        # that does not open, and on a machine without Everything this verb did not exist
        # for anybody. A bounded answer that admits its bounds beats no answer.
        #
        # POSIX first: if this is Linux/macOS and fd or locate is installed, use THAT (a real
        # whole-machine index) before degrading to the bounded walk -- the Linux analogue of
        # Everything. If no indexed finder exists on either platform, the walk is the fallback.
        posix = resolve_platform_finder()
        if posix[0] in ("fd", "locate"):
            return _posix_finder_search(posix[0], posix[1], query,
                                        max_results=max_results, match_path=match_path,
                                        dirs_only=dirs_only, files_only=files_only,
                                        scope=scope, regex=regex, case=case, timeout=timeout)
        return walk_search(query, max_results=max_results, match_path=match_path)

    # ES FLAG SHAPES, verified against es.exe 1.1.0.38 -h rather than assumed. Two of the three
    # flags this function used were wrong, and only one of them failed loudly:
    #   -n200   REJECTED -- "Error 6: Unknown switch". `-n` takes a SEPARATE argument.
    #   -path   ACCEPTED, WRONG MEANING. In ES, `-path <path>` restricts the search to a
    #           directory; matching the query against the full path is `-p`/`-match-path`.
    #           So match_path=True quietly searched for a folder named after the query.
    #   -s      correct, but it sorts by FULL PATH, not by name as the parameter implies.
    argv = [es, query]
    if match_path:
        argv.append("-match-path")
    if sort:
        if not is_valid_sort_key(sort):
            return SearchResult(query=query, ok=False,
                                error=f"unknown sort key {sort!r} (allowed: {sorted(_SORT_KEYS)} + -descending)")
        argv.extend(["-sort", sort])
    elif sort_by_name:
        argv.append("-s")
    if columns:
        argv.extend(["-add-columns", ";".join(columns)])
    if format in ("json", "csv"):
        argv.append("-json" if format == "json" else "-csv")
        argv.extend(["-date-format", "1"])  # ISO-8601 dates, parseable
        # -json/-csv alone emit ONLY `filename`; the metadata surface requires explicit
        # columns. When the caller asked for a structured format but no columns, request the
        # full metadata set so the structured result is actually useful (the whole point).
        if not columns:
            argv.extend(["-add-columns",
                         "size;date-modified;date-created;date-accessed;extension;attributes"])
    argv.extend(_build_query_flags(
        regex=regex, case=case, whole_word=whole_word,
        dirs_only=dirs_only, files_only=files_only,
        scope=scope, attributes=attributes,
    ))
    # OVER-FETCH, THEN RANK, THEN TRUNCATE. es.exe applies `-n` with ITS OWN sort order, so
    # asking for exactly max_results lets the cap discard the exact-basename match before we
    # ever see it -- ranking afterwards can only reorder what survived. Measured: `es.exe`
    # with -n 4 returned WhoUses.exe / SetupAsusServices.exe / FindPackages.exe / Cities.exe
    # and the actual es.exe was not among them. Pull a wider window, rank, then cut.
    _fetch = max(int(max_results) * 10, 200)
    argv.extend(["-n", str(_fetch)])

    try:
        _rc, _out, _err, _repaired = _run_es(argv, timeout)
    except subprocess.TimeoutExpired:
        return SearchResult(query=query, ok=False, error=f"timed out after {timeout}s")
    except OSError as e:
        return SearchResult(query=query, ok=False, error=f"spawn failed: {e}")

    if _rc != 0:
        err = (_err or "").strip() or f"exit {_rc}"
        return SearchResult(query=query, ok=False, error=err)

    if format in ("json", "csv"):
        parsed = _parse_json_hits(_out) if format == "json" else _parse_csv_hits(_out)
        # Same rule as the path form, through the SAME helper (shared intent, Hits not paths).
        # An inline copy here is exactly how --sort stayed honored on one path and not another.
        parsed = _rank_exact_first(parsed, query, sorted_by=sort, key=lambda h: h.path)
        sliced = parsed[:int(max_results)]
        return SearchResult(
            query=query, paths=[h.path for h in sliced], hits=sliced,
            ok=True, engine="everything", exhaustive=len(parsed) < _fetch,
            undecodable=_repaired,
        )

    lines = [ln.rstrip() for ln in _out.splitlines() if ln.strip()]
    ranked = _rank_exact_first(lines, query, sorted_by=sort)
    # `exhaustive` reports whether ES had MORE than our fetch window, not whether we trimmed
    # to max_results -- the caller asked for a page, and a page is not a bounded search.
    return SearchResult(query=query, paths=ranked[:int(max_results)], ok=True,
                        engine="everything", exhaustive=len(lines) < _fetch,
                        undecodable=_repaired)


def search_page(query: str, *, limit: int = None, offset: int = 0,
                match_path: bool = False, sort_by_name: bool = True,
                timeout: float = 15.0,
                sort: str = "",
                columns: Optional[List[str]] = None,
                format: str = "",
                regex: bool = False,
                case: bool = False,
                whole_word: bool = False,
                dirs_only: bool = False,
                files_only: bool = False,
                scope: Optional[str] = None,
                attributes: Optional[str] = None) -> SearchResult:
    """Search the Everything index and return a PAGED slice of the ranked result.

    search() hard-caps at ``max_results`` because it asks ES for a fixed over-fetch
    window (``max_results * 10``, floor 200) and trims -- which is correct for a single
    page but makes results ``limit+1`` onward unreachable. This is the paged form: it
    over-fetches a window wide enough to cover ``offset + limit`` (floor 200 for small
    offsets), ranks exact-basename-first, then slices ``[offset : offset+limit]``.

    ``limit`` is now the SIZE OF ONE PAGE from ``offset``, NOT a cap on how much the
    machine can be searched. ``limit=None`` (the default) means NO CAP: return every
    matching path the index holds, ranked exact-basename-first, after ``offset`` skips.
    A caller that wants a bounded page asks for one explicitly (``limit=200``); a caller
    that just says "find it" gets the whole answer, because a silent default ceiling is
    how a wide query on this machine (`es.ex`, `lib`, `.env`) hid every hit past 200.

    ``exhaustive`` is set from the FULL ES answer (all lines, not the slice), so a caller
    can tell "there are more pages past this one" from "we saw everything".

    The full-capability params (sort/columns/format/regex/case/whole_word/dirs_only/
    files_only/scope/attributes) pass through to search(), which owns argv construction.
    ``format='json'`` returns structured Hit records in ``result.hits`` (and a bare-path
    projection in ``result.paths``), sliced to the same offset/limit window.
    """
    if not query or not query.strip():
        return SearchResult(query=query or "", ok=False, error="empty query")

    offset = max(int(offset or 0), 0)
    # limit=None/0 => "no cap, return everything the index holds". Any other number is a
    # page SIZE from ``offset`` -- we still OVER-FETCH then rank then slice so the
    # exact-basename match survives, but the returned slice is bounded only when asked.
    unlimited = limit is None or int(limit or 0) <= 0
    limit = 0 if unlimited else max(int(limit), 1)

    es = resolve_es()
    if es is None:
        # Fall back to the bounded walk; it has no paging, so honour offset/limit by
        # slicing its ranked result (best effort -- the walk may itself be bounded).
        walked = walk_search(query, max_results=0 if unlimited else offset + limit,
                             match_path=match_path)
        walked.paths = walked.paths[offset:] if unlimited else walked.paths[offset:offset + limit]
        return walked

    # OVER-FETCH, THEN RANK, THEN (optionally) SLICE. When unlimited, ask ES for
    # everything (a window wide enough that the -n cap is not the story); when bounded,
    # fetch enough to reach offset+limit so the slice exists in what we hold. Rank first
    # so the exact-basename match still lands at the top of whatever we return (the
    # cap-before-rank bug paid for once).
    fetch = None if unlimited else max((offset + limit) * 10, 200)
    argv = [es, query]
    if match_path:
        argv.append("-match-path")
    if sort:
        if not is_valid_sort_key(sort):
            return SearchResult(query=query, ok=False,
                                error=f"unknown sort key {sort!r} (allowed: {sorted(_SORT_KEYS)} + -descending)")
        argv.extend(["-sort", sort])
    elif sort_by_name:
        argv.append("-s")
    if columns:
        argv.extend(["-add-columns", ";".join(columns)])
    if format in ("json", "csv"):
        argv.append("-json" if format == "json" else "-csv")
        argv.extend(["-date-format", "1"])
        if not columns:
            argv.extend(["-add-columns",
                         "size;date-modified;date-created;date-accessed;extension;attributes"])
    argv.extend(_build_query_flags(
        regex=regex, case=case, whole_word=whole_word,
        dirs_only=dirs_only, files_only=files_only,
        scope=scope, attributes=attributes,
    ))
    if fetch is not None:
        argv.extend(["-n", str(fetch)])

    try:
        _rc, _out, _err, _repaired = _run_es(argv, timeout)
    except subprocess.TimeoutExpired:
        return SearchResult(query=query, ok=False, error=f"timed out after {timeout}s")
    except OSError as e:
        return SearchResult(query=query, ok=False, error=f"spawn failed: {e}")

    if _rc != 0:
        err = (_err or "").strip() or f"exit {_rc}"
        return SearchResult(query=query, ok=False, error=err)

    if format in ("json", "csv"):
        parsed = _parse_json_hits(_out) if format == "json" else _parse_csv_hits(_out)
        parsed = _rank_exact_first(parsed, query, sorted_by=sort, key=lambda h: h.path)
        sliced = parsed[offset:] if unlimited else parsed[offset:offset + limit]
        return SearchResult(
            query=query, paths=[h.path for h in sliced], hits=sliced,
            ok=True, engine="everything",
            exhaustive=True if unlimited else len(parsed) < fetch,
            undecodable=_repaired,
        )

    lines = [ln.rstrip() for ln in _out.splitlines() if ln.strip()]
    ranked = _rank_exact_first(lines, query, sorted_by=sort)
    sliced = ranked[offset:] if unlimited else ranked[offset:offset + limit]
    # Unlimited means we returned everything ES gave us, therefore exhaustive by
    # definition (there is no further page). Bounded means ES may hold more than our
    # fetch window -- report it honestly so the caller can page.
    return SearchResult(query=query, paths=sliced, ok=True,
                        engine="everything", exhaustive=True if unlimited else len(lines) < fetch,
                        undecodable=_repaired)


def format_result(res: SearchResult) -> str:
    """Human-readable render for the CLI/MCP door (kept out of search() so search()
    stays a pure value-returning seam)."""
    if not res.ok:
        return f"ERROR: {res.error or 'search unavailable'}"

    if res.engine == "walk":
        scope = (f"walked {res.scanned_dirs} dir(s) under {len(res.roots)} root(s) "
                 f"in {res.elapsed_s}s")
        if not res.paths:
            if res.exhaustive:
                return (f"(no matches for {res.query!r} -- the walk COMPLETED: {scope}. "
                        f"Not present under those roots.)")
            # THE LINE THAT MATTERS. A bounded miss must never read as absence.
            return (f"(no matches for {res.query!r}, but THE SEARCH WAS BOUNDED: {scope} "
                    f"and hit its budget before finishing. This is NOT evidence the file "
                    f"is absent -- raise --timeout, narrow with --path, or install "
                    f"Everything (voidtools.com) for the indexed whole-machine answer.)")
        tail = "" if res.exhaustive else "  [BOUNDED -- more may exist beyond the budget]"
        return (f"{res.count} match(es) for {res.query!r}  [engine: walk, {scope}]{tail}:"
                + "\n" + "\n".join(res.paths))

    # A REPAIRED NAME IS A LOSS, AND IT IS SAID OUT LOUD. The strings below no longer round-trip
    # to a real file, so a caller that compares one against a real path and finds no match must
    # not read that as absence. This notice is also the only trace that the old strict decode
    # would have discarded the WHOLE result set here and called it "nothing found".
    note = ""
    if getattr(res, "undecodable", 0):
        note = (f"\n  [{res.undecodable} name(s) contained bytes that are NOT VALID UTF-8 and were "
                f"REPAIRED with � -- those paths will not match a real filename exactly. "
                f"Nothing was dropped.]")
    if not res.paths:
        if getattr(res, "undecodable", 0):
            return (f"(no decodable matches for {res.query!r} -- Everything answered, but "
                    f"{res.undecodable} name(s) were NOT VALID UTF-8. This is UNCHECKABLE, "
                    f"NOT an absence.)")
        return f"(no matches for {res.query!r} — Everything answered, nothing found)"
    header = f"{res.count} match(es) for {res.query!r}  [engine: Everything index]:"
    return header + note + "\n" + "\n".join(res.paths)


def format_hits(res: SearchResult) -> str:
    """Human-readable render of the STRUCTURED (full-capability) result -- the rich table.

    One aligned line per Hit: a rank marker, mtime, size, then path, so `find` reads as a
    sortable inventory where the eye lands on the answer. The rank marker is the piece
    _rank_exact_first already computed and used to discard: the exact-basename match gets a
    ★ so a reader skimming 200 decoys still sees the ONE hit that is actually named what
    they asked. mtime is the inventory combo's fuel: "when was this file last modified"
    beside "where is it" -- recency is the tiebreaker that turns "42 paths" into "open this".
    """
    if not res.ok:
        return f"ERROR: {res.error or 'search unavailable'}"
    if not res.hits:
        return f"(no matches for {res.query!r} — Everything answered, nothing found)"

    base = os.path.basename(str(res.query or "").strip().lower())
    rows = []
    for h in res.hits:
        is_exact = os.path.basename(h.path).lower() == base
        mark = "★" if is_exact else " "
        mtime = h.date_modified or ""
        size = "" if h.size is None else f"{h.size:>11}"
        rows.append(f"{mark} {mtime[:19]:<19} {size}  {h.path}")

    header = (f"{len(res.hits)} match(es) for {res.query!r}  [engine: {res.engine}, "
              f"structured; ★ = exact basename; columns: mtime, size]:")
    return header + "\n" + "\n".join(rows)


def format_csv(res: SearchResult) -> str:
    """The machine-readable CSV projection of a structured result (es.exe's own format,
    re-serialized so the agent door can hand a caller CSV even when the query ran as json).

    A bare `find --csv` reaches es.exe's native -csv directly; this exists for the path
    where a caller has a structured SearchResult in hand and wants it flattened to CSV --
    one row per hit, the exact columns es.exe -add-columns would emit.
    """
    import csv as _csv
    import io as _io
    buf = _io.StringIO()
    w = _csv.writer(buf)
    w.writerow(["Filename", "Size", "Date Modified", "Date Created", "Date Accessed",
                "Extension", "Attributes", "Run Count"])
    for h in res.hits:
        w.writerow([h.path, h.size or "", h.date_modified, h.date_created,
                    h.date_accessed, h.extension, h.attributes, h.run_count or ""])
    return buf.getvalue().rstrip("\r\n")


def format_result_json(res: SearchResult) -> str:
    """Serialize the full result (paths + structured hits) as JSON for callers that
    want machine-readable output rather than the human render."""
    import dataclasses
    def _hit(h):
        d = dataclasses.asdict(h)
        d.pop("raw", None)
        return d
    return json.dumps({
        "query": res.query,
        "ok": res.ok,
        "error": res.error,
        "engine": res.engine,
        "exhaustive": res.exhaustive,
        "count": res.count,
        "paths": res.paths,
        "hits": [_hit(h) for h in res.hits],
    }, ensure_ascii=False, indent=2)
