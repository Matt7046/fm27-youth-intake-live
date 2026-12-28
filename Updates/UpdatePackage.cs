using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace ColorsDev.FM27.YouthIntakeLive.Updates;

internal sealed record UpdatePackage(string Tag, Version Version, int Size, byte[] Hash)
{
    internal const string Repository = "https://github.com/Matt7046/fm27-youth-intake-live/releases/";
    internal const string Manifest = "YIL-Update.json";
    internal const string Signature = "YIL-Update.json.sig";
    internal const string Archive = "update.zip";
    internal const string PluginDirectory = "YouthIntakeLive";
    internal const string PluginDll = "ColorsDev.FM27.YouthIntakeLive.dll";
    internal const string ConfigFile = "tech.colorsdev.fm27.youth-intake-live.cfg";
    internal const int MaxManifestSize = 4096;
    internal static readonly string[] Files = {
        PluginDll, "YILReview.exe", "ZstdSharp.dll", "PreparaCarriera.bat", "PreparaCarriera.ps1"
    };

    internal Uri Download => new(Repository + $"download/v{Tag}/Youth-Intake-Live-{Tag}-Windows-x64.zip");

    internal static UpdatePackage Read(byte[] manifest, byte[] signature, byte[] publicKey)
    {
        if (manifest.Length is 0 or > MaxManifestSize || signature.Length != 64)
            throw new InvalidDataException("Invalid update manifest or signature size.");
        using var verifier = ECDsa.Create();
        verifier.ImportSubjectPublicKeyInfo(publicKey, out int consumed);
        if (consumed != publicKey.Length || verifier.KeySize != 256 ||
            !verifier.VerifyData(manifest, signature, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new InvalidDataException("The update manifest signature is invalid.");

        using var document = JsonDocument.Parse(manifest);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.GetProperty("protocol").GetInt32() != 1)
            throw new InvalidDataException("The update requires a different preloader version.");
        string tag = root.GetProperty("version").GetString() ?? "";
        if (!Version.TryParse(tag, out var version) || version.Revision >= 0 ||
            tag != version.ToString(version.Build < 0 ? 2 : 3))
            throw new InvalidDataException("Invalid update version.");
        int size = root.GetProperty("size").GetInt32();
        byte[] hash = Convert.FromHexString(root.GetProperty("sha256").GetString() ?? "");
        if (size is < 1 or > 32 * 1024 * 1024 || hash.Length != 32)
            throw new InvalidDataException("Invalid update size or hash.");
        return new(tag, new Version(version.Major, version.Minor, Math.Max(0, version.Build), 0), size, hash);
    }

    internal void Verify(Stream archive)
    {
        using var sha256 = SHA256.Create();
        if (archive.Length != Size || !CryptographicOperations.FixedTimeEquals(sha256.ComputeHash(archive), Hash))
            throw new InvalidDataException("The update package does not match the signed manifest.");
        archive.Position = 0;
    }

    internal void Extract(Stream archive, string destination)
    {
        Verify(archive);
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
        foreach (string file in Files)
        {
            string entryName = $"BepInEx/plugins/{PluginDirectory}/{file}";
            var matches = zip.Entries.Where(entry => entry.FullName == entryName).Take(2).ToArray();
            if (matches is not [var entry] || entry.Length is < 1 or > 32 * 1024 * 1024)
                throw new InvalidDataException($"Missing, duplicate or invalid update entry: {file}.");
            using var input = entry.Open();
            using var output = File.Open(Path.Combine(destination, file), FileMode.CreateNew, FileAccess.Write);
            var buffer = new byte[64 * 1024];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                total += read;
                if (total > entry.Length) throw new InvalidDataException($"Oversized update entry: {file}.");
                output.Write(buffer, 0, read);
            }
            if (total != entry.Length) throw new InvalidDataException($"Truncated update entry: {file}.");
            output.Flush(flushToDisk: true);
        }
        if (InstalledVersion(destination) != Version)
            throw new InvalidDataException("The installed assembly version does not match the signed manifest.");
    }

    internal static Version InstalledVersion(string directory)
    {
        var identity = AssemblyName.GetAssemblyName(Path.Combine(directory, PluginDll));
        if (identity.Name != Path.GetFileNameWithoutExtension(PluginDll) || identity.Version == null)
            throw new InvalidDataException("Unexpected Youth Intake Live assembly identity.");
        return identity.Version;
    }
}
