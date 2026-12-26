namespace ColorsDev.FM27.YouthIntakeLive;

// Trial only. No FM write API is assumed. The only possible fallback target
// is a slot from the still-open intake, never an incumbent's registration.
internal enum ExtraPlace { Unknown, NotRequested, Pending, Added, Unavailable, RefusedNoChange }
internal enum KeeperChoice { Hold, Covered, Add, UseIntakeSlot }
internal readonly record struct NewPlace(int Id, int Owner, DateTime Born, DateTime FirstDay,
    int Ability, int Potential, int Goalkeeping, bool Own, bool NativeIntake);
internal readonly record struct KeeperPlan(KeeperChoice Choice, int Slot=0);
internal sealed record IntakeBatch(int Parent, DateTime Day, bool Complete, bool Open, bool Cpu,
    bool KeeperInAge, bool AlreadyHandled, IReadOnlySet<int> Before, NewPlace[] Intake);
internal static class IntakeKeeper {
    // The preview and a confirmed open intake use exactly the same ordering.
    // Unknown or inconsistent PA must stop the entire choice.
    internal const int TargetKeepers = 2;

    internal static int MissingKeepers(int covered) => Math.Max(0, TargetKeepers - covered);

    internal static int[] LowestPotentialSlots((int Id,int CA,int PA)[] slots,int count) {
        if(count<=0 || slots.Length<count || slots.Any(p=>p.Id<=0 || p.CA is <1 or >200 ||
           p.PA is <1 or >200 || p.PA<p.CA) || slots.Select(p=>p.Id).Distinct().Count()!=slots.Length)
            return Array.Empty<int>();
        return slots.OrderBy(p=>p.PA).ThenBy(p=>p.CA).ThenBy(p=>p.Id).Take(count).Select(p=>p.Id).ToArray();
    }

    internal static int LowestPotential((int Id,int CA,int PA)[] slots) =>
        LowestPotentialSlots(slots,1).SingleOrDefault();
    internal static KeeperPlan Choose(IntakeBatch batch, ExtraPlace extra) {
        var day=batch.Day;
        if(batch.Parent==YouthBalance.SanMarinoAcademy || !batch.Complete || !batch.Open || !batch.Cpu || batch.AlreadyHandled ||
           day.Year<2027 || batch.Parent<=0 || batch.Before.Count==0 ||
           batch.Intake.Select(p=>p.Id).Distinct().Count()!=batch.Intake.Length)
            return default;
        if(batch.KeeperInAge) return new(KeeperChoice.Covered);
        var cutoff=Graduation.AllieviFrom(day.Year);
        foreach(var p in batch.Intake) {
            if(p.Id<=0 || batch.Before.Contains(p.Id) || !p.NativeIntake ||
               !p.Own || p.Owner!=batch.Parent || p.FirstDay!=day ||
               p.Born<cutoff || p.Born>day.AddYears(-14) || p.Goalkeeping is <1 or >20)
                return default;
            if(p.Goalkeeping==20)return new(KeeperChoice.Covered);
        }
        if(extra==ExtraPlace.NotRequested) return new(KeeperChoice.Add);
        // Unknown/late acknowledgement cannot trigger a second request.
        if(extra is not (ExtraPlace.Unavailable or ExtraPlace.RefusedNoChange)) return default;
        int slot=LowestPotential(batch.Intake.Select(p=>(p.Id,p.Ability,p.Potential)).ToArray());
        return slot==0 ? default : new(KeeperChoice.UseIntakeSlot,slot);
    }
}
