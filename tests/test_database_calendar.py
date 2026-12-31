import unittest

from database_calendar import identify_calendar


class DatabaseCalendar(unittest.TestCase):
    candidate = ("100 - italian youth revolution v.1.0 - prova calendario", 154699)
    release_096 = ("096 - fm27 - italian youth revolution v.0.96.0 - u23 u20 u18", 154699)

    def test_multiple_records_from_one_file(self):
        entries = [self.candidate] * 63 + [("san marino campionato e coppa", 154721)] * 4
        self.assertEqual(identify_calendar(entries), "iyr-100")

    def test_cup_candidate(self):
        candidate = ("100 - italian youth revolution v.1.00.0 - prova coppa primavera", 154699)
        self.assertEqual(identify_calendar([candidate] * 63), "iyr-100")

    def test_five_match_candidate(self):
        candidate = ("100 - iyr - torneo a cinque e giovanili uefa", 154931)
        self.assertEqual(identify_calendar([candidate]), "iyr-100")

    def test_uefa_u18_candidate_uses_the_july_calendar(self):
        candidate = ("100-uefa-u18-fm", 154931)
        self.assertEqual(identify_calendar([candidate] * 2), "iyr-100")
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(candidate[0], 154930)])

    def test_previous_release(self):
        self.assertEqual(identify_calendar([self.release_096] * 2), "iyr-096")

    def test_110_trial_requires_its_own_identity(self):
        trial = ("1.1 - fm27 italian youth revolution - prova primavera", 155072)
        self.assertEqual(identify_calendar([trial] * 2), "iyr-110")
        self.assertEqual(identify_calendar([("other editor rules", 155072)]), "legacy")
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(trial[0], 154931)])
        with self.assertRaisesRegex(ValueError, "More than one"):
            identify_calendar([trial, self.candidate])

    def test_inactive_primavera_trial_keeps_the_july_calendar(self):
        trial = ("1.1 - fm27 italian youth revolution - prova primavera k4", 155161)
        self.assertEqual(identify_calendar([trial] * 2), "iyr-110-inactive")
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(trial[0], 155160)])

    def test_view_only_primavera_uses_lower_league_calendars(self):
        for suffix in ("l", "m", "n", "o"):
            with self.subTest(suffix=suffix):
                title = f"1.1 - fm27 italian youth revolution - prova primavera {suffix}"
                self.assertEqual(identify_calendar([(title, 155161)] * 2), "iyr-110")
                with self.assertRaisesRegex(ValueError, "change count"):
                    identify_calendar([(title, 155160)])

    def test_110_release_uses_lower_league_calendars(self):
        title = "fm27 italian youth revolution 1.1"
        self.assertEqual(identify_calendar([(title, 155263)] * 2), "iyr-110")
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(title, 155161)])

    def test_two_distinct_iyr_files(self):
        with self.assertRaisesRegex(ValueError, "More than one"):
            identify_calendar([self.candidate, self.release_096])

    def test_111_release_uses_the_110_calendar(self):
        candidate = ("111 - fm27 italian youth revolution 1.11.0", 155263)
        self.assertEqual(identify_calendar([candidate] * 2), "iyr-110")
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(candidate[0], 155264)])
        with self.assertRaisesRegex(ValueError, "More than one"):
            identify_calendar([candidate, ("fm27 italian youth revolution 1.1", 155263)])

    def test_unknown_change_count(self):
        with self.assertRaisesRegex(ValueError, "change count"):
            identify_calendar([(self.candidate[0], 154698)])
