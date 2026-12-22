import datetime as dt
from pathlib import Path
import sys
import unittest
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from june_batch import confirmed
from squad_rules import LIMITS

class Senior(unittest.TestCase):
    def passes(self, division='A', level=(85,99), count=4, positives=None, edits=None, goalie=False):
        day=dt.date(2032,9,5)
        parent=6000
        scope=[[division,1,parent,parent],['P1',2,6001,parent],['U18',3,6002,parent],['C',4,6003,parent]]
        history=[[2031,2,'cup',0,1,0,parent]] if not goalie else [[2031,1,'league',0,0,0,parent]]
        p=[99,1,parent,parent,parent,20 if goalie else 1,'2012-12-31','2030-01-01',False,
           '2032-07-14','2035-06-30',100,'test',1,history+(positives or []),[]]
        for k,v in (edits or {}).items():p[k]=v
        roster=[p]
        levels={'99':level}
        for i in range(110):
            other=p.copy()
            other[0]=1000+i
            other[5]=20 if i<count-1 else 1
            other[14]=[[2031,1,'league',5,0,300,parent]]
            levels[str(other[0])]=(127,140)
            roster.append(other)
        doc=dict(date=str(day),serie_a={i:i+99 for i in range(1,21)},scope=scope,players=roster,gates=[],levels=levels)
        return bool(confirmed(doc,[],day,require_snapshots=False)[0])

    def test_strict_limits(self):
        for d,(a,b,c,e) in LIMITS.items():
            for g,x,y in [(False,a,b),(True,c,e)]:
                self.assertTrue(self.passes(d,(x-1,y-1),goalie=g))
                for bad in ((x,y-1),(x-1,y),(x-1,0),(None,1),(-1,5)):
                    self.assertFalse(self.passes(d,bad,goalie=g))
    def test_senior_veto(self):
        for team in (1,4,8):
            for kind in ('cup','league','continental'):
                self.assertFalse(self.passes(positives=[[2031,team,kind,0,1,0,6000]]))
        self.assertTrue(self.passes(positives=[[2031,3,'league',4,0,360,6000]]))
        self.assertFalse(self.passes(positives=[[2031,2,'league',4,0,360,6100]]))
        self.assertFalse(self.passes(positives=[[2032,1,'league',0,1,0,6000]]))
        self.assertTrue(self.passes(positives=[[2031,1,'non_competitive',1,0,50,6000]]))
    def test_guardrails(self):
        for g in (False,True):
            for edits in ({6:'2013-01-01'},{7:'2032-01-01'},{8:True},{15:[[4,'cup',0,1,0]]},{13:2},
                          {1:2,3:6001},{1:4,3:6003},{14:[]}):
                self.assertFalse(self.passes(edits=edits,goalie=g))
        self.assertFalse(self.passes(goalie=True,count=3))
        self.assertTrue(self.passes(goalie=True,count=4))
        self.assertFalse(self.passes(goalie=True,positives=[[2031,2,'cup',0,1,0,6000]]))

if __name__=='__main__':unittest.main()
