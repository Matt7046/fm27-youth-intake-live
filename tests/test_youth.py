from pathlib import Path
import datetime as dt
import sys
import unittest
from types import SimpleNamespace as NS
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
from league_members import calendar
from youth_snapshot import ACADEMY, families, snapshot, store_intake, store_ratings


class YouthMembership(unittest.TestCase):
    def setUp(self):
        self.clubs = {}
        self.sides = {}
        for uid, age in [(ACADEMY, 22), (12, 18), (13, 20)]:
            team = NS(team_id=uid, max_age=age, slot=0, team_type=NS(raw=0))
            c = NS(uid=uid, unique_id=uid, teams=[team], parent_club_uid=ACADEMY if age != 22 else 0)
            self.clubs[uid] = c
            self.sides[uid] = (c, team)
            if age != 22:
                self.clubs[ACADEMY].teams.append(team)

    def test_intake_history_keeps_global_ids_and_does_not_invent_pa(self):
        import hashlib
        from tempfile import TemporaryDirectory
        with TemporaryDirectory() as temp:
            path = Path(temp)
            store_intake(path, dt.date(2031, 3, 23), 'a'*64, {0: 2, 1: 1, 2: 1, 77: 1, 99: 2},
                         {1: (27, 67), 2: (30, 0)}, [[0, 0, 1], [0, 0, 2], [0, 0, 0]])
            data = (path/'intake.tsv').read_bytes()
            lines = data.decode('ascii').splitlines()
            self.assertEqual(lines[1:], ['1\t2\t77\t99', '1\t27\t67', '2\t30\t0', 'END\t4\t2'])
            self.assertEqual((path/'intake.sha').read_text(), hashlib.sha256(data).hexdigest().upper())

    def test_ratings_keep_only_known_squad_members(self):
        import hashlib
        from tempfile import TemporaryDirectory
        with TemporaryDirectory() as temp:
            path = Path(temp)
            role, skills = bytes(range(1, 16)), bytes(range(1, 53))
            store_ratings(path, dt.date(2031, 3, 22), 'a'*64, {1: (role, skills), 77: (role, skills)},
                          [[0, 0, 1], [0, 0, 0], [0, 0, 2]])
            data = (path/'ratings.tsv').read_bytes()
            self.assertEqual(data.decode('ascii').splitlines(), [
                'YIR96-R\t20310322\t' + 'A'*64, f'1\t{role.hex()}\t{skills.hex()}', 'END\t1'])
            self.assertEqual((path/'ratings.sha').read_text(), hashlib.sha256(data).hexdigest().upper())

    def test_ratings_reject_bad_length_before_export(self):
        from tempfile import TemporaryDirectory
        with TemporaryDirectory() as temp:
            path = Path(temp)
            for pos, skills in [(14, 52), (15, 51), (16, 52), (15, 53)]:
                with self.assertRaises(ValueError):
                    store_ratings(path, dt.date(2031, 3, 22), 'a'*64, {1: (bytes(pos), bytes(skills))}, [[0, 0, 1]])
            self.assertEqual(list(path.iterdir()), [])

    def test_calendar_requires_both_legs_and_no_shared_members(self):
        games = [NS(competition_id=55, season_start_year=2031, date=True, stage_id=1,
                    home_team_id=i, away_team_id=j) for i in range(14) for j in range(14) if i != j]
        game = NS(competitions=lambda: [NS(id=55, database_id=5)], fixtures=lambda: games)
        rule = {5: ("U18C", (14, 15, 16))}
        self.assertEqual(len(calendar(game, 2031, rule)), 14)
        games.pop()
        with self.assertRaises(ValueError):
            calendar(game, 2031, rule)

    @patch('youth_snapshot.calendar', return_value={12: 'U18C'})
    def test_academy_u22_and_inactive_u20(self, _):
        empty = NS(competitions=lambda: [], fixtures=lambda: [])
        result, mapping = families(empty, 2031, [], self.sides, self.clubs, {})
        self.assertEqual(result[0][:5], [ACADEMY, 12, 13, 0, 0])
        self.assertEqual(result[0][-1], 0)
        self.assertEqual(mapping[12], (ACADEMY, 12))
        active = NS(competitions=lambda: [NS(id=55, database_id=43032015)],
                    fixtures=lambda: [NS(competition_id=55, season_start_year=2031, date=True,
                                         home_team_id=ACADEMY, away_team_id=55)])
        self.assertEqual(families(active, 2031, [], self.sides, self.clubs, {})[0][0][-1], 1)
        self.assertEqual(families(active, 2032, [], self.sides, self.clubs, {})[0][0][-1], 0)
        with self.assertRaises(ValueError):
            families(empty, 2031, [['C', 9, 555, 555]], self.sides, self.clubs, {})
        self.clubs[13].parent_club_uid = 10
        with self.assertRaises(ValueError):
            families(empty, 2031, [], self.sides, self.clubs, {})

    @patch('youth_snapshot.calendar', return_value={12: 'U18C'})
    def test_unknown_loan_and_duplicate_cannot_be_moved(self, _):
        def player(uid, loan=False):
            return NS(team_id=12, club_uid=ACADEMY, unique_id=uid, birth_date=dt.date(2010, 2, 1),
                      contract=NS(club_uid=ACADEMY, start=None, end=None, on_loan=False,
                                  loan_parent_club_uid=None),
                      on_loan=loan, loan_parent_club_uid=None, positions=NS(gk=20))
        game = NS(players=lambda: [player(None), player(4), player(4), player(5, True)],
                  competitions=lambda: [], fixtures=lambda: [])
        _, people = snapshot(game, 2031, [], self.sides, self.clubs, {}, lambda uid: uid)
        self.assertEqual([x[2] for x in people], [0, 0, 0, 5])
        self.assertTrue(all(x[-1] == 0 and x[-2] == 20 for x in people))
