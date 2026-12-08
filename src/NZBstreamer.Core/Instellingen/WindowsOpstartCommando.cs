namespace NZBstreamer.Core.Instellingen;

/// <summary>Argumenten voor de trayapp in de HKCU Run-sleutel of in een Windows-snelkoppeling.</summary>
public static class WindowsOpstartCommando
{
    public static string Argumenten(string dataMap) => $"--Data \"{Path.GetFullPath(dataMap)}\"";
    public static string Maak(string executable, string dataMap) => $"\"{Path.GetFullPath(executable)}\" {Argumenten(dataMap)}";
}
