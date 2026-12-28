using System.Diagnostics;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Preloader.Core.Patching;

namespace ColorsDev.FM27.YouthIntakeLive.Updates;

[PatcherPluginInfo("tech.colorsdev.fm27.yil-updater", "Youth Intake Live Updater", "1.0")]
public sealed class Preloader : BasePatcher
{
    public override void Initialize()
    {
        try
        {
            string root = Path.Combine(Paths.BepInExRootPath, "YouthIntakeLiveUpdates");
            if (!Directory.Exists(root)) return;
            using var game = Process.GetCurrentProcess();
            var instances = Process.GetProcessesByName(game.ProcessName);
            try
            {
                if (instances.Any(process => process.Id != game.Id))
                {
                    Log.LogInfo("Update deferred until the other game instance exits.");
                    return;
                }
            }
            finally { foreach (var process in instances) process.Dispose(); }

            var settings = new ConfigFile(Path.Combine(Paths.ConfigPath, UpdatePackage.ConfigFile), false)
            {
                SaveOnConfigSet = false
            };
            bool enabled = settings.Bind("Updates", "Enabled", true).Value;
            var install = new UpdateInstall(root, Path.Combine(Paths.PluginPath, UpdatePackage.PluginDirectory),
                UpdateTrust.PublicKey);
            if (install.ApplyPending(enabled) is { } version)
                Log.LogInfo($"Installed Youth Intake Live {version.ToString(3)} before plugin loading.");
        }
        catch (Exception error)
        {
            Log.LogWarning("Youth Intake Live update could not be installed. " + error.Message);
        }
    }
}
