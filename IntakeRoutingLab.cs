namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin {
    const string IntakeLabSave = "YIL - Prova Rientro Unico 2027.fm";
    const string IntakeLabDigest = "84A106045D2C0D6F082EE60CE1B82FEF96F47E1F7AC1E154B2152F6B617A89CB";
    static readonly DateTime IntakeLabDay = new(2027,7,18);
    bool intakeLabAttempted;

    void RunIntakeLab() {
        bool Safe() => day == IntakeLabDay && initial is { Unemployed: true } saved &&
            managerKnown && selected is null or <0 && !managerChanged &&
            ManagerCheck.Matches(saved,job,managerKnown,selected) && tabs is { m_hasNoCurrentManager: false } &&
            control?.m_gameManagersOnClient.Value == 1 && Idle();
        if (!intakeLabAttempted && !Safe() && Environment.TickCount64>=nextCheck) {
            Log.LogInfo($"INTAKE LAB awaiting verified session: {day:yyyy-MM-dd} manager={managerKnown} changed={managerChanged} team={selected} job={job} idle={Idle()} clients={control?.m_gameManagersOnClient.Value}");
            nextCheck=Environment.TickCount64+10000;
        }
        if (intakeLabAttempted || !Safe()) return;
        intakeLabAttempted = true;
        try {
            var selectedSchools = Academy.All.Where(a=>a.Parent is 1135 or 1099 or 1139 or 1106)
                .ToDictionary(a=>a.Parent);
            var view = new ClubLists { Reloaded=true };
            var schools = view.Schools(calendar:selectedSchools);
            int count = view.ApplyIntakeLab(schools, IntakeLabDay, Safe);
            Log.LogInfo($"INTAKE LAB verified U20-to-U18 registrations={count}; no contract issued.");
        } catch(Exception e) {
            Log.LogWarning("INTAKE LAB stopped. " + e.Message);
        }
    }
}

internal sealed partial class ClubLists {
    internal int ApplyIntakeLab(Dictionary<int,School> schools, DateTime day, Func<bool> safe) {
        var expected = new Dictionary<int,HashSet<int>> {
            [1135]=new() { 2002080709, 2002080710, 2002080711, 2002080712, 2002080713, 2002080714, 2002080715, 2002080716, 2002080717, 2002080718, 2002080719, 2002080720, 2002080721, 2002080722 },
            [1099]=new() { 2002080693, 2002080694, 2002080695, 2002080696, 2002080697, 2002080698, 2002080699, 2002080700, 2002080701, 2002080702, 2002080703, 2002080704, 2002080705, 2002080706, 2002080707, 2002080708 },
            [1139]=new() { 2002080798, 2002080799, 2002080800, 2002080801, 2002080802, 2002080803, 2002080804, 2002080805, 2002080806, 2002080807, 2002080808, 2002080809, 2002080810, 2002080811, 2002080812 },
            [1106]=new() { 2002080737, 2002080738, 2002080739, 2002080740, 2002080741, 2002080742, 2002080743, 2002080744, 2002080745, 2002080746, 2002080747, 2002080748, 2002080749, 2002080750, 2002080751, 2002080752 },
        };
        Check(schools.Count==expected.Count && expected.Keys.All(schools.ContainsKey) && safe(),
              "Required CPU clubs or idle state missing");
        var before = schools.Values.SelectMany(Members).OrderBy(r=>r.Person).ToArray();
        var cohort=before.Where(r=>expected[r.Parent].Contains(r.Unique)).ToArray();
        var moves=cohort.Select(r=>new Promotion(r,schools[r.Parent].A.U18)).ToArray();
        Check(cohort.Length==61 && cohort.Select(r=>r.Unique).Distinct().Count()==61 &&
              cohort.All(r=>r.Attached && r.Start==day.AddDays(-1) && r.End>day &&
                  r.Birth>=Graduation.AllieviFrom(day.Year) && r.Birth<=day.AddYears(-14) &&
                  r.Current==schools[r.Parent].A.U20),
              $"Observed intake differs from the verified roster. Found {cohort.Length}/61; checked " +
              $"origins {cohort.Count(r=>r.Current==schools[r.Parent].A.U20)}, " +
              $"starts {cohort.Count(r=>r.Start==day.AddDays(-1))}, " +
              $"ends {cohort.Count(r=>r.End>day)}, attachments {cohort.Count(r=>r.Attached)}.");
        ApplyVerifiedRoster(schools,moves,safe,true,before,false);
        return moves.Length;
    }
}
