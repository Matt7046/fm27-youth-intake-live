using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using ColorsDev.FM27.YouthIntakeLive.Updates;

internal static class UpdateChecks
{
    internal static void Run(Action<bool,string> expect) => RunAsync(expect).GetAwaiter().GetResult();

    private static async Task RunAsync(Action<bool,string> expect)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var differentKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] publicKey = key.ExportSubjectPublicKeyInfo();
        string scratch = Path.Combine(Path.GetTempPath(), "yil-updates-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            byte[] archive;
            using (var buffer = new MemoryStream())
            {
                using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen:true))
                using (var entry = zip.CreateEntry("BepInEx/plugins/YouthIntakeLive/" + UpdatePackage.PluginDll).Open())
                    entry.WriteByte(42);
                archive = buffer.ToArray();
            }
            byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new {
                protocol = 1, version = "0.20.1", size = archive.Length,
                sha256 = Convert.ToHexString(SHA256.HashData(archive))
            });
            byte[] Sign(byte[] bytes, ECDsa signer) => signer.SignData(bytes, HashAlgorithmName.SHA256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
            byte[] signature = Sign(manifest, key);
            var package = UpdatePackage.Read(manifest, signature, publicKey);
            expect(package.Version == new Version(0,20,1,0) &&
                package.Download.ToString().EndsWith("/v0.20.1/Youth-Intake-Live-0.20.1-Windows-x64.zip"),
                "signed update resolves to the exact official release asset");
            byte[] changedManifest = (byte[])manifest.Clone();
            changedManifest[10] ^= 1;
            byte[] changedFile = (byte[])archive.Clone();
            changedFile[^1] ^= 1;
            expect(Rejected(() => UpdatePackage.Read(changedManifest, signature, publicKey)) &&
                Rejected(() => UpdatePackage.Read(manifest, Sign(manifest, differentKey), publicKey)) &&
                Rejected(() => package.Verify(new MemoryStream(changedFile))) &&
                Rejected(() => package.Verify(new MemoryStream(archive[..^1]))),
                "tampered manifest, wrong signer, altered and truncated ZIP are rejected");
            string extract = Directory.CreateDirectory(Path.Combine(scratch,"extract")).FullName;
            expect(Rejected(() => package.Extract(new MemoryStream(archive), extract)),
                "signed archive with missing installed tools is rejected");
            expect(!UpdateDownload.TrustedDownloadHost(new Uri("http://github.com/download")) &&
                !UpdateDownload.TrustedDownloadHost(new Uri("https://github.com.invalid/download")) &&
                !UpdateDownload.TrustedDownloadHost(new Uri("https://github.com:8080/download")),
                "download redirects require an approved HTTPS host and standard port");

            string live = Directory.CreateDirectory(Path.Combine(scratch,"plugins",UpdatePackage.PluginDirectory)).FullName;
            var install = new UpdateInstall(Path.Combine(scratch,"updates"),live,publicKey);
            File.WriteAllText(Path.Combine(live,"user-settings.cfg"),"preserve");
            var server = new ReleaseResponse(manifest,signature,archive);
            using var http = new HttpClient(server);
            var check = new UpdateDownload(install,publicKey,http);
            var initial = new Version(0,20,0,0);
            expect(await check.Check(package.Version,CancellationToken.None) == null && server.ZipRequests == 0,
                "same version does not download the archive");
            expect(await check.Check(initial,CancellationToken.None) == package.Tag && server.ZipRequests == 1 &&
                install.PendingPackage()?.Version == package.Version &&
                !File.Exists(Path.Combine(live,UpdatePackage.PluginDll)),
                "background check stages an update without altering the installed folder");
            expect(await check.Check(initial,CancellationToken.None) == package.Tag && server.ZipRequests == 1,
                "verified pending download is reused");
            expect(install.ApplyPending(enabled:false) == null && Directory.Exists(install.Pending),
                "disabled preloader leaves a pending update unapplied");

            // Simulate process exit between the two folder renames, even with updates disabled.
            string transaction = Directory.CreateDirectory(Path.Combine(install.Root,"installing")).FullName;
            Directory.Move(live,Path.Combine(transaction,"old"));
            Directory.CreateDirectory(Path.Combine(transaction,"next"));
            expect(install.ApplyPending(enabled:false) == null &&
                File.ReadAllText(Path.Combine(live,"user-settings.cfg")) == "preserve" && !Directory.Exists(transaction),
                "interrupted replacement restores the prior installation");

            var badServer = new ReleaseResponse(manifest,signature,changedFile);
            using var badHttp = new HttpClient(badServer);
            var badInstall = new UpdateInstall(Path.Combine(scratch,"bad"),live,publicKey);
            try
            {
                await new UpdateDownload(badInstall,publicKey,badHttp).Check(initial,CancellationToken.None);
                expect(false,"altered download should fail");
            }
            catch (InvalidDataException)
            {
                expect(!Directory.Exists(badInstall.Pending),"altered download leaves nothing staged");
            }
        }
        finally { Directory.Delete(scratch,recursive:true); }
    }

    private static bool Rejected(Action operation)
    {
        try { operation(); return false; }
        catch (InvalidDataException) { return true; }
    }

    private sealed class ReleaseResponse(byte[] manifest,byte[] signature,byte[] archive) : HttpMessageHandler
    {
        internal int ZipRequests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            string file = Path.GetFileName(request.RequestUri!.AbsolutePath);
            byte[] content;
            if (file == UpdatePackage.Manifest) content = manifest;
            else if (file == UpdatePackage.Signature) content = signature;
            else { ZipRequests++; content = archive; }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        }
    }
}
