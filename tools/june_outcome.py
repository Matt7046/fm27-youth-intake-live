"""Verify the contract result separately, on a later save of the same pilot."""
from pathlib import Path
import datetime as dt
import json
import sys


def classify(before, after):
    if (after is None or before['uid'] != after['uid'] or not before['birth']
            or before['birth'] != after['birth'] or before['gk'] != 1 or after['gk'] != 1):
        return "unverified"
    if before['club'] is None or not before['end'] or not before['contract']:
        return "unverified"
    if before == after:
        return "still_under_contract"
    if (not after['contract'] and after['club'] is None and after['team'] is None
            and not after['loan'] and after['employer'] is None):
        return "free_agent"
    return "changed_requires_review"


def inspect(save, uid, date):
    import fmsave
    from season_reader import get_hash
    digest = get_hash(save)
    with fmsave.open(save) as game:
        if game.info.game != 'FM27' or game.info.build != '27.2.1+2536568':
            raise ValueError("Unexpected game build")
        if not date <= game.info.game_date <= dt.date(date.year,8,10):
            raise ValueError("Check between June 30 and August 10 of the same year")
        matches = [p for p in game.players() if p.unique_id == uid]
        if len(matches) != 1:
            raise ValueError("No unique player record")
        p = matches[0]
        clubs = game._context.club_index().club_by_uid
        def stable(key):
            if key is None:
                return None
            return clubs[key].unique_id if key in clubs else -1
        c = p.contract
        row = dict(uid=uid, birth=p.birth_date, gk=p.positions.gk if p.positions else None,
                   club=stable(p.club_uid),team=p.team_id,loan=bool(p.on_loan or p.loan_parent_club_uid),
                   contract=c is not None,employer=stable(c.club_uid) if c else None,
                   start=c.start if c else None,end=c.end if c else None)
        day = game.info.game_date
    if get_hash(save) != digest:
        raise ValueError("File changed during verification")
    return digest,day,row


def main(receipt, original, saved):
    stamp,digest,uid,parent,team = receipt.read_text(encoding="utf-8-sig").strip().split('\t')
    day = dt.datetime.strptime(stamp,"%Y%m%d").date()
    if (day.month,day.day) != (6,30):
        raise ValueError("Invalid trial date")
    h1,d1,before = inspect(original,int(uid),day)
    if (h1.upper() != digest or d1 != day or before['club'] != int(parent)
            or before['team'] != int(team) or before['loan'] or not before['end'] or before['end'] <= day):
        raise ValueError("Before save does not match the trial")
    h2,d2,after = inspect(saved,int(uid),day)
    if h1 == h2:
        raise ValueError("New save required")
    result = classify(before,after)
    delayed = d2 > day + dt.timedelta(days=1)
    print(json.dumps(dict(date=d2,result=result,follow_up=delayed,before=before,after=after,sha=h2),default=str))
    # A later exit could also be a normal transfer window event.
    return 0 if result=="free_agent" and not delayed else 2


if __name__=="__main__":
    sys.exit(main(*map(Path,sys.argv[1:])))
