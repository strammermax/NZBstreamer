using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Globalization;
using WixToolset.Dtf.WindowsInstaller;

namespace NZBstreamer.Setup.Actions;

public static class InstallatieActies
{
    [CustomAction]
    public static ActionResult SetAccountModeDefault(Session session)
    {
        session["ACCOUNTMODE"] = session["INSTALLMODE"] == "Service" ? "Meerdere" : "Een";
        return ActionResult.Success;
    }

    private static readonly string[] PluginEigenschappen =
    [
        "PLUGIN_BOEKENLEZER", "PLUGIN_EMBY", "PLUGIN_JELLYFIN", "PLUGIN_KODI", "PLUGIN_MUZIEK",
        "PLUGIN_ONDERTITELS", "PLUGIN_PLEX", "PLUGIN_SABNZBD", "PLUGIN_WENSENLIJST", "PLUGIN_TRAILER"
    ];

    // Een uitgevinkte CheckBox-control maakt de gekoppelde property leeg (niet "0"); een lege
    // waarde geformatteerd als integer ("#") breekt de registerschrijfactie met fout 1406.
    [CustomAction]
    public static ActionResult NormaliseerPluginKeuzes(Session session)
    {
        foreach (var eigenschap in PluginEigenschappen)
            if (string.IsNullOrEmpty(session[eigenschap])) session[eigenschap] = "0";
        return ActionResult.Success;
    }

    [CustomAction]
    public static ActionResult SetKeuzesData(Session session)
    {
        try
        {
            var plugins = new[]
            {
                "PLUGIN_BOEKENLEZER", "PLUGIN_EMBY", "PLUGIN_JELLYFIN", "PLUGIN_KODI", "PLUGIN_MUZIEK",
                "PLUGIN_ONDERTITELS", "PLUGIN_PLEX", "PLUGIN_SABNZBD", "PLUGIN_WENSENLIJST", "PLUGIN_TRAILER"
            };
            var mask = new string(plugins.Select(p => session[p] == "1" ? '1' : '0').ToArray());
            session["BewaarKeuzes"] = $"D={session["CommonAppDataFolder"]}NZBstreamer\\data;I={session["INSTALLFOLDER"]};M={session["INSTALLMODE"]};A={session["ACCOUNTMODE"]};P={mask}";
            return ActionResult.Success;
        }
        catch (Exception e)
        {
            session.Log("Installatiekeuzes konden niet worden voorbereid: " + e.Message);
            return ActionResult.Failure;
        }
    }

