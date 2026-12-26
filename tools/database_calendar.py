"""Identify the tested summer calendar from the database loaded into a save."""
import re
import warnings

import fmsave

DATABASE = re.compile(rb'eman\x01\x1a(.{4})([^\x00]{1,512}?)CBDN\x01(?:\x12(..)|\x01(....))htua', re.S)
JULY_NAMES = {
    "096 - italian youth revolution v.0.96.0 - bergamo atalanta",
    "096 - fm27 - italian youth revolution v.0.96.0 - u23 u20 u18",
    "096-fm27-italian-youth-revolution",
}


def intake_calendar(path):
    if path.is_symlink() or not path.is_file() or path.suffix.casefold() != ".fm":
        raise ValueError("A local save is required")
    before = path.stat()
    with warnings.catch_warnings(record=True), fmsave.open(path) as game:
        if game.info.build != "27.2.1+2536568":
            raise ValueError("Unsupported game build")
        with game._context.section("game_db") as section:
            entries = set()
            count = 0
            database = bytes(section)
            for length, title, small, large in DATABASE.findall(database):
                if int.from_bytes(length, "little") == len(title):
                    name = title.decode("utf-8", "replace").casefold().removesuffix(".fmf")
                    entries.add((name, int.from_bytes(small or large, "little")))
                    count += 1
            if count != database.count(b"CBDN\x01"):
                raise ValueError("Incomplete database identity")
    after = path.stat()
    if (before.st_size, before.st_mtime_ns) != (after.st_size, after.st_mtime_ns):
        raise ValueError("Save changed during verification")
    matches = {(name, changes) for name, changes in entries if name in JULY_NAMES}
    if not matches:
        return "legacy"
    if len(matches) != 1 or next(iter(matches))[1] != 154699:
        raise ValueError("Unexpected Italian Youth Revolution 0.96 database")
    if len([name for name, _ in entries if "italian youth revolution" in name or name in JULY_NAMES]) != 1:
        raise ValueError("More than one Italian Youth Revolution editor file")
    return "iyr-096"
