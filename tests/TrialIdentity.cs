namespace ColorsDev.FM27.YouthIntakeLive;
internal sealed class Plugin {
    internal const string SingleIntakeSave = "YIL - Collaudo Rientri Bergamo.fm";
    internal const string DecennialSave = "YIL - Collaudo Decennale 096.fm";
    internal static bool SingleIntakeName(string name) =>
        string.Equals(name, SingleIntakeSave, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, DecennialSave, StringComparison.OrdinalIgnoreCase);
}
