namespace ColorsDev.FM27.YouthIntakeLive;

// U18/U20/U23 are separate clubs in this editor file. Navigation uses the
// runtime index of a club, distinct from both a team index and a database UID.
internal sealed class ProfileIndex
{
    internal readonly record struct Route(int ChildUid,int ParentUid,int ParentIndex);
    readonly Dictionary<int,Route> routes=new();
    internal int Count=>routes.Count;
    internal bool TryParent(int index,out Route result)=>routes.TryGetValue(index,out result);

    internal ProfileIndex(Dictionary<int,ClubLists.School> schools)
    {
        if(schools.Count!=Academy.All.Length)throw new InvalidDataException("Profile count");
        var seen=new HashSet<int>();
        foreach(var a in Academy.All)
        {
            if(!schools.TryGetValue(a.Parent,out var school)||school.A!=a)
                throw new InvalidDataException("Profile family");
            int Index(int uid)
            {
                if(!school.Sides.ContainsKey(uid)||!school.ProfileRows.TryGetValue(uid,out int index)||
                    index is <0 or >=0xffffff || !seen.Add(index)) throw new InvalidDataException("Missing or repeated profile index");
                return index;
            }
            int[] youth=a.U23>0 ? new[]{a.U23,a.U20,a.U18}:new[]{a.U20,a.U18};
            if(school.Sides.Count!=youth.Length+1 || school.ProfileRows.Count!=school.Sides.Count)
                throw new InvalidDataException("Profile size");
            int parent=Index(a.Parent);
            foreach(int child in youth) routes.Add(Index(child),new Route(child,a.Parent,parent));
        }
    }
}
