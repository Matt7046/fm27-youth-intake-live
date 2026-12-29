"""Senior roster policies. Use the division at save time, never parent-club reputation."""
from collections import defaultdict
from june_review import OFFICIAL, review_year
from league_members import YOUTH

# Outfield CA/PA, goalkeeper CA/PA. Both inequalities are strict.
LIMITS = {'A': (100,120,90,115), 'B': (85,105,75,100),
          'C': (65,90,60,85), 'D': (50,70,45,65)}

class SeniorRules:
    def __init__(self, doc, day):
        self.year = review_year(day)
        self.senior = {}
        self.youth = defaultdict(set)
        self.levels = doc.get('levels') or {}
        for div, team, club, parent in doc.get('scope') or ():
            if div in LIMITS and club == parent:
                self.senior[team] = (div, parent)
            if div in YOUTH and club != parent:
                self.youth[parent].add(team)
        # Rely on three other named, contracted, non-loan senior goalkeepers.
        # The live plugin checks all three registrations before dispatch.
        pool = defaultdict(list)
        for p in doc['players']:
            uid, team, owner, club, parent, gk, birth, joined, loan, begin, end, _, _, mult = p[:14]
            if (team not in self.senior or self.senior[team][1] != parent or club != parent
                    or owner != parent or gk != 20 or loan or mult != 1 or not uid
                    or not begin or not end or not begin <= str(day) < end):
                continue
            ca, pa = self.ability(uid)
            if ca and pa:
                pool[team].append((ca, pa, uid))
        self.kept = {team: tuple(uid for ca,pa,uid in sorted(values, reverse=True)[:3])
                     for team,values in pool.items()}

    def ability(self, uid):
        v = self.levels.get(str(uid))
        if not v or len(v) != 2 or not all(type(x) is int and 0 < x <= 200 for x in v):
            return 0,0
        return v

    def classify(self, p, row):
        uid, parent, club, team, born, _, _, gk = row[:8]
        total = row[11:16]
        empty = total == [self.year-1,0,0,0,1]
        if gk == 1 and empty:
            return 'inactive', []
        if (team not in self.senior or club != parent or self.senior[team][1] != parent
                or born >= f'{self.year-19}0101' or total[0] != self.year-1 or total[4] != 1):
            return None, []
        div = self.senior[team][0]
        ca, pa = self.ability(uid)
        field_ca, field_pa, keeper_ca, keeper_pa = LIMITS[div]
        if not ca or not pa:
            return None, []
        if gk == 20 and empty and ca < keeper_ca and pa < keeper_pa:
            keep = self.kept.get(team, ())
            if len(set(keep)) == 3 and uid not in keep:
                return 'keeper', ['G',div,ca,pa,*keep]
        if gk != 1 or ca >= field_ca or pa >= field_pa or not any(total[1:4]):
            return None, []
        # This exception allows proven U18/Primavera play only. A competitive
        # appearance in U23, first team or any other club always vetoes it.
        youth = self.youth[parent]
        youth_apps = False
        for year, tid, kind, a, b, m, owner in p[14]:
            if kind not in OFFICIAL or year < self.year-1:
                continue
            if year >= self.year and (any((a,b,m)) or owner != parent):
                return None, []
            if not any((a,b,m)):
                continue
            if tid not in youth or owner != parent or not a+b:
                return None, []
            youth_apps = True
        if not youth_apps or any(any(r[2:]) for r in p[15]):
            return None, []
        return 'youth_only', ['Y',div,ca,pa,0,0,0]
