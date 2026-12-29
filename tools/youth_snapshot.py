"""Additional, read-only evidence for the experimental YIR U18 follow-up."""
from collections import Counter
from dataclasses import astuple
import hashlib
from league_members import calendar, PRIMAVERA

# Copied Serie C competitions in the Editor export. Never count the legacy leagues.
C_GROUPS = {uid: ('U18C', (14, 15, 16)) for uid in
            (707429746, 104594897, 174212895, 809749822)}
ACADEMY = 60021565
SAMMARINESE_LEAGUE = 43032015


def families(game, season, scope, sides, clubs, u23, *, include_serie_c=True):
    groups = calendar(game, season, C_GROUPS) if include_serie_c else {}
    youth = {p: uid for d, _, uid, p in scope if d == 'U18'}
    third = {uid for d, _, uid, p in scope if d == 'C' and uid == p}
    expected = third | {ACADEMY}
    current = set()
    for tid in groups:
        c, t = sides[tid]
        owner = clubs[c.parent_club_uid].unique_id
        if owner in youth or t.slot != 0 or t.team_type.raw != 0 or t.max_age != 18:
            raise ValueError('Ambiguous U18 C member')
        current.add(owner)
        youth[owner] = c.unique_id
    if include_serie_c and (current != expected or len(current) != len(groups)):
        raise ValueError('U18 C parents do not match Serie C and Academy')
    primavera = {p: uid for d, _, uid, p in scope if d in PRIMAVERA}
    selected = {c.unique_id: c for c in clubs.values() if c.unique_id in youth}
    if selected.keys() != youth.keys():
        raise ValueError('Unknown parent')
    academy_active = False
    if include_serie_c:
        academy_first = selected[ACADEMY].teams[0].team_id
        domestic = {c.id for c in game.competitions() if c.database_id == SAMMARINESE_LEAGUE}
        academy_active = len(domestic) == 1 and any(
            f.competition_id in domestic and f.season_start_year == season and f.date
            and academy_first in (f.home_team_id, f.away_team_id) for f in game.fixtures())
    rows, mapping = [], {}
    for parent, c in sorted(selected.items()):
        linked = {}
        for ref in c.teams:
            other, t = sides[ref.team_id]
            if t.slot != 0 or t.team_type.raw != 0:
                raise ValueError('Unknown role')
            if other.uid == c.uid:
                role = 0
            elif other.parent_club_uid != c.uid:
                raise ValueError('Broken reciprocal link')
            elif u23.get(other.unique_id) == parent:
                role = 23
            elif t.max_age in (18, 20):
                role = t.max_age
            else:
                raise ValueError('Unknown affiliate')
            if role in linked or ref.team_id in mapping:
                raise ValueError('Duplicate team')
            linked[role] = (other.unique_id, ref.team_id)
            mapping[ref.team_id] = (parent, other.unique_id)
        if (linked[0][0] != parent or linked[18][0] != youth[parent]
                or parent in primavera and linked[20][0] != primavera[parent]):
            raise ValueError('Youth calendar mismatch')
        rows.append([parent, linked[18][0], linked[20][0], linked.get(23, (0, 0))[0],
                     int(parent in primavera), linked[0][1], linked[18][1],
                     linked[20][1], linked.get(23, (0, 0))[1], int(parent == ACADEMY and academy_active)])
    return rows, mapping


def datecode(value):
    return int(value.strftime('%Y%m%d')) if value else 0


def snapshot(game, season, scope, sides, clubs, u23, stable, *, levels=None, ratings=None, include_serie_c=True):
    teams, mapping = families(game, season, scope, sides, clubs, u23, include_serie_c=include_serie_c)
    people, counts = [], Counter()
    for p in game.players():
        counts[p.unique_id] += 1
        if p.team_id not in mapping:
            continue
        parent, team = mapping[p.team_id]
        if levels is not None and p.unique_id:
            a = p.ability
            levels[p.unique_id] = (a.current or 0, a.potential or 0) if a else (0, 0)
        if ratings is not None and p.unique_id and p.positions and p.raw_attributes:
            ratings[p.unique_id] = (bytes(astuple(p.positions)), bytes(astuple(p.raw_attributes)))
        c = p.contract
        loan = bool(p.on_loan or p.loan_parent_club_uid or c and (c.on_loan or c.loan_parent_club_uid))
        owned = bool(c and not loan and stable(c.club_uid) == parent and stable(p.club_uid) == parent)
        people.append([parent, team, p.unique_id, datecode(p.birth_date),
                       datecode(c.start) if c else 0, datecode(c.end) if c else 0,
                       p.positions.gk if p.positions else -1, int(owned)])
    # Unknown or repeated identities may still indicate the presence of a keeper.
    # Retain this fact, but never issue a move or rely on them as a replacement.
    for p in people:
        if not p[2] or counts[p[2]] != 1:
            p[2] = p[-1] = 0
    return teams, sorted(people)


def store_snapshot(folder, day, digest, snapshot, *, partial=False):
    teams, people = snapshot
    kind = 'YIR96-AB' if partial else 'YIR96'
    lines = [f'{kind}\t{day:%Y%m%d}\t{digest.upper()}']
    for tag, rows in (('T', teams), ('P', people)):
        lines.extend(tag + '\t' + '\t'.join(map(str, r)) for r in rows)
    lines.append(f'END\t{len(teams)}\t{len(people)}')
    payload = ('\n'.join(lines) + '\n').encode('ascii')
    (folder / 'youth.tsv').write_bytes(payload)
    (folder / 'youth.sha').write_text(hashlib.sha256(payload).hexdigest().upper(), encoding='ascii')


def store_intake(folder, day, digest, ids, levels, people):
    # Every existing ID, including players outside Italy or with repeated IDs,
    # must veto a later "new intake" match. Never export names or edit a save.
    known = sorted(uid for uid in ids if uid and uid > 0)
    lines = [f'YIR96-K\t{day:%Y%m%d}\t{digest.upper()}', '\t'.join(map(str, known))]
    for row in people:
        uid = row[2]
        if uid:
            ca, pa = levels[uid]
            lines.append(f'{uid}\t{ca}\t{pa}')
    lines.append(f'END\t{len(known)}\t{len(lines)-2}')
    payload = ('\n'.join(lines) + '\n').encode('ascii')
    (folder / 'intake.tsv').write_bytes(payload)
    (folder / 'intake.sha').write_text(hashlib.sha256(payload).hexdigest().upper(), encoding='ascii')



def store_ratings(folder, day, digest, ratings, people):
    # The companion never selects a player or issues an FM command.
    rows = [f'YIR96-R\t{day:%Y%m%d}\t{digest.upper()}']
    for p in people:
        uid = p[2]
        if uid and uid in ratings:
            role, skills = ratings[uid]
            if len(role) != 15 or len(skills) != 52:
                raise ValueError('Unexpected skill profile')
            rows.append(f'{uid}\t{role.hex()}\t{skills.hex()}')
    rows.append(f'END\t{len(rows)-1}')
    payload = ('\n'.join(rows) + '\n').encode('ascii')
    (folder / 'ratings.tsv').write_bytes(payload)
    (folder / 'ratings.sha').write_text(hashlib.sha256(payload).hexdigest().upper(), encoding='ascii')
