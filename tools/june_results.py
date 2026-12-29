"""Verify June receipts by player ID and birth date on a later save of this career."""
from pathlib import Path
from collections import Counter, defaultdict
import datetime as dt
import json
from season_reader import get_hash
from june_review import groups as club_groups, review_year, categories, report, OFFICIAL
from league_members import YOUTH


def retained_terms(clubs, agreement, original):
    owner = clubs.get(agreement.club_uid)
    return bool(owner and owner.unique_id == original[4] and agreement.start and agreement.end
                and agreement.start.isoformat() == original[9]
                and agreement.end.isoformat() == original[10])


def original_removed(clubs, contract, original):
    # A detached player can retain a link to their old registration or to
    # another agreement. Check the original terms in every binding record.
    return (contract.kind is None and bool(contract.chain)
            and not retained_terms(clubs, contract, original)
            and not any(entry.has_terms and retained_terms(clubs, entry, original)
                        for entry in contract.chain))


def check(doc, ledger, snapshot, day):
    import fmsave
    lines=[line.split('\t')for line in ledger.read_text(encoding="utf-8-sig").splitlines()]
    stamp,digest,count,protected=lines[0]
    if (stamp!=day.strftime('%Y%m%d') or digest.lower()!=doc['sha'] or doc['date']!=day.isoformat()
            or len(lines)!=int(count)+2 or lines[-1]!=['END',count]):
        raise ValueError('Unfinished or mismatched receipt')
    clubs=club_groups(doc)
    season=review_year(day)-1
    before={p[0]:p for p in doc['players']if p[13]==1}
    from june_batch import confirmed
    totals={r[0]:r for r in confirmed(doc,[],day,require_snapshots=False)[0]}
    groups={}
    by_id={uid:d for d,t,uid,p in doc.get('scope') or []} or categories()
    requested={}
    for uid,person,parent,current,team,end in lines[1:-1]:
        uid,parent,current,team=map(int,(uid,parent,current,team))
        row=before[uid]
        evidence=totals[uid]
        youth=len(evidence)==23 and evidence[16]=='Y'
        keeper=len(evidence)==23 and evidence[16]=='G'
        allowed={t for d,t,u,m in doc.get('scope') or [] if d in YOUTH and m==parent} if youth else set()
        if (uid in requested or row[1:6]!=[team,parent,current,parent,20 if keeper else 1] or row[8] or
            row[10].replace('-','')!=end or row[10]<=doc['date'] or int(protected)==parent or int(protected) in clubs[parent] or
            (not youth and evidence[11:16] != [season,0,0,0,1]) or
            any(q[2]in OFFICIAL and q[0]>=season and any(q[3:6])
                and (q[0]!=season or q[1] not in allowed or q[6]!=parent) for q in row[14]) or
            any(any(q[2:])for q in row[15])):
            raise ValueError(f'Unsafe or ambiguous receipt {uid}')
        # A team can have a custom name, such as Juventus Next Gen.
        groups[uid]=by_id[current]
        requested[uid]=row
    sha=get_hash(snapshot)
    matches=defaultdict(list)
    with fmsave.open(snapshot) as s:
        if s.info.game!='FM27' or s.info.build!='27.2.1+2536568' or not day<s.info.game_date<=day+dt.timedelta(days=370):
            raise ValueError('Unexpected verification date')
        checkday=s.info.game_date
        ci=s._context.club_index().club_by_uid
        for p in s.players():
            if p.unique_id not in requested:continue
            uid=p.unique_id
            c=p.contract
            original=requested[uid]
            if (str(p.birth_date)!=requested[uid][6] or p.positions is None or p.positions.gk!=requested[uid][5]):
                state='uncertain'
            elif c is None and p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid:
                state='free'
            elif (p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid and
                  c and c.end is None and c.kind is None and c.chain and
                  all(not q.has_terms and q.end is None for q in c.chain)):
                state='unattached_old_link'
            elif (p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid and
                  c and c.kind is None and c.chain and all(not q.has_terms and q.end is None for q in c.chain)
                  and getattr(c.end_source,'value',None)=='player_record'):
                state='unattached_player_record_date'
            elif (p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid and
                  c and c.club_uid is None and c.team_id is None and not c.chain and c.wage is None and
                  c.kind is None and c.start and c.start<=day and
                  (c.end is None or getattr(c.end_source,'value',None)=='player_record') and
                  c.start.isoformat()<=requested[uid][9] and not c.clauses and not c.competition_bonuses and not c.award_bonuses):
                state='unattached_player_record_date' if c.end is not None else 'unattached_start_only'
            elif (p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid and
                  c and c.club_uid is None and c.team_id is None and c.wage is None and c.kind is None and
                  c.start is None and c.end is None and c.chain and
                  all(q.has_terms and q.club_uid and q.start and q.start>checkday for q in c.chain)):
                state='unattached_future_record'
            elif (p.team_id is None and p.club_uid is None and not p.on_loan and not p.loan_parent_club_uid and
                  c and original_removed(ci,c,original)):
                state='unattached_original_removed'
            elif c and c.start and c.start>day:
                state='new_contract'
            elif c and (retained_terms(ci,c,original) or any(
                    q.has_terms and retained_terms(ci,q,original) for q in c.chain)):
                state='contract_retained'
            else:state='check_registration'
            matches[uid].append(state)
    if get_hash(snapshot)!=sha:raise ValueError('Snapshot changed')
    states={uid:(matches[uid][0]if len(matches[uid])==1 else 'missing_or_ambiguous')for uid in requested}
    counts=Counter(states.values())
    breakdown=defaultdict(Counter)
    for uid,state in states.items():breakdown[groups[uid]][state]+=1
    return dict(day=str(day),observed=str(checkday),sha=sha,requested=len(requested),counts=counts,groups=breakdown,states=states)

if __name__=='__main__':
    import sys
    doc,ledger,snapshot,out=map(Path,sys.argv[1:])
    data=json.loads(doc.read_text(encoding='utf-8-sig'))
    result=check(data,ledger,snapshot,dt.date.fromisoformat(data['date']))
    out.write_text(json.dumps(result,indent=2),encoding='utf-8')
    print({k:v for k,v in result.items() if k!='states'})
