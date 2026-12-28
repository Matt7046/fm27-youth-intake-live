namespace ColorsDev.FM27.YouthIntakeLive.Updates;

internal sealed class UpdateInstall(string root, string pluginPath, byte[] publicKey)
{
    internal string Root => root;
    internal string Pending => Path.Combine(root, "pending");
    private string Transaction => Path.Combine(root, "installing");
    private string Previous => Path.Combine(root, "previous");

    internal FileStream Lock()
    {
        CreateDirectory(root);
        var lockPath = Path.Combine(root, "update.lock");
        if (File.Exists(lockPath)) RejectReparsePoint(lockPath);
        return File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    internal UpdatePackage? PendingPackage()
    {
        if (!Directory.Exists(Pending)) return null;
        RejectReparsePoint(Pending);
        return UpdatePackage.Read(ReadSmall(Path.Combine(Pending, UpdatePackage.Manifest), UpdatePackage.MaxManifestSize),
            ReadSmall(Path.Combine(Pending, UpdatePackage.Signature), 64), publicKey);
    }

    internal Version? ApplyPending(bool enabled)
    {
        if (!Directory.Exists(root)) return null;
        using var locked = Lock();
        RecoverInterruptedInstall();
        if (!enabled) return null;
        var package = PendingPackage();
        if (package == null) return null;
        RejectReparsePoint(pluginPath);
        RejectReparsePoint(Path.Combine(pluginPath, UpdatePackage.PluginDll));
        if (package.Version <= UpdatePackage.InstalledVersion(pluginPath)) return null;

        string next = Path.Combine(Transaction, "next");
        string old = Path.Combine(Transaction, "old");
        CreateDirectory(Transaction);
        CreateDirectory(next);
        try
        {
            CopyOtherFiles(pluginPath, next, omitManagedFiles: true);
            var archivePath = Path.Combine(Pending, UpdatePackage.Archive);
            RejectReparsePoint(archivePath);
            using (var archive = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                package.Extract(archive, next);
            Directory.Move(pluginPath, old);
            Directory.Move(next, pluginPath);
        }
        catch
        {
            RecoverInterruptedInstall();
            throw;
        }

        RecoverInterruptedInstall();
        return package.Version;
    }

    private void RecoverInterruptedInstall()
    {
        if (!Directory.Exists(Transaction)) return;
        RejectReparsePoint(Transaction);
        string old = Path.Combine(Transaction, "old");
        if (Directory.Exists(old))
        {
            RejectReparsePoint(old);
            if (!Directory.Exists(pluginPath))
                Directory.Move(old, pluginPath);
            else
            {
                CreateDirectory(Previous);
                string backup = Path.Combine(Previous, UpdatePackage.InstalledVersion(old).ToString(3));
                if (Directory.Exists(backup)) backup += "-" + Guid.NewGuid().ToString("N");
                Directory.Move(old, backup);
            }
        }
        DeleteOwnedTree(Transaction);
    }

    internal static void CreateDirectory(string path)
    {
        Directory.CreateDirectory(path);
        RejectReparsePoint(path);
    }

    internal static void RejectReparsePoint(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"A symbolic link or junction cannot be updated: {Path.GetFileName(path)}.");
    }

    internal static byte[] ReadSmall(string path, int limit)
    {
        RejectReparsePoint(path);
        using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length > limit) throw new InvalidDataException("Oversized update metadata.");
        var result = new byte[(int)input.Length];
        for (int position = 0; position < result.Length;)
        {
            int read = input.Read(result, position, result.Length - position);
            if (read == 0) throw new EndOfStreamException();
            position += read;
        }
        return result;
    }

    private static void CopyOtherFiles(string source, string destination, bool omitManagedFiles)
    {
        RejectReparsePoint(source);
        foreach (string path in Directory.EnumerateFileSystemEntries(source))
        {
            RejectReparsePoint(path);
            string name = Path.GetFileName(path);
            if (omitManagedFiles && UpdatePackage.Files.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
            string target = Path.Combine(destination, name);
            if (Directory.Exists(path))
            {
                CreateDirectory(target);
                CopyOtherFiles(path, target, omitManagedFiles: false);
            }
            else File.Copy(path, target);
        }
    }

    internal static void DeleteOwnedTree(string directory)
    {
        RejectReparsePoint(directory);
        foreach (string path in Directory.EnumerateFileSystemEntries(directory))
        {
            RejectReparsePoint(path);
            if (Directory.Exists(path)) DeleteOwnedTree(path);
            else File.Delete(path);
        }
        Directory.Delete(directory);
    }
}
