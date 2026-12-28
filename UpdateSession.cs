using BepInEx;
using ColorsDev.FM27.YouthIntakeLive.Updates;

namespace ColorsDev.FM27.YouthIntakeLive;

public sealed partial class Plugin
{
    private CancellationTokenSource? updateCancellation;
    private string? pendingUpdateVersion;
    private string? PendingUpdateVersion => Volatile.Read(ref pendingUpdateVersion);

    private void StartUpdateChecks()
    {
        try
        {
            var enabled = Config.Bind("Updates", "Enabled", true,
                "Download signed Youth Intake Live updates in the background and install them at the next FM startup.");
            if (!enabled.Value) return;
            string preloader = Path.Combine(Paths.BepInExRootPath, "patchers", "ColorsDev.FM27.YILUpdater.dll");
            if (!File.Exists(preloader))
            {
                Log.LogWarning("The Youth Intake Live updater DLL is missing. Install the complete release ZIP.");
                return;
            }

            var root = Path.Combine(Paths.BepInExRootPath, "YouthIntakeLiveUpdates");
            var installed = InstalledYilVersion;
            var install = new UpdateInstall(root, Path.Combine(Paths.PluginPath, UpdatePackage.PluginDirectory),
                UpdateTrust.PublicKey);
            updateCancellation = new CancellationTokenSource();
            var cancellation = updateCancellation.Token;
            _ = Task.Run(async () =>
            {
                using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
                using var http = new HttpClient(handler);
                http.DefaultRequestHeaders.UserAgent.ParseAdd("ColorsDev-YIL-Updater/1.0");
                var download = new UpdateDownload(install, UpdateTrust.PublicKey, http);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), cancellation);
                    while (enabled.Value && !cancellation.IsCancellationRequested)
                    {
                        try
                        {
                            var staged = download.ReadPending(installed);
                            if(staged != PendingUpdateVersion)
                                Volatile.Write(ref pendingUpdateVersion, staged);
                            string? ready = await download.Check(installed, cancellation);
                            if (ready != null && ready != PendingUpdateVersion)
                                Log.LogInfo($"Youth Intake Live {ready} is ready for the next FM startup.");
                            Volatile.Write(ref pendingUpdateVersion, ready ?? staged);
                        }
                        catch (Exception error) when (!cancellation.IsCancellationRequested)
                        {
                            Log.LogWarning("Youth Intake Live update check did not complete. " + error.Message);
                        }
                        await Task.Delay(TimeSpan.FromMinutes(30), cancellation);
                    }
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            });
        }
        catch (Exception error) { Log.LogWarning("Youth Intake Live updater unavailable. " + error.Message); }
    }

    private void StopUpdateChecks()
    {
        updateCancellation?.Cancel();
        updateCancellation?.Dispose();
        Volatile.Write(ref pendingUpdateVersion, null);
    }
}
