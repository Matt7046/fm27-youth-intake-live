using System.Net;

namespace ColorsDev.FM27.YouthIntakeLive.Updates;

internal sealed class UpdateDownload(UpdateInstall install, byte[] publicKey, HttpClient http)
{
    internal string? ReadPending(Version installed)
    {
        if (!Directory.Exists(install.Pending)) return null;
        using var locked = install.Lock();
        return ReadyPackage(installed)?.Tag;
    }

    internal async Task<string?> Check(Version installed, CancellationToken cancellation)
    {
        using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        requestTimeout.CancelAfter(TimeSpan.FromMinutes(2));
        var token = requestTimeout.Token;
        var manifest = await ReadLatest(UpdatePackage.Manifest, UpdatePackage.MaxManifestSize, token);
        var signature = await ReadLatest(UpdatePackage.Signature, 64, token);
        var package = UpdatePackage.Read(manifest, signature, publicKey);
        if (package.Version <= installed) return null;

        using (install.Lock())
        {
            if (ReadyPackage(installed) is { } ready && ready.Version >= package.Version) return ready.Tag;
        }

        string temporary = Path.Combine(install.Root, "download-" + Guid.NewGuid().ToString("N"));
        UpdateInstall.CreateDirectory(temporary);
        try
        {
            var archivePath = Path.Combine(temporary, UpdatePackage.Archive);
            using (var output = File.Open(archivePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                await CopyDownload(package.Download, output, package.Size, token);
                output.Position = 0;
                package.Verify(output);
                output.Flush(flushToDisk: true);
            }
            File.WriteAllBytes(Path.Combine(temporary, UpdatePackage.Manifest), manifest);
            File.WriteAllBytes(Path.Combine(temporary, UpdatePackage.Signature), signature);

            using (install.Lock())
            {
                if (ReadyPackage(installed) is { } ready && ready.Version >= package.Version) return ready.Tag;
                if (Directory.Exists(install.Pending)) UpdateInstall.DeleteOwnedTree(install.Pending);
                Directory.Move(temporary, install.Pending);
            }
            return package.Tag;
        }
        finally
        {
            if (Directory.Exists(temporary)) UpdateInstall.DeleteOwnedTree(temporary);
        }
    }

    private UpdatePackage? ReadyPackage(Version installed)
    {
        try
        {
            var package = install.PendingPackage();
            if (package == null || package.Version <= installed) return null;
            var archivePath = Path.Combine(install.Pending, UpdatePackage.Archive);
            UpdateInstall.RejectReparsePoint(archivePath);
            using var file = File.OpenRead(archivePath);
            package.Verify(file);
            return package;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or FormatException or
            System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<byte[]> ReadLatest(string name, int maximum, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        await CopyDownload(new Uri(UpdatePackage.Repository + "latest/download/" + name), buffer, maximum, token);
        return buffer.ToArray();
    }

    private async Task CopyDownload(Uri uri, Stream output, int maximum, CancellationToken token)
    {
        for (int redirect = 0; redirect < 6; redirect++)
        {
            if (!TrustedDownloadHost(uri)) throw new HttpRequestException("Unexpected update host.");
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
            if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or
                HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                uri = new Uri(uri, response.Headers.Location ?? throw new HttpRequestException("Missing update redirect."));
                continue;
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > maximum)
                throw new InvalidDataException("Oversized update download.");
            using var input = await response.Content.ReadAsStreamAsync(token);
            var buffer = new byte[64 * 1024];
            int read;
            long total = 0;
            while ((read = await input.ReadAsync(buffer.AsMemory(), token)) != 0)
            {
                total += read;
                if (total > maximum) throw new InvalidDataException("Oversized update download.");
                await output.WriteAsync(buffer.AsMemory(0, read), token);
            }
            return;
        }
        throw new HttpRequestException("Too many update redirects.");
    }

    internal static bool TrustedDownloadHost(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.Host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com";
}
