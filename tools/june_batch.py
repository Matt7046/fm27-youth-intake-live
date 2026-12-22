"""Validate one completed club season and optional independent audit snapshots."""
import datetime as dt
from collections import Counter
from squad_rules import SeniorRules
from june_review import groups, report, OFFICIAL, review_year


def confirmed(doc, snapshots, day, *, require_snapshots=True):
    if (require_snapshots and not snapshots) or doc['date'] != day.isoformat():
        raise ValueError('Missing independent snapshots or wrong day')
    window=review_year(day)
    years = {window-1}
    witnesses = []
    clubs=groups(doc)
    rules=SeniorRules(doc,day)
    for data in snapshots:
        observed = dt.date.fromisoformat(data['date'])
        year = observed.year-int(observed.month<7)
        if observed >= day or year not in years or data['sha']==doc['sha']:
            raise ValueError('Outside the reviewed season')
        if set(data['gates'])-{'clubs.status_normal','clubs.status_confirmation','clubs.reputation_found','clubs.reputation_median'}:
            raise ValueError('Unverified statistics')
        witnesses.append((year,{p[0]:p for p in data['players'] if p[13]==1}))
    if require_snapshots and {year for year,players in witnesses} != years:
        raise ValueError('Independent season required')
    batch=[]
    counts=Counter()
    unique={p[0]:p for p in doc['players'] if p[13]==1}
    for row in report(doc,day,clubs):
        uid,parent,current,team,birth,start,end,gk,loan,owner,mult=row[:11]
        if (min(uid,parent,current,team)<=0 or gk not in (1,20) or loan or owner!=parent or mult!=1
                or '-' in (birth,start,end) or not birth<start<=day.strftime('%Y%m%d')<end):
            continue
        p=unique[uid]
        reason, extra=rules.classify(p,row)
        if not reason:
            continue
        if {s[0] for s in p[14] if s[1] and s[2] in OFFICIAL and s[6] and s[0] in years}!=years:
            counts['missing final record']+=1
            continue
        # Without a second set of saves, require an explicit record in a
        # team of this parent during the reviewed season. Positive stats elsewhere always veto.
        if not require_snapshots and {s[0] for s in p[14] if s[1] and s[2] in OFFICIAL
                                      and s[6]==parent and s[0] in years}!=years:
            counts['unconfirmed club history']+=1
            continue
        found=set()
        issue=None
        for year, players in witnesses:
            other=players.get(uid)
            if other is None:
                continue
            if other[6]!=p[6] or other[5]!=gk:
                issue='identity or position'
                break
            allowed=rules.youth[parent] if reason=='youth_only' else set()
            if any(q[0] not in allowed and any(q[2:]) for q in other[15]) or any(
                    q[0] in years and q[2] in OFFICIAL and any(q[3:6])
                    and (q[1] not in allowed or q[6]!=parent) for q in other[14]):
                issue='appearance'
                break
            found.add(year)
        if issue or (require_snapshots and found!=years):
            counts[issue or 'missing snapshot']+=1
            continue
        batch.append(row+extra)
        counts[reason]+=1
        counts['first team' if parent==current else 'academy']+=1
    if len(batch)!=len(set(row[0] for row in batch)):
        raise ValueError("Duplicate player")
    return batch,dict(counts)
