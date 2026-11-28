using System.IO;
using VolumeClick.Audio;

namespace VolumeClick;

/// <summary>"VolumeClick.exe selftest": confere a importação das rotas do AudioRouter em arquivos temporários.</summary>
internal static class SelfTest
{
    public static int Run()
    {
        var dir = Directory.CreateTempSubdirectory("volumeclick-selftest").FullName;
        try
        {
            var old = Path.Combine(dir, "old.json");
            var path = Path.Combine(dir, "sub", "routes.json");
            if (RouteStore.ImportLegacy(old, path)) return 1; // sem arquivo antigo: nada a fazer

            File.WriteAllText(old, """{"Version":1,"StartWithWindows":true,"Routes":{"Brave":{"DeviceId":"id1","DeviceName":"Fone"}}}""");
            if (!RouteStore.ImportLegacy(old, path)) return 2;
            var store = new RouteStore(path);
            if (!store.Routes.TryGetValue("brave.exe", out var route) || route.DeviceId != "id1") return 3;

            store.RemoveRoute("brave.exe");
            if (RouteStore.ImportLegacy(old, path)) return 4; // nunca sobrescreve as escolhas novas
            if (new RouteStore(path).Routes.Count != 0 || !File.Exists(old)) return 5;
            return 0;
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
