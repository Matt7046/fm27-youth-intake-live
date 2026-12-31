"""Identify the tested summer calendar from the database loaded into a save."""
import re
import warnings

import fmsave

DATABASE = re.compile(rb'eman\x01\x1a(.{4})([^\x00]{1,512}?)CBDN\x01(?:\x12(..)|\x01(....))htua', re.S)
JULY_DATABASES = {
    "096 - italian youth revolution v.0.96.0 - bergamo atalanta": ("iyr-096", 154699),
    "096 - fm27 - italian youth revolution v.0.96.0 - u23 u20 u18": ("iyr-096", 154699),
    "096-fm27-italian-youth-revolution": ("iyr-096", 154699),
    "100 - italian youth revolution v.1.0 - prova calendario": ("iyr-100", 154699),
    "100 - italian youth revolution v.1.0 - calendario e staff": ("iyr-100", 154699),
    "100 - italian youth revolution v.1.0 - staff parma torino": ("iyr-100", 154699),
    "100 - italian youth revolution v.1.0 - prova sei giornate": ("iyr-100", 154699),
    "100 - italian youth revolution v.1.00.0 - prova coppa primavera": ("iyr-100", 154699),
    "100 - iyr - torneo a cinque e giovanili uefa": ("iyr-100", 154931),
    "100-uefa-u18-fm": ("iyr-100", 154931),
    "fm27 italian youth revolution 1.1": ("iyr-110", 155263),
    "111 - fm27 italian youth revolution 1.11.0": ("iyr-110", 155263),
    "1.1 - fm27 italian youth revolution - prova primavera": ("iyr-110", 155072),
    "1.1 - fm27 italian youth revolution - prova primavera k4": ("iyr-110-inactive", 155161),
    "1.1 - fm27 italian youth revolution - prova primavera l": ("iyr-110", 155161),
    "1.1 - fm27 italian youth revolution - prova primavera m": ("iyr-110", 155161),
    "1.1 - fm27 italian youth revolution - prova primavera n": ("iyr-110", 155161),
    "1.1 - fm27 italian youth revolution - prova primavera o": ("iyr-110", 155161),
}


def identify_calendar(entries):
    # FM writes the same Editor-file identity on multiple database records.
    youth_files = {(name, changes) for name, changes in entries
                   if "italian youth revolution" in name or name in JULY_DATABASES}
    known_files = [(name, changes) for name, changes in youth_files if name in JULY_DATABASES]
    if not known_files:
        return "legacy"
    if len(youth_files) != 1:
        raise ValueError("More than one Italian Youth Revolution editor file")
    name, changes = known_files[0]
    calendar, expected_changes = JULY_DATABASES[name]
    if changes != expected_changes:
        raise ValueError("Unexpected Italian Youth Revolution database change count")
    return calendar


def calendar_from_game(game):
    if game.info.build != "27.2.1+2536568":
        raise ValueError("Unsupported game build")
    with game._context.section("game_db") as section:
        entries = []
        database = bytes(section)
        for length, title, small, large in DATABASE.findall(database):
            if int.from_bytes(length, "little") == len(title):
                name = title.decode("utf-8", "replace").casefold().removesuffix(".fmf")
                entries.append((name, int.from_bytes(small or large, "little")))
        if len(entries) != database.count(b"CBDN\x01"):
            raise ValueError("Incomplete database identity")
    return identify_calendar(entries)


def intake_calendar(path):
    if path.is_symlink() or not path.is_file() or path.suffix.casefold() != ".fm":
        raise ValueError("A local save is required")
    before = path.stat()
    with warnings.catch_warnings(record=True), fmsave.open(path) as game:
        calendar = calendar_from_game(game)
    after = path.stat()
    if (before.st_size, before.st_mtime_ns) != (after.st_size, after.st_mtime_ns):
        raise ValueError("Save changed during verification")
    return calendar