    [CustomAction]
    public static ActionResult OpenApp(Session session)
    {
        try
        {
            var executable = Path.Combine(session["INSTALLFOLDER"], "nzbstreamer.exe");
            var mode = session["INSTALLMODE"];
            var dataMap = $"{session["CommonAppDataFolder"]}NZBstreamer\\data";
            var modusArgument = mode == "ClientOnly" ? "--ClientOnly " : mode == "Service" ? "--ServiceTray " : string.Empty;
            var argumenten = $"{modusArgument}--Data \"{dataMap}\"";
            Process.Start(new ProcessStartInfo(executable, argumenten) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(executable)! });
            return ActionResult.Success;
        }
        catch (Exception e)
        {
            session.Log("NZBstreamer kon na de installatie niet automatisch worden gestart: " + e.Message);
            return ActionResult.Success;
        }
    }

    [CustomAction]
    public static ActionResult BewaarKeuzes(Session session)
    {
        try
        {
            var dataMap = session.CustomActionData["D"];
            var installMap = session.CustomActionData["I"];
            var service = session.CustomActionData["M"] == "Service";
            var accountMode = session.CustomActionData["A"] == "Meerdere" ? "meerdere" : "een";
            Directory.CreateDirectory(dataMap);
            // Existing user data and a mode changed later through settings always take precedence.
            var modePad = Path.Combine(dataMap, "gebruikers-modus.txt");
            if (!File.Exists(modePad) && !File.Exists(Path.Combine(dataMap, "gebruikers.db")) && !File.Exists(Path.Combine(dataMap, "settings.json")))
                File.WriteAllText(modePad, accountMode);
            BeperkDataMap(dataMap, service);
            GeefLeesrechtOpModusBestand(modePad);
            VerwijderNietGekozenPlugins(installMap, session.CustomActionData);
            if (session.CustomActionData["M"] != "ClientOnly") InstalleerUpdaterTaak(installMap);
            if (service) BeperkServiceToegang("NZBstreamer");
            session.Log("NZBstreamer installatiekeuzes zijn opgeslagen; bestaande instellingen blijven behouden.");
            return ActionResult.Success;
        }
        catch (Exception e)
        {
            session.Log("NZBstreamer installatiekeuzes konden niet worden toegepast: " + e.Message);
            return ActionResult.Failure;
        }
    }

    [CustomAction]
    public static ActionResult VerwijderUpdaterTaak(Session session)
    {
        try
        {
            _ = VoerUit("schtasks.exe", "/Delete /TN \\NZBstreamerUpdater /F", negeerFout: true);
            return ActionResult.Success;
        }
        catch (Exception e)
        {
            session.Log("De update-taak kon niet worden verwijderd: " + e.Message);
            return ActionResult.Success;
        }
    }

    private static void InstalleerUpdaterTaak(string installMap)
    {
        var script = Path.Combine(installMap, "nzbstreamer-update.ps1");
        if (!File.Exists(script)) throw new FileNotFoundException("Het NZBstreamer-updateprogramma ontbreekt.", script);
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        var actie = $"\"{powershell}\" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\"";
        var tijd = DateTime.Now.AddMinutes(2);
        var arguments = $"/Create /TN \\NZBstreamerUpdater /SC ONCE /SD {tijd.ToString("MM/dd/yyyy", CultureInfo.InvariantCulture)} /ST {tijd.ToString("HH:mm", CultureInfo.InvariantCulture)} /RU SYSTEM /TR \"{actie}\" /F";
        _ = VoerUit("schtasks.exe", arguments);
        var taakBestand = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "Tasks", "NZBstreamerUpdater");
        var gereed = false;
        for (var poging = 0; poging < 20 && !gereed; poging++)
        {
            gereed = File.Exists(taakBestand);
            if (!gereed) Thread.Sleep(100);
        }
        if (!gereed) throw new IOException("Windows heeft het update-taakbestand niet aangemaakt.");
        var rechten = $"\"{taakBestand}\" /grant \"NT AUTHORITY\\LOCAL SERVICE:(RX)\" /grant \"BUILTIN\\Users:(RX)\"";
        _ = VoerUit("icacls.exe", rechten);
    }

    private static string VoerUit(string bestand, string argumenten, bool negeerFout = false)
    {
        using var proces = Process.Start(new ProcessStartInfo(bestand, argumenten) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException($"{Path.GetFileName(bestand)} kon niet worden gestart.");
        var uitvoer = proces.StandardOutput.ReadToEnd();
        var fout = proces.StandardError.ReadToEnd();
        proces.WaitForExit();
        if (!negeerFout && proces.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(fout) ? uitvoer.Trim() : fout.Trim());
        return uitvoer;
    }

    private static void BeperkDataMap(string map, bool service)
    {
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        var overerving = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"), FileSystemRights.FullControl, overerving, PropagationFlags.None, AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"), FileSystemRights.FullControl, overerving, PropagationFlags.None, AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-19"), FileSystemRights.Modify, overerving, PropagationFlags.None, AccessControlType.Allow));
        // Bij AllInOne/ClientOnly draait de server als de aangemelde gebruiker, niet als LocalService;
        // die gebruikersgroep heeft dan zelf Modify nodig in plaats van alleen kunnen bladeren.
        acl.AddAccessRule(service
            ? new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.Traverse | FileSystemRights.ReadAttributes, AccessControlType.Allow)
            : new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.Modify, overerving, PropagationFlags.None, AccessControlType.Allow));
        Directory.SetAccessControl(map, acl);
    }

    private static void GeefLeesrechtOpModusBestand(string path)
    {
        if (!File.Exists(path)) return;
        var acl = File.GetAccessControl(path);
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.Read, AccessControlType.Allow));
        File.SetAccessControl(path, acl);
    }

    private static void VerwijderNietGekozenPlugins(string installMap, CustomActionData keuzes)
    {
        var map = Path.Combine(installMap, "plugins");
        if (!Directory.Exists(map)) return;
        var keuzesPerPlugin = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["boekenlezer"] = 0,
            ["embystreamer"] = 1,
            ["jellystreamer"] = 2,
            ["kodistreamer"] = 3,
            ["muziek"] = 4,
            ["ondertitels"] = 5,
            ["plexstreamer"] = 6,
            ["sabnzbd"] = 7,
            ["wensenlijst"] = 8,
            ["trailer"] = 9
        };
        foreach (var zip in Directory.EnumerateFiles(map, "plugin-*.zip"))
        {
            var id = Path.GetFileName(zip).Split('-').Skip(1).FirstOrDefault();
            if (id is null || !keuzesPerPlugin.TryGetValue(id, out var index)) continue;
            var mask = keuzes["P"];
            if (mask.Length <= index || mask[index] != '1') File.Delete(zip);
        }
    }

    private static void BeperkServiceToegang(string naam)
    {
        using var manager = OpenSCManager(null, null, 0x0001);
        if (manager.IsInvalid) throw new InvalidOperationException("Servicebeheer kan niet worden geopend.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
        using var service = OpenService(manager, naam, 0x00020000 | 0x00040000);
        if (service.IsInvalid) throw new InvalidOperationException("De NZBstreamer-service is niet gevonden.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
        const string descriptor = "D:(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCLCSWRPWPDTLOCRRC;;;BA)(A;;CCLCSWRPWPDTLOCRRC;;;BU)";
        if (!ConvertStringSecurityDescriptorToSecurityDescriptor(descriptor, 1, out var securityDescriptor, out _))
            throw new InvalidOperationException("De servicebeveiliging kon niet worden samengesteld.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
        try
        {
            if (!SetServiceObjectSecurity(service, 0x00000004, securityDescriptor))
                throw new InvalidOperationException("Standaardgebruikers kunnen de service niet bedienen.", Marshal.GetExceptionForHR(Marshal.GetHRForLastWin32Error()));
        }
        finally { LocalFree(securityDescriptor); }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenSCManager(string? machineName, string? databaseName, uint desiredAccess);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeServiceHandle OpenService(SafeServiceHandle manager, string serviceName, uint desiredAccess);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool SetServiceObjectSecurity(SafeServiceHandle service, uint securityInformation, IntPtr descriptor);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptor(string descriptor, uint revision, out IntPtr securityDescriptor, out uint size);
    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private sealed class SafeServiceHandle : Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid
    {
        private SafeServiceHandle() : base(true) { }
        protected override bool ReleaseHandle() => CloseServiceHandle(handle);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CloseServiceHandle(IntPtr handle);
    }
}
