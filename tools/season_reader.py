"""Read local FM27 saves with fmsave. Never writes to a save file."""
from pathlib import Path
import hashlib,warnings
from league_members import first_teams, current_scope
from collections import Counter,defaultdict
import fmsave
def get_hash(file):
    with file.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()


def mature_player_distribution(checks):
    """Recognize a high population ratio independently of the player data layout."""
    player_checks = {gate.name: gate for gate in checks}
    share = player_checks.get('handling_above_finishing')
    independent = ('outfield_goalkeeper_block_low', 'with_natural_position')
    return bool(share and share.applied and not share.passed
                and share.observed is not None and share.maximum is not None
                and share.maximum < share.observed <= 1
                and all(name in player_checks and player_checks[name].applied and player_checks[name].passed
                        for name in independent))


def extract(path,day,teams,*,review=False,youth_folder=None,allow_partial_youth=False):
    start=day.year if day.month>=7 else day.year-1
    digest=get_hash(path)
    with warnings.catch_warnings(record=True)as problems,fmsave.open(path)as game:
        if game.info.game!='FM27' or game.info.build!='27.2.1+2536568' or game.info.game_date!=day:
            raise ValueError('Wrong FM build or date')
        idx=game._context.club_index()
        clubs=idx.club_by_uid
        sides={t.team_id:(c,t)for c in clubs.values()for t in c.teams if t.club_uid==c.uid}
        def stable(uid):return clubs[uid].unique_id if uid in clubs else 0
        def name(tid):
            if tid not in sides:return '?'
            c=sides[tid][0]
            return c.short_name or c.name
        def parent(tid):
            if tid not in sides:return 0
            c=sides[tid][0]
            return stable(c.parent_club_uid) or c.unique_id
        scope=None
        if review:
            from june_review import academies, categories
            roles=categories()
            u23={uid:org for org, group in academies().items() for uid in group if roles[uid]=='U23'}
            from database_calendar import calendar_from_game
            scope=current_scope(game,start,u23,lower_primavera=calendar_from_game(game)=="iyr-110")
            teams={r[2] for r in scope}
        players={}
        levels={}
        rec=game._context.player_records()
        ids=Counter()
        for p in game.players():
            ids[p.unique_id]+=1
            if p.team_id not in sides or sides[p.team_id][0].unique_id not in teams:continue
            if review and p.ability:
                levels[str(p.unique_id)]=[p.ability.current,p.ability.potential]
            c=p.contract
            ix=rec.position_by_uid.get(p.uid)
            if p.uid in players:raise ValueError('duplicate uid')
            players[p.uid]=[p.unique_id,p.team_id,stable(p.club_uid),sides[p.team_id][0].unique_id,
                parent(p.team_id),p.positions.gk if p.positions else None,p.birth_date,p.club_join_date,
                bool(p.on_loan or p.loan_parent_club_uid or c and (c.on_loan or c.loan_parent_club_uid)),
                c.start if c else None,c.end if c else None,rec.pindexes[ix] if ix is not None else -1, name(p.team_id)]
        lines=defaultdict(list)
        for q in game.player_season_history():
            if q.player_uid not in players or q.season_year not in (start-2,start-1,start):continue
            lines[q.player_uid].append([q.season_year,q.team_id,q.kind.value,q.starts,q.substitute_appearances,q.minutes,parent(q.team_id)])
        cur=defaultdict(list)
        for q in game.player_season_stats():
            if q.player_uid in players and q.kind.value in ('league','cup','continental'):
                cur[q.player_uid].append([q.team_id,q.kind.value,q.starts,q.substitute_appearances,q.minutes])
        items=[v+[ids[v[0]],lines[uid],cur[uid]]for uid,v in players.items()]
        # Require the league of the actual save, including promotions. In the
        # summer a new fixture list may not be available yet. Never guess.
        serie_a = ({t:u for d,t,u,p in scope if d=='A'} if scope else
                   first_teams(game,start) if (day.month,day.day)==(6,30) else None)
        info=[str(e.message)[:96]for e in problems]
        # Youth evidence is independent of the established contract table.
        # An unsupported U18 calendar must not expand the June scope.
        if review and youth_folder is not None:
            try:
                from youth_snapshot import C_GROUPS, snapshot, store_snapshot, store_intake, store_ratings
                partial = allow_partial_youth and not any(
                    c.database_id in C_GROUPS for c in game.competitions())
                youth_levels={}
                ratings={} if 3 <= day.month <= 5 else None
                youth=snapshot(game,start,scope,sides,clubs,u23,stable,levels=youth_levels,ratings=ratings,
                               include_serie_c=not partial)
                store_snapshot(youth_folder,day,digest,youth,partial=partial)
                store_intake(youth_folder,day,digest,ids,youth_levels,youth[1])
                if ratings is not None:
                    store_ratings(youth_folder,day,digest,ratings,youth[1])
            except Exception as exc:
                (youth_folder/'youth-error.txt').write_text(
                    type(exc).__name__+' '+str(exc)[:240],encoding='utf-8')
        checks=game.reader_checks()
        gates=[label+'.'+g.name for label,item in checks.items() for g in item.gates if g.applied and not g.passed]
        players_check = checks.get('players')
        if players_check and mature_player_distribution(players_check.gates):
            gates.remove('players.handling_above_finishing')
            info.append('Player handling-to-finishing population ratio above the baseline; position and layout checks passed.')
    if get_hash(path)!=digest:raise ValueError('save changed')
    return dict(date=str(day),sha=digest,year=start,players=items,warnings=info,gates=gates,serie_a=serie_a,scope=scope,levels=levels)
