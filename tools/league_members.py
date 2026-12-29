"""Read Italian competition membership from the saved season, including promotions."""
from collections import defaultdict
import datetime as dt
import json
from pathlib import Path

# Database competition IDs are stable. Team indices and the clubs in each
# division are career-specific. Round robin calendars exclude play-offs.
DIVISIONS = {
    32: ('A',20), 33: ('B',20),
    **{43127172+i: ('C',20) for i in range(3)},
    **{1400400+i: ('D',18) for i in range(9)},
    43344138: ('P1',20), 43344140: ('P2',16), 43344141: ('P2',16),
    43344150: ('U18',13), 43344151: ('U18',13), 43344152: ('U18',14),
}

PRIMAVERA_LOWER = {
    43344144: ('P3', 12), 43344145: ('P3', 12),
    2000121414: ('P4', 11), 2000121415: ('P4', 11),
}
PRIMAVERA = frozenset(('P1', 'P2', 'P3', 'P4'))
YOUTH = PRIMAVERA | {'U18'}

# V.0.95.0 uses Editor copies. fmsave reports the high word of the copy
# UID, not the transient competition number shown in the game.
AB_ORIGINAL = (43344150, 43344151, 43344152)
AB_COPIES = (131617455, 638757999, 630858138)

def calendar(game, season, divisions=DIVISIONS):
    ab = set(AB_ORIGINAL) if set(AB_ORIGINAL) <= divisions.keys() else set()
    candidates = set(divisions) | (set(AB_COPIES) if ab else set())
    codes = {}
    for c in game.competitions():
        if c.database_id not in candidates:
            continue
        if c.id in codes or c.database_id in codes.values():
            raise ValueError('Ambiguous division ID')
        codes[c.id] = c.database_id
    if not (set(divisions)-ab) <= set(codes.values()):
        raise ValueError('Missing or ambiguous division')
    stages = defaultdict(set)
    for f in game.fixtures():
        if f.competition_id in codes and f.season_start_year==season and f.date:
            if f.home_team_id is not None and f.away_team_id is not None:
                stages[codes[f.competition_id],f.stage_id].add((f.home_team_id,f.away_team_id))
    if ab:
        # The old records can still exist in the database with no games.
        # Never combine calendars from two editions or fill a missing group.
        live = {cid for cid, _ in stages} & (ab | set(AB_COPIES))
        if live not in (ab, set(AB_COPIES)):
            raise ValueError('Missing or mixed U18 A/B calendars')
        if live != ab:
            divisions = {**{k:v for k,v in divisions.items() if k not in ab},
                         **{b:divisions[a] for a,b in zip(AB_ORIGINAL,AB_COPIES)}}
            ab = live
    members = {}
    observed = []
    for cid, (division, size) in divisions.items():
        allowed = (12,13,14) if cid in ab else (size if isinstance(size,tuple) else [size])
        pools=[pairs for (comp,_),pairs in stages.items()
               if comp==cid and any(len(pairs)==n*(n-1) for n in allowed)]
        if len(pools)!=1:
            raise ValueError(f'No complete calendar for {cid} in {season}')
        teams={tid for pair in pools[0] for tid in pair}
        if len(teams) not in allowed or pools[0]!={(a,b) for a in teams for b in teams if a!=b} or teams & members.keys():
            raise ValueError(f'Ambiguous membership for {cid}')
        if cid in ab:
            observed.append(len(teams))
        members.update({tid:division for tid in teams})
    if ab:
        # Each reserve in Serie B takes a senior slot but brings no extra U18.
        expected = 40
        if {32,33} <= divisions.keys():
            senior = {t for t,d in members.items() if d in ('A','B')}
            parents = {t.team_id:c for c in game._context.club_index().club_by_uid.values()
                       for t in c.teams if t.club_uid==c.uid and t.team_id in senior}
            if parents.keys()!=senior:
                raise ValueError('Unknown Serie A/B membership')
            expected = sum(not c.parent_club_uid for c in parents.values())
        if sum(observed)!=expected or max(observed)-min(observed)>1:
            raise ValueError('Unexpected U18 A/B group sizes')
    return members

