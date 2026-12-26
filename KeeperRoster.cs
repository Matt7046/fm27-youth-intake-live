namespace ColorsDev.FM27.YouthIntakeLive;

// FM 27.2.1, same idle single-player transaction and rollback as roster
// changes. Only permits a fully matched role and the eight specialist skills.
// Never retain a player reference after the current call.
internal sealed partial class ClubLists {
    internal void ApplyKeeperProfiles(School school, Registration[] roster, IntakeDay group,
        KeeperProfile[] proposals, Func<bool> current) {
        Check(current() && group.Parent==school.A.Parent && proposals.Length>0 &&
            proposals.Select(p=>p.Id).SequenceEqual(group.ConversionSlots()) &&
            group.Arrivals.All(a=>a.Goalkeeping is 1 or 20 && a.FirstDay==group.Day && a.Own &&
                a.Owner==group.Parent), "Keeper context changed");
        bool SameClub()=>Members(school).OrderBy(p=>p.Unique).SequenceEqual(roster.OrderBy(p=>p.Unique));
        Check(SameClub(),"Changed keeper roster");
        var edits=proposals.Select(p=>PrepareKeeperEdit(school,roster,group,p)).ToArray();
        Check(current() && SameClub(),"Club no longer idle");
        CommitJuly(edits.Select(e=>e.Edit).ToList(),current,()=>{
            Check(edits.All(e=>Read(e.Player,0x338).SequenceEqual(e.Expected)) && SameClub(),"Intake validation");
        });
    }

    (long Player,byte[] Expected,Change Edit) PrepareKeeperEdit(School school,Registration[] roster,
        IntakeDay group,KeeperProfile proposal) {
        Check(proposal.Original.Valid && proposal.Result.Valid && proposal.Original.Positions[0]==1 &&
            proposal.Result.Positions[0]==20 && proposal.Result.Positions.Skip(1).All(b=>b==1),
            "Keeper profile changed");
        var target=roster.Single(p=>p.Unique==proposal.Id);
        Check(target.Attached && target.Start==group.Day && target.Parent==group.Parent &&
            target.Birth==group.Arrivals.Single(p=>p.Id==proposal.Id).Born &&
            (target.Current==target.Parent || target.Current==school.A.U18),"Intake registration");
        var side=school.Sides[target.Current];
        var heads=Read(side.Address,72);
        long begin=L(heads,56),length=L(heads,64)-begin;
        Check(L(heads,0)==teamTag && I(heads,8)==side.Id && I(heads,12)==target.Current &&
            begin>=65536 && length is >0 and <=2048 && length%8==0,"Invalid intake team");
        var players=Words(begin,(int)(length/8));
        long slot=players.Single(ptr=>ptr>=65536 && L(Read(ptr,8),0)==squadTag &&
            I(Read(ptr+0x294,4),0)==target.Unique);
        var original=Read(slot,0x338);
        Check(L(original,304)==side.Address && L(original,648)==PersonTag &&
            I(original,0x290)==target.Person && ParseDate(I(original,0x310))==target.Birth,"Changed intake identity");
        // FM stores the position ratings next to the first 24 skills. Two
        // foot ratings then precede the remaining 28. Compare all 67 values.
        const int roles=336,attrs=351;
        var old=proposal.Original;
        Check(original.AsSpan(roles,15).SequenceEqual(old.Positions) &&
            original.AsSpan(attrs,24).SequenceEqual(old.Skills.AsSpan(0,24)) &&
            original.AsSpan(attrs+26,28).SequenceEqual(old.Skills.AsSpan(24)),"Unmatched football ratings");
        var expected=original.ToArray();
        proposal.Result.Positions.CopyTo(expected,roles);
        foreach(int i in KeeperProfile.Specific)expected[attrs+i]=proposal.Result.Skills[i];
        // The last word also spans adjacent unmodified fields. Both preimage
        // and postimage are compared, and any discrepancy rolls the change back.
        static long[] WordsAt(byte[] data)=>Enumerable.Range(0,5).Select(i=>L(data,roles+i*8)).ToArray();
        return (slot,expected,new(slot+roles,WordsAt(original),WordsAt(expected)));
    }
}
