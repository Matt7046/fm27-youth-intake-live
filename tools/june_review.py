"""Review the Italian club season ending in the June window. Collect counts only, never modify a save."""
import argparse, datetime as dt, json, re, sys
from pathlib import Path
from collections import Counter
OFFICIAL={'league','cup','continental'}
IGNORED={'non_competitive','international'}
def club_source():
    base=Path(sys._MEIPASS) if getattr(sys,'frozen',False) else Path(__file__).resolve().parents[1]
    return (base/'Graduation.cs').read_text(encoding="utf-8-sig")
def categories():
    text=club_source()
    return {int(uid):k for entry in re.findall(r'new\("[^"]+",(\d+),(\d+),(\d+),(\d+)\)',text)
            for k,uid in zip(('A','U18','U20','U23'),entry) if int(uid)>0}
def academies():
    text=club_source()
    clubs={int(u):{int(x) for x in (u,v,w,z) if int(x)>0} for u,v,w,z in
           re.findall(r'new\("[^"]+",(\d+),(\d+),(\d+),(\d+)\)',text)}
    if len(clubs)!=37 or sum(map(len,clubs.values()))!=115:raise ValueError('Incorrect YIL map')
    return clubs
def groups(doc):
    if not doc.get('scope'):
        return academies()  # Earlier offline test exports.
    clubs={}
    for division,tid,uid,parent in doc['scope']:
        clubs.setdefault(parent,set()).add(uid)
    return clubs

def review_year(day):
    # The window stays open through May, even after the calendar year changes.
    year=day.year-int(day.month<6)
    if not 2027<=year<=2400:
        raise ValueError('Outside the review window')
    return year

def evidence(rows,year):
    """Sum starts and sub appearances, even on a different team or at another club."""
    valid=False
    starts=subs=minutes=0
    for y,team,kind,a,b,m,owner in rows:
        if y!=year or kind in IGNORED:continue
        if kind not in OFFICIAL or any(type(n)!=int or n<0 for n in (a,b,m)):
            return (year,0,0,0,0)
        valid |= bool(team and owner)
        starts+=a
        subs+=b
        minutes+=m
    return (year,starts,subs,minutes,int(valid))
def stamp(d):return str(d).replace('-','') if d else '-'
def report(doc,day,clubs,*,archived=False):
    year=review_year(day)
    if not archived and doc.get('date')!=day.isoformat():raise ValueError('Not the trial date')
    if archived and (doc['year']!=day.year or not doc['date'].startswith(str(day.year)+'-08-')):raise ValueError('Not an archived August review')
    last=year-1
    players=[p for p in doc['players']if p[4] in clubs and p[3]in clubs[p[4]]]
    if set(doc['gates'])-{'clubs.status_normal','clubs.status_confirmation','clubs.reputation_found','clubs.reputation_median'}:
        raise ValueError(doc['gates'])
    serie_a={int(k):v for k,v in (doc.get('serie_a') or {}).items()}
    if len(serie_a)!=20 or len(set(serie_a.values()))!=20:
        raise ValueError('Missing Serie A calendar')
    # Neither a missing row nor silence in the current team is a zero season.
    new=Counter(); recent=Counter()
    for p in players:
        for y,team,kind,a,b,m,owner in p[14]:
            if kind=='league' and a+b>0 and team:
                if y==last:new[team]+=1
        if not archived:
            for t,k,a,b,m in p[15]:
                if k=='league' and a+b>0:recent[t]+=1
    if max(sum(new.values()),sum(recent.values()))<100:
        raise ValueError('Insufficient calendar coverage')
    enrolled={tid:(uid,parent) for div,tid,uid,parent in doc.get('scope') or []}
    out=[]
    for p in players:
        uid,tid,owner,org,par,gk,birth,joined,loan,start,end,idx,club,mult,stats,current=p
        if not uid or not tid or not par or not org:continue
        if enrolled:
            if enrolled.get(tid)!=(org,par):continue
        elif org==par and serie_a.get(tid)!=org:continue
        # The March intake has not yet had a full season. Use club tenure,
        # not renewal date. Earlier history can prove tenure if FM omits it.
        start_cutoff=f'{last}-08-31'
        if joined and joined>start_cutoff:continue
        if not joined and (not start or start>start_cutoff) and not any(
                y<last and k in OFFICIAL and team and previous==par
                for y,team,k,a,b,m,previous in stats):
            continue
        # A move between age groups does not change the parent club. A renewal
        # only changes contract dates. Reject a transfer or a competitive return.
        if day>dt.date(year,6,1):
            if any(y>=year and kind not in IGNORED and
                   (kind not in OFFICIAL or (owner and owner!=par) or any(type(v)!=int or v!=0 for v in (a,b,m)))
                   for y,team,kind,a,b,m,owner in stats):continue
            if day.month!=6 and (not joined and not any(
                   y==last and org_id==par and kind in OFFICIAL for y,team,kind,a,b,m,org_id in stats)):
                continue
        # A malformed source cannot be replaced with a zero from the other table.
        if any(kind not in OFFICIAL or any(type(n)!=int or n<0 for n in (a,b,m))
               for y,team,kind,a,b,m,owner in stats if y==last and kind not in IGNORED):
            continue
        if not archived and any(kind not in OFFICIAL or any(type(n)!=int or n<0 for n in (a,b,m))
                                for team,kind,a,b,m in current):
            continue
        # Include every club spell. National teams, friendlies, overall totals and
        # calendar-year totals must not add extra appearances or mask a season.
        newer=evidence(stats,last)
        if not archived:
            now=evidence([(last,*row,par if row[0]==tid else 0)for row in current],last)
            if any(now[1:4]):newer=now
            elif not any(newer[1:4]) and not newer[4]:
                if now[4]:newer=now
        if not (new[tid] or recent[tid] or any(new[q[1]] or recent[q[1]] for q in stats if q[0]==last and q[2]in OFFICIAL)):
            newer=(*newer[:4],0)
        out.append([uid,par,org,tid,stamp(birth),stamp(start),stamp(end),gk or 0,int(loan),owner or 0,mult,*newer])
    return out
def store(rows,folder,day,sha):
    folder.mkdir(exist_ok=True,parents=True)
    file=folder/(stamp(day)+'.tsv')
    payload='YIL16S\t'+stamp(day)+'\t'+sha.upper()+'\n'
    payload+=''.join('\t'.join(map(str,row))+'\n' for row in rows)
    payload+='END\t'+str(len(rows))+'\n'
    temp=file.with_suffix('.tsv.tmp')
    temp.write_bytes(payload.encode('ascii'))
    temp.replace(file)
    return file
def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('save',type=Path)
    parser.add_argument('day',type=dt.date.fromisoformat)
    parser.add_argument('out',type=Path)
    args=parser.parse_args()
    if not args.save.name.lower().startswith('yil - ') or args.save.suffix.lower()!='.fm' or args.save.is_symlink():raise ValueError('Local YIL copy only')
    review_year(args.day)
    from season_reader import extract
    clubs=academies()
    doc=extract(args.save,args.day,set.union(*clubs.values()),review=True)
    args.out.mkdir(exist_ok=True,parents=True)
    path=args.out/(stamp(args.day)+'.json')
    path.write_text(json.dumps(doc,default=str),encoding='utf-8')
    data=json.loads(path.read_text(encoding='utf-8'))
    rows=report(data,args.day,groups(data))
    print(store(rows,args.out,args.day,doc['sha']),len(rows),'evidence rows')
if __name__=='__main__':main()