def current_scope(game, season, u23, *, lower_primavera=False):
    divisions = {**DIVISIONS, **PRIMAVERA_LOWER} if lower_primavera else DIVISIONS
    roster = calendar(game, season, divisions)
    clubs=game._context.club_index().club_by_uid
    rows=[]
    for club in clubs.values():
        for team in club.teams:
            tid=team.team_id
            if tid not in roster or team.club_uid!=club.uid:
                continue
            uid=club.unique_id
            division=roster[tid]
            owner=clubs.get(club.parent_club_uid)
            parent=owner.unique_id if owner else uid
            if not uid or not parent or team.slot!=0 or team.team_type.raw!=0:
                raise ValueError('Unknown team type')
            if division in YOUTH:
                if not owner or division in ('P3', 'P4') and team.max_age != 20:
                    raise ValueError('Unexpected youth affiliate')
            elif owner and u23.get(uid)!=parent:
                raise ValueError('Unexpected second team')
            rows.append([division,tid,uid,parent])
    if len(rows)!=len(roster) or len({r[1] for r in rows})!=len(rows) or len({r[2] for r in rows})!=len(rows):
        raise ValueError('Duplicate or missing team')
    primavera = [parent for division, _, _, parent in rows if division in PRIMAVERA]
    if len(set(primavera)) != len(primavera):
        raise ValueError('Duplicate Primavera parent')
    seniors={uid for d,_,uid,parent in rows if d in ('A','B') and uid==parent}
    affiliates=[parent for d,_,_,parent in rows if d=='U18']
    if len(affiliates)!=len(seniors) or set(affiliates)!=seniors:
        raise ValueError('U18 A/B affiliates do not match the current senior clubs')
    return sorted(rows)

def first_teams(game, season):
    ids = {c.id for c in game.competitions() if c.database_id == 32}
    if len(ids) != 1:
        raise ValueError("Missing or duplicate Serie A")
    stages = defaultdict(set)
    for f in game.fixtures():
        if f.competition_id in ids and f.season_start_year == season and f.date:
            if f.home_team_id is not None and f.away_team_id is not None:
                stages[f.stage_id].add((f.home_team_id, f.away_team_id))
    complete = [p for p in stages.values() if len(p) == 380]
    if len(complete) != 1:
        raise ValueError("No complete Serie A calendar")
    pairs = complete[0]
    members = {x for pair in pairs for x in pair}
    if len(members) != 20 or pairs != {(a,b) for a in members for b in members if a != b}:
        raise ValueError("Serie A does not have 20 distinct teams in a double round robin")
    by_team = {}
    for club in game._context.club_index().club_by_uid.values():
        for team in club.teams:
            if team.team_id not in members or team.club_uid != club.uid:
                continue
            if team.slot != 0 or team.team_id in by_team or not club.unique_id:
                raise ValueError("Unexpected Serie A team")
            by_team[team.team_id] = club.unique_id
    if len(set(by_team.values())) != 20:
        raise ValueError("Incomplete Serie A mapping")
    return by_team

if __name__ == "__main__":
    import fmsave, sys
    from season_reader import get_hash
    path = Path(sys.argv[1])
    digest = get_hash(path)
    with fmsave.open(path) as game:
        day = game.info.game_date
        year = day.year - int(day.month < 7)
        teams = first_teams(game, year)
    if get_hash(path) != digest:
        raise ValueError("Snapshot changed")
    result = dict(sha=digest, date=day.isoformat(), year=year, teams=teams)
    path.with_name("serie-a.json").write_text(json.dumps(result), encoding="utf-8")
    print(year, len(teams), sorted(teams.values()))
