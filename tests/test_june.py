from pathlib import Path
import unittest,sys,datetime as dt
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'tools'))
from june_review import academies,evidence,report
from june_batch import confirmed
from league_members import first_teams
from june_outcome import classify
from season_reader import mature_player_distribution
from types import SimpleNamespace
DAY=dt.date(2032,6,30)
class SeasonTests(unittest.TestCase):
    def test_long_career_goalkeeper_attribute_distribution(self):
        share=SimpleNamespace(name='handling_above_finishing',applied=True,passed=False,
                              observed=0.3042,maximum=0.30)
        layout=SimpleNamespace(name='outfield_goalkeeper_block_low',applied=True,passed=True)
        positions=SimpleNamespace(name='with_natural_position',applied=True,passed=True)
        self.assertTrue(mature_player_distribution([share,layout,positions]))
        self.assertFalse(mature_player_distribution([share,layout]))
        layout.passed=False
        self.assertFalse(mature_player_distribution([share,layout,positions]))
        layout.passed=True
        positions.applied=False
        self.assertFalse(mature_player_distribution([share,layout,positions]))
        positions.applied=True
        share.observed=0.09
        self.assertFalse(mature_player_distribution([share,layout,positions]))

    def test_release_reader(self):
        parent=next(iter(academies()))
        a=[2030,4,'league',0,0,0,parent]
        b=[2031,4,'league',0,0,0,parent]
        base=[100,4,parent,parent,parent,1,'2011-06-30',None,False,'2029-01-01','2033-06-30',91,'Club',1,[a,b],[]]
        fixtures=[base[:14]+[[[year,4,'league',1,0,90,parent]for year in (2030,2031)],[]] for i in range(100)]
        for i,p in enumerate(fixtures):p[0]=1000+i
        def passes(changes):
            player=base.copy()
            for idx,value in changes.items():player[idx]=value
            data=dict(players=[player]+fixtures,date=str(DAY),gates=[],sha='hash',
                      serie_a={t:(parent if t==4 else t)for t in range(1,21)})
            return bool(confirmed(data,[],DAY,require_snapshots=False)[0])
        self.assertTrue(passes({}))
        self.assertTrue(passes({14:[a,b,[2031,5,'non_competitive',10,0,900,parent]]}))
        self.assertTrue(passes({14:[b]}))
        self.assertTrue(passes({14:[a,b,[2030,7,'cup',0,1,0,8900]]}))
        for edits in [{5:20},{5:None},{8:True},{10:str(DAY)},{13:2},{14:[a]},
                      {15:[[2,'continental',0,1,0]]},{14:[a,b,[2031,7,'cup',0,1,0,8900]]},
                      {14:[a,b[:6]+[8900]]},{14:[a,b,[2031,7,'league',10,0,900,parent]]}]:
            self.assertFalse(passes(edits),edits)
        with self.assertRaises(ValueError):
            confirmed(dict(date=str(DAY)),[],DAY)
    def test_move_team(self):
        for a,b in [(18,20),(20,18),(20,23),(23,1),(1,20)]:
            for k in ('league','cup','continental'):
                total=evidence([[2031,a,k,9,1,710,1135],[2031,b,'league',0,0,0,1135]],2031)
                self.assertEqual(total,(2031,9,1,710,1))
    def test_substitute_zero_minutes(self):
        self.assertEqual(evidence([[2031,1,'cup',0,1,0,1100]],2031),(2031,0,1,0,1))
    def test_friendlies_and_national_team(self):
        self.assertEqual(evidence([[2031,1,'non_competitive',3,4,270,1100],
            [2031,2,'international',5,0,450,1100],[2031,3,'league',0,0,0,1100]],2031),(2031,0,0,0,1))
    def test_old_loan_spell_counts(self):
        self.assertEqual(evidence([[2031,47,'league',1,0,90,1100],[2031,31,'league',0,0,0,1135]],2031)[1],1)
    def test_missing_is_unknown(self):
        for rows in [[],[[2030,11,'league',0,0,0,1100]],[[2031,None,'league',0,0,0,0]],
            [[2031,11,'league',-1,0,0,1100]],[[2031,11,'non_competitive',4,0,315,1100]]]:
            self.assertEqual(evidence(rows,2031)[4],0)
    def test_current_or_archive(self):
        # The same calendar year may already have rolled over in just one division.
        basis=[100,4,1135,1135,1135,1,'2011-06-30',None,False,'2029-01-01','2033-06-30',91,'Club',1,
            [[2030,4,'league',0,0,0,1135]],[]]
        typical=basis[:14]+[[[2030,4,'league',8,1,710,1135]], [[4,'league',4,1,250]]]
        def compute(archive,current):
            target=basis[:14]+[basis[14]+archive,current]
            data=dict(players=[target]+[typical]*104, date=str(DAY),gates=[],
                      serie_a={t:(1135 if t==4 else t) for t in range(1,21)})
            return report(data,DAY,academies())[0][-5:]
        self.assertEqual(compute([],[]),[2031,0,0,0,0])
        self.assertEqual(compute([[2031,4,'league',0,0,0,1135]],[]),[2031,0,0,0,1])
        for kind in ('league','cup','continental'):
            self.assertEqual(compute([],[[57,kind,0,1,0]])[2],1)
            self.assertEqual(compute([[2031,8,kind,10,0,800,1126]],[])[1],10)
            self.assertEqual(compute([[2031,8,kind,0,0,0,1126]],[[57,kind,1,0,20]])[1],1)
        basis[7]='2029-01-01'
        basis[9]='2032-04-04'
        self.assertEqual(compute([],[])[4],0)
    def test_window_and_renewals(self):
        parent=next(iter(academies()))
        a=[2030,4,'league',0,0,0,parent]
        b=[2031,4,'league',0,0,0,parent]
        base=[100,4,parent,parent,parent,1,'2011-06-30','2026-01-01',False,'2031-01-01','2034-06-30',91,'Club',1,[a,b],[]]
        context=[base[:14]+[[[year,4,'league',10,1,710,parent]for year in (2030,2031)],[]] for i in range(100)]
        for i,p in enumerate(context):p[0]=1000+i
        def passes(day,edits):
            player=base.copy()
            for idx,value in edits.items():player[idx]=value
            data=dict(players=[player]+context,date=str(day),gates=[],sha='hash',
                      serie_a={t:(parent if t==4 else t) for t in range(1,21)})
            return bool(confirmed(data,[],day,require_snapshots=False)[0])
        fall=dt.date(2032,11,30)
        self.assertTrue(passes(dt.date(2032,6,1),{}))
        self.assertTrue(passes(fall,{9:'2032-11-05'}))
        self.assertTrue(passes(dt.date(2033,5,31),{9:'2032-11-05'}))
        self.assertTrue(passes(fall,{14:[a,b,[2032,7,'non_competitive',10,0,900,parent]]}))
        for edit in ({7:'2032-06-15'}, {5:20}, {8:True}, {14:[a]},
                     {14:[a,b,[2032,5,'league',0,1,0,parent]]}, {14:[a,b,[2032,9,'league',0,0,0,1122]]},
                     {15:[[7,'cup',0,1,0]]},{15:[[4,'continental',2,1,200]]}):
            self.assertFalse(passes(fall,edit),edit)
        self.assertFalse(passes(dt.date(2032,6,1),{14:[a]}))
    def test_missing_data_or_outside_window(self):
        for day in (dt.date(2032,7,1),dt.date(2032,6,29),dt.date(2027,6,30)):
            with self.assertRaises(ValueError):report({},day,{})
    def test_calendar_first_teams(self):
        ns=SimpleNamespace
        teams={i:ns(uid=i,unique_id=i+100,teams=[ns(team_id=i,slot=0,club_uid=i)]) for i in range(1,21)}
        games=[ns(competition_id=10,season_start_year=2031,date=DAY,stage_id=0,
                  home_team_id=i,away_team_id=j)for i in teams for j in teams if i!=j]
        game=ns(competitions=lambda:[ns(id=10,database_id=32)],fixtures=lambda:games,
                _context=ns(club_index=lambda:ns(club_by_uid=teams)))
        self.assertEqual(first_teams(game,2031),{i:i+100 for i in teams})
        with self.assertRaises(ValueError):first_teams(game,2030)
        teams[1].teams[0].slot=1
        with self.assertRaises(ValueError):first_teams(game,2031)
        games.pop()
        with self.assertRaises(ValueError):first_teams(game,2031)
    def test_calendar_changes_with_saved_season(self):
        from league_members import calendar, DIVISIONS
        ns=SimpleNamespace
        self.assertEqual(sum(n for name,n in DIVISIONS.values() if name=='D'),162)
        self.assertEqual(sum(n for name,n in DIVISIONS.values()),354)
        games=[ns(competition_id=10,season_start_year=year,date=DAY,stage_id=0,
                  home_team_id=i,away_team_id=j)
               for year,teams in [(2026,[1,2,3]),(2027,[1,3,4])] for i in teams for j in teams if i!=j]
        game=ns(competitions=lambda:[ns(id=10,database_id=1400400)],fixtures=lambda:games)
        self.assertEqual(calendar(game,2026,{1400400:('D',3)}),{1:'D',2:'D',3:'D'})
        self.assertEqual(calendar(game,2027,{1400400:('D',3)}),{1:'D',3:'D',4:'D'})
        games.pop()
        with self.assertRaises(ValueError): calendar(game,2027,{1400400:('D',3)})

    def test_allievi_calendar_order(self):
        from league_members import calendar, DIVISIONS
        ns=SimpleNamespace
        codes={k:v for k,v in DIVISIONS.items() if v[0]=='U18'}
        games=[]
        game=ns(competitions=lambda:[ns(id=k,database_id=k) for k in codes],fixtures=lambda:games)
        def arrange(sizes):
            games.clear()
            for idx,(code,n) in enumerate(zip(codes,sizes)):
                for i in range(n):
                    for j in range(n):
                        if i!=j:
                            games.append(ns(competition_id=code,season_start_year=2026,date=DAY,stage_id=0,
                                            home_team_id=idx*20+i,away_team_id=idx*20+j))
        for sizes in [(13,13,14),(14,13,13),(13,14,13)]:
            arrange(sizes)
            self.assertEqual(len(calendar(game,2026,codes)),40)
        for sizes in [(14,14,13),(13,13,13),(12,14,14)]:
            arrange(sizes)
            with self.assertRaises(ValueError): calendar(game,2026,codes)
        arrange((14,13,13))
        games.pop()
        with self.assertRaises(ValueError): calendar(game,2026,codes)
        arrange((14,13,13))
        games[-1].home_team_id=games[0].home_team_id
        with self.assertRaises(ValueError): calendar(game,2026,codes)

    def test_promoted_reserves_and_copied_u18(self):
        from league_members import AB_ORIGINAL, AB_COPIES, DIVISIONS, calendar, current_scope
        ns=SimpleNamespace
        fixtures=[]
        clubs={}
        codes=dict(DIVISIONS)
        codes.update({cid:('U18',13) for cid in AB_COPIES})
        game=ns(competitions=lambda:[ns(id=k,database_id=k) for k in codes],
                fixtures=lambda:fixtures,
                _context=ns(club_index=lambda:ns(club_by_uid=clubs)))
        def arrange(n, active):
            clubs.clear()
            fixtures.clear()
            tid=0
            reserves={}
            for code,(division,size) in codes.items():
                if division=='U18':
                    if code not in active:continue
                    size=(40-n+active.index(code))//3
                first=tid+1
                for j in range(size):
                    tid+=1
                    owner=None
                    if division=='B' and j>=20-n:
                        owner=j+1
                        reserves[tid]=owner
                    if division=='U18':owner=tid-314
                    if division in ('P1','P2'):owner=tid-262
                    team=ns(team_id=tid,slot=0,club_uid=tid,team_type=ns(raw=0))
                    clubs[tid]=ns(uid=tid,unique_id=tid,parent_club_uid=owner,teams=[team])
                ids=range(first,tid+1)
                fixtures.extend(ns(competition_id=code,season_start_year=2029,date=DAY,stage_id=0,
                                   home_team_id=i,away_team_id=j) for i in ids for j in ids if i!=j)
            return reserves
        for active in (AB_ORIGINAL,AB_COPIES):
            for n in range(5):
                reserves=arrange(n,active)
                self.assertEqual(len(current_scope(game,2029,reserves)),354-n)
                if n:
                    with self.assertRaises(ValueError):current_scope(game,2029,{})
                clubs[315].parent_club_uid=41
                with self.assertRaises(ValueError):current_scope(game,2029,reserves)
                fixtures.pop()
                with self.assertRaises(ValueError):calendar(game,2029)
        arrange(1,AB_COPIES)
        fixtures[-1].competition_id=AB_ORIGINAL[0]
        with self.assertRaises(ValueError):calendar(game,2029)

    def test_only_the_saved_team_is_targeted(self):
        # The parent can be outside the original July list, or have internal reserves.
        day=dt.date(2027,9,10)
        league=7788
        target=[100,401,league,league,league,1,'2004-01-03','2026-07-01',False,
                '2027-09-04','2029-06-30',154,'Club',1,[[2026,401,'league',0,0,0,league]],[]]
        typical=target[:14]+[[[2026,401,'league',10,1,710,league]],[]]
        def ok(division='D',**edit):
            p=target.copy()
            for field,value in edit.items():p[int(field[1:])]=value
            data=dict(players=[p]+[typical]*103,date=str(day),gates=[],scope=[[division,401,league,league]],
                      serie_a={i:i+100 for i in range(1,21)})
            return bool(confirmed(data,[],day,require_snapshots=False)[0])
        for division in 'ABCD':
            self.assertTrue(ok(division))
        self.assertFalse(ok(f1=402))
        self.assertFalse(ok(f7='2027-03-26'))
        self.assertFalse(ok(f7='2027-07-01'))
        self.assertFalse(ok(f7=None))
        self.assertTrue(ok(f7=None,f14=target[14]+[[2025,401,'league',3,4,270,league]]))
        self.assertFalse(ok(f14=target[14]+[[2026,890,'cup',0,1,0,521]]))
        self.assertFalse(ok(f15=[[810,'continental',0,1,0]]))
        self.assertTrue(ok(f14=target[14]+[[2026,890,'non_competitive',4,0,321,521]]))
    def test_result_must_be_observed(self):
        before=dict(uid=1,birth='2001-07-12',club=1135,team=77,loan=False,contract=True,
                    end='2034-06-30',employer=1135,gk=1)
        free=dict(before,club=None,team=None,employer=None,contract=False,end=None)
        self.assertEqual(classify(before,free),'free_agent')
        self.assertEqual(classify(before,None),'unverified')
        self.assertEqual(classify(before,dict(free,uid=2)),'unverified')
        self.assertEqual(classify(before,before),'still_under_contract')
        for field in ('club','team','employer','contract'):
            self.assertNotEqual(classify(before,dict(free,**{field:before[field]})),'free_agent')
if __name__=='__main__':unittest.main()
