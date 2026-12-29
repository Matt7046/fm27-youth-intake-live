using System.Diagnostics;

namespace ColorsDev.FM27.YouthIntakeLive;

internal static class DatabaseCalendar {
    internal static string Identify(string reader,string save) {
        var start=new ProcessStartInfo(reader) {
            WorkingDirectory=Path.GetDirectoryName(reader)!, UseShellExecute=false, CreateNoWindow=true,
            WindowStyle=ProcessWindowStyle.Hidden, RedirectStandardOutput=true, RedirectStandardError=true
        };
        start.ArgumentList.Add("--database-calendar");
        start.ArgumentList.Add(save);
        using var process=Process.Start(start)??throw new InvalidOperationException("Calendar reader could not start");
        var output=process.StandardOutput.ReadToEndAsync();
        var error=process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(20000)) {
            process.Kill(entireProcessTree:true);
            throw new InvalidDataException("Calendar reader did not finish");
        }
        var result=output.GetAwaiter().GetResult().Trim();
        if (process.ExitCode!=0)
            throw new InvalidDataException("Calendar reader: "+error.GetAwaiter().GetResult().Trim());
        return result switch {
            "iyr-096" or "iyr-100" or "iyr-110" or "iyr-110-inactive" or "legacy"=>result,
            _=>throw new InvalidDataException("Unknown calendar reader response")
        };
    }
}
