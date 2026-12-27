"""Local read-only Football Manager season review for the YIL companion."""
import datetime as dt
import json
from pathlib import Path
import sys
import warnings

from june_review import store, review_year
from june_batch import confirmed
from season_reader import extract, get_hash


def review(path, day, out, digest, *, youth=False, spring=False, summer=False):
    if spring:
        if not youth or not dt.date(2026, 8, 1) <= day <= dt.date(2400, 5, 31):
            raise ValueError("Invalid academy calendar date")
        year=None
    else:
        year=review_year(day)
    if (path.is_symlink() or not path.is_file() or path.suffix.lower()!='.fm'
            or not path.name.lower().startswith('yil - ')):
        raise ValueError("Registered local YIL save required")
    if not out.is_dir() or out.is_symlink() or any(out.iterdir()):
        raise ValueError("New empty review folder required")
    if get_hash(path).upper()!=digest:
        raise ValueError("Save changed")
    day_data = extract(path,day,None,review=True,youth_folder=out if youth else None,allow_partial_youth=summer)
    if day_data['sha'].upper()!=digest:
        raise ValueError("Different source")
    # Use completed season history for one year. Sparse current stats alone
    # cannot authorize a termination. Prior snapshots are additional audit data.
    doc = json.loads(json.dumps(day_data,default=str))
    if spring:
        # A calendar can be read in the very first season. It can never
        # produce an eligibility decision for the June contract process.
        if (out/'youth-error.txt').exists() or not (out/'intake.sha').is_file():
            raise ValueError("Unavailable spring roster")
        rows,counts = [],{}
    else:
        rows,counts = confirmed(doc,[],day,require_snapshots=False)
    if len(rows)>4000:
        raise ValueError("Unexpected number of records")
    table = store(rows,out,day,digest)
    teams=out/'teams.tsv'
    teams.write_bytes(''.join(f'{d}\t{t}\t{c}\t{p}\n' for d,t,c,p in doc['scope']).encode('ascii'))
    (out/'stats.json').write_text(json.dumps(dict(date=str(day),window=year,build='27.2.1+2536568',
        active=len(doc['players']),qualified=len(rows),breakdown=counts,advisories=doc['gates'],
        serie_a=doc['serie_a'],source=digest),indent=2),encoding='utf-8')
    (out/'complete').write_text((get_hash(table)+get_hash(teams)).upper(),encoding='ascii')


if __name__=='__main__':
    if len(sys.argv)==3 and sys.argv[1]=="--database-calendar":
        try:
            from database_calendar import intake_calendar
            print(intake_calendar(Path(sys.argv[2])), flush=True)
        except (ValueError, OSError, RuntimeError) as exc:
            print(type(exc).__name__, str(exc)[:240], file=sys.stderr)
            sys.exit(1)
        sys.exit(0)
    options = ('--youth', '--spring', '--summer')
    if len(sys.argv)!=5 and not (len(sys.argv)==6 and sys.argv[5] in options):sys.exit(2)
    try:
        review(Path(sys.argv[1]),dt.date.fromisoformat(sys.argv[2]),Path(sys.argv[3]),sys.argv[4],
               youth=len(sys.argv)==6,spring=sys.argv[-1] in ('--spring','--summer'),summer=sys.argv[-1]=='--summer')
    except Exception as exc:
        print(type(exc).__name__,str(exc)[:240],file=sys.stderr)
        sys.exit(1)
