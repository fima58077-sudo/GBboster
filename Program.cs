using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

class Program
{
    const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e9e237a2c9";
    const string DefaultArgs = "-force-d3d11 -screen-width 1280 -screen-height 720 -window-mode exclusive";
    static string Dir => AppContext.BaseDirectory;

    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("=== GoreBox Boost ===");

        string? exe = a.Length > 0 && File.Exists(a[0]) ? a[0] : null;
        var cfg = Path.Combine(Dir, "path.txt");
        if (exe == null && File.Exists(cfg))
        {
            var s = File.ReadAllText(cfg).Trim();
            if (File.Exists(s)) exe = s;
        }
        exe ??= FindSteam();
        while (exe == null)
        {
            Console.Write("Путь к exe игры (можно перетащить файл сюда): ");
            var s = Console.ReadLine()?.Trim().Trim('"');
            if (s != null && File.Exists(s)) exe = s;
        }
        File.WriteAllText(cfg, exe);
        Console.WriteLine("Игра: " + exe);

        var argsFile = Path.Combine(Dir, "args.txt");
        if (!File.Exists(argsFile)) File.WriteAllText(argsFile, DefaultArgs);
        var args = File.ReadAllText(argsFile).Trim();

        // 1. Дискретная видеокарта + без fullscreen optimizations
        Try(() =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
            k.SetValue(exe, "GpuPreference=2;");
            Console.WriteLine("✔ Мощная видеокарта для игры");
        });
        Try(() =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
            k.SetValue(exe, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE");
            Console.WriteLine("✔ Fullscreen optimizations выключены");
        });

        // 2. Высокая производительность
        string? oldPlan = null;
        Try(() =>
        {
            var m = Regex.Match(Run("powercfg", "/getactivescheme"), @"[0-9a-fA-F-]{36}");
            if (m.Success) oldPlan = m.Value;
            Run("powercfg", "/setactive " + HighPerf);
            Console.WriteLine("✔ План питания: высокая производительность");
        });

        // 3. Запуск
        var psi = new ProcessStartInfo(exe, args)
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false
        };
        Console.WriteLine("▶ Запуск: " + args);
        using var p = Process.Start(psi);
        if (p == null) { Console.WriteLine("Не удалось запустить"); return 1; }
        Try(() => { p.PriorityClass = ProcessPriorityClass.High; Console.WriteLine("✔ Высокий приоритет"); });
        p.WaitForExit();

        // 4. Вернуть план питания
        if (oldPlan != null) Try(() => Run("powercfg", "/setactive " + oldPlan));
        Console.WriteLine("Игра закрыта, план питания возвращён.");
        return 0;
    }

    static string? FindSteam()
    {
        try
        {
            var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null) return null;
            var libs = new List<string> { steam.Replace('/', '\\') };
            var vdf = Path.Combine(libs[0], "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"(.+?)\""))
                    libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            foreach (var l in libs.Distinct())
            {
                var common = Path.Combine(l, "steamapps", "common");
                if (!Directory.Exists(common)) continue;
                foreach (var d in Directory.GetDirectories(common, "*GoreBox*"))
                {
                    var f = Directory.GetFiles(d, "*.exe")
                        .FirstOrDefault(x => !x.Contains("UnityCrashHandler", StringComparison.OrdinalIgnoreCase));
                    if (f != null) return f;
                }
            }
        }
        catch { }
        return null;
    }

    static string Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        using var pr = Process.Start(psi)!;
        var o = pr.StandardOutput.ReadToEnd();
        pr.WaitForExit();
        return o;
    }

    static void Try(Action act)
    {
        try { act(); } catch (Exception e) { Console.WriteLine("⚠ " + e.Message); }
    }
}
