namespace ColorsDev.FM27.YouthIntakeLive;

// FM moves the *contents* between names. Read the selected file but keep the
// registered family name for the March recovery data, even after a rollover.
internal readonly record struct SaveRotation(string Registered, string FileName, int Slot)
{
    static readonly StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;

    internal static IEnumerable<SaveRotation> Slots(string name) {
        if (!CareerMap.ValidLocalName(name)) yield break;
        yield return new(name, name, 1);
        var stem = name[..^3];
        // Respect an explicitly registered legacy name but never add nested suffixes.
        if (stem.Length >= 6 && stem[^6..].StartsWith(" (v", IgnoreCase) &&
            char.IsDigit(stem[^3]) && char.IsDigit(stem[^2]) && stem[^1] == ')') yield break;
        yield return new(name, stem + " (v02).fm", 2);
        yield return new(name, stem + " (v03).fm", 3);
    }

    internal static SaveRotation? Resolve(IEnumerable<string> registry, IReadOnlyList<string> candidates, string games,
        bool localAliases=false) {
        SaveRotation? result = null;
        foreach (var name in registry) {
            if (!localAliases && !CareerMap.ValidName(name.Trim())) continue;
            foreach (var slot in Slots(name.Trim())) {
                bool found = false;
                foreach (string candidate in candidates) {
                    if (!Cycle.MatchesFile(slot.FileName, candidate)) continue;
                    if (candidate != Path.GetFileName(candidate) &&
                        (!Path.IsPathFullyQualified(candidate) ||
                         !string.Equals(Path.GetDirectoryName(Path.GetFullPath(candidate)), games, IgnoreCase)))
                        throw new InvalidDataException("Career is outside the local games folder");
                    found = true;
                }
                if (!found) continue;
                if (result.HasValue) throw new InvalidDataException("Ambiguous career or rotation");
                result = slot;
            }
        }
        return result;
    }

    internal SaveSummary ReadSummary(string games) {
        string path = Path.Combine(games, FileName);
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new InvalidDataException("Expected a regular local save");
        return SaveSummary.Load(path);
    }
}
