"""Local read-only Football Manager season review for the YIL companion."""
import datetime as dt
import json
from pathlib import Path
import sys
import warnings

from june_review import store, review_year
from june_batch import confirmed
from season_reader import extract, get_hash


def review(path, day, out, digest):
    year=review_year(day)
    if (path.is_symlink() or not path.is_file() or path.suffix.lower()!='.fm'
            or not path.name.lower().startswith('yil - ')):
        raise ValueError("Registered local YIL save required")
    if not out.is_dir() or out.is_symlink() or any(out.iterdir()):
        raise ValueError("New empty review folder required")
    if get_hash(path).upper()!=digest:
        raise ValueError("Save changed")
    day_data = extract(path,day,None,review=True)
    if day_data['sha'].upper()!=digest:
        raise ValueError("Different source")
    # Use completed season history for one year. Sparse current stats alone
    # cannot authorize a termination. Prior snapshots are additional audit data.
    doc = json.loads(json.dumps(day_data,default=str))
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
    if len(sys.argv)!=5:sys.exit(2)
    try:
        review(Path(sys.argv[1]),dt.date.fromisoformat(sys.argv[2]),Path(sys.argv[3]),sys.argv[4])
    except Exception as exc:
        print(type(exc).__name__,str(exc)[:240],file=sys.stderr)
        sys.exit(1)
