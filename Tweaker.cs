using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class Tweak {
    public string Page, Name; public bool On; public Action Run; public CheckBox Box;
}

class App : Form {
    internal static Color Red = Color.FromArgb(225, 6, 0);
    static readonly Color Black = Color.FromArgb(8, 8, 8), Dark = Color.FromArgb(26, 26, 26);
    static string Theme { get { return Path.Combine(Dir, "purple.txt"); } }
    const string CU = @"HKEY_CURRENT_USER\";
    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Dir = Path.Combine(Local, "FnTweakerExe");
    static readonly string BakFile = Path.Combine(Dir, "backup.txt");
    static readonly string IniBak = Path.Combine(Dir, "GameUserSettings.ini.bak");
    static readonly string Ini = Path.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");

    readonly List<Tweak> tweaks = new List<Tweak>();
    readonly Dictionary<string, string[]> bak = new Dictionary<string, string[]>();
    readonly Dictionary<string, string> gfx = new Dictionary<string, string>();
    readonly TextBox log = new TextBox();
    NumericUpDown fps;

    [STAThread] static void Main() { Application.EnableVisualStyles(); Application.Run(new App()); }

    App() {
        Directory.CreateDirectory(Dir);
        if (File.Exists(BakFile))
            foreach (string line in File.ReadAllLines(BakFile)) {
                string[] q = line.Split('\t');
                if (q.Length == 4) bak[q[0] + "\t" + q[1]] = new[] { q[2], q[3] };
            }
        if (File.Exists(Theme)) Red = Color.FromArgb(150, 60, 230);
        Text = "FN TWEAKER"; ClientSize = new Size(820, 640); BackColor = Black; ForeColor = Color.White;
        Font = new Font("Segoe UI", 10); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(new Panel { BackColor = Dark, Size = new Size(180, 640), Controls = {
            new Label { Text = "FN TWEAKER", Font = new Font("Impact", 20), ForeColor = Red, Location = new Point(10, 14), AutoSize = true } } });
        Define();
        string[] pages = { "Dashboard", "Fortnite", "Windows", "Network", "FPS Boost", "Debloat", "Services", "Startup", "Cleaner", "Restore", "Settings" };
        var panels = new List<Panel>(); var menu = new List<Button>();
        for (int i = 0; i < pages.Length; i++) {
            string page = pages[i];
            var panel = new Panel { Location = new Point(195, 10), Size = new Size(615, 450), Visible = i == 0, AutoScroll = true };
            panel.Controls.Add(new Label { Text = page, Font = new Font("Impact", 22), AutoSize = true });
            int y = 52;
            foreach (Tweak t in tweaks) {
                if (t.Page != page) continue;
                t.Box = new Toggle { Text = t.Name, Checked = t.On, Location = new Point(0, y), Size = new Size(590, 46) };
                panel.Controls.Add(t.Box); y += 52;
            }
            if (page == "Dashboard") {
                var info = new Label { Location = new Point(0, y), Size = new Size(590, 130), BackColor = Dark, Font = new Font("Segoe UI", 16), Padding = new Padding(15) };
                PerformanceCounter cpu = null;
                try { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); } catch (Exception) { }
                var timer = new Timer { Interval = 1000, Enabled = true };
                timer.Tick += delegate {
                    var m = new Mem { Length = 64 }; GlobalMemoryStatusEx(ref m);
                    info.Text = "CPU: " + (cpu == null ? "нет данных" : (int)cpu.NextValue() + "%") + "\nRAM: " + m.Load + "%\nПК включён: " + TimeSpan.FromMilliseconds((uint)Environment.TickCount).ToString(@"d\.hh\:mm");
                };
                panel.Controls.Add(info); y += 142;
                Act(panel, ref y, "Применить рекомендуемое", Apply);
            }
            if (page == "Fortnite") {
                panel.Controls.Add(new Label { Text = "Лимит FPS:", Location = new Point(0, y + 6), AutoSize = true });
                fps = new NumericUpDown { Minimum = 60, Maximum = 500, Value = 240, Location = new Point(100, y + 4), Width = 90, BackColor = Dark, ForeColor = Color.White };
                panel.Controls.Add(fps);
            }
            if (page == "Network") {
                Act(panel, ref y, "Проверить пинг (1.1.1.1)", delegate {
                    var r = new System.Net.NetworkInformation.Ping().Send("1.1.1.1", 2000);
                    Log("Пинг: " + (r.Status == System.Net.NetworkInformation.IPStatus.Success ? r.RoundtripTime + " мс" : "нет ответа"));
                });
                Act(panel, ref y, "Сбросить кэш DNS", delegate { Run("ipconfig", "/flushdns"); Log("Кэш DNS сброшен."); });
                Act(panel, ref y, "Настройки сети", delegate { Process.Start("ms-settings:network"); });
            }
            if (page == "Debloat") Act(panel, ref y, "Открыть список приложений для удаления", delegate { Process.Start("ms-settings:appsfeatures"); });
            if (page == "Services") Act(panel, ref y, "Открыть службы Windows", delegate { Process.Start("services.msc"); });
            if (page == "Startup") Act(panel, ref y, "Открыть автозагрузку", delegate { Process.Start("ms-settings:startupapps"); });
            if (page == "Cleaner") Act(panel, ref y, "Очистить временные файлы (без отката)", delegate { CleanTemp(); Log("Очищено."); });
            if (page == "Restore") {
                Act(panel, ref y, "Создать точку восстановления", delegate {
                    Log("Создаю, подождите...");
                    Run("powershell", "-NoProfile -Command \"try { Checkpoint-Computer -Description FnTweaker -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningAction Stop } catch { exit 1 }\"");
                    Log("Точка восстановления создана.");
                });
                Act(panel, ref y, "Отменить все твики", Undo);
            }
            if (page == "Settings") Act(panel, ref y, "Сменить цвет: красный / фиолетовый", delegate {
                if (File.Exists(Theme)) File.Delete(Theme); else File.WriteAllText(Theme, "");
                Application.Restart();
            });
            var b = Btn(page, 8, 62 + i * 51, 164, i == 0 ? Red : Dark);
            b.Height = 44; b.BringToFront();
            int n = i;
            b.Click += delegate {
                for (int k = 0; k < panels.Count; k++) { panels[k].Visible = k == n; menu[k].BackColor = k == n ? Red : Dark; }
            };
            panels.Add(panel); menu.Add(b); Controls.Add(panel);
        }
        Btn("ПРИМЕНИТЬ", 195, 470, 295, Red).Click += delegate { Apply(); };
        Btn("ОТКАТИТЬ", 505, 470, 295, Dark).Click += delegate { Undo(); };
        log.Multiline = true; log.ReadOnly = true; log.ScrollBars = ScrollBars.Vertical;
        log.BackColor = Dark; log.ForeColor = Color.White; log.BorderStyle = BorderStyle.None;
        log.Location = new Point(195, 530); log.Size = new Size(605, 100);
        Controls.Add(log);
        Log("Закройте Fortnite, включите нужные переключатели и нажмите «Применить».");
    }

    void Act(Panel panel, ref int y, string text, Action run) {
        var b = new Button { Text = text, Location = new Point(0, y), Size = new Size(590, 46), BackColor = Dark, FlatStyle = FlatStyle.Flat };
        b.FlatAppearance.BorderColor = Red;
        b.Click += delegate { try { run(); } catch (Exception e) { Log("Ошибка: " + text + ". " + e.Message); } };
        panel.Controls.Add(b); y += 52;
    }

    static void Run(string file, string args) {
        var p = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = false, CreateNoWindow = true });
        p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception("команда не выполнена (возможно, защита системы выключена)");
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct Mem { public uint Length, Load; public ulong A, B, C, D, E, F, G; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);

    Button Btn(string text, int x, int y, int w, Color back) {
        var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, 48), BackColor = back, FlatStyle = FlatStyle.Flat, Font = new Font("Impact", 13) };
        b.FlatAppearance.BorderColor = Red; b.FlatAppearance.BorderSize = 1;
        Controls.Add(b); return b;
    }

    void Add(string page, string name, bool on, Action run) {
        tweaks.Add(new Tweak { Page = page, Name = name, On = on, Run = run });
    }

    void Define() {
        Add("FPS Boost", "План питания «Высокая производительность»", true, Power);
        Add("Windows", "Отключить фоновую запись Xbox (Game DVR)", true, delegate {
            Set(CU + @"System\GameConfigStore", "GameDVR_Enabled", 0);
            Set(CU + @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
        });
        Add("FPS Boost", "Включить игровой режим Windows", true, delegate { Set(CU + @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1); });
        Add("Windows", "Отключить прозрачность Windows", true, delegate { Set(CU + @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0); });
        Add("FPS Boost", "Аппаратное планирование GPU (Windows 10 2004+)", false, delegate { Set(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2); });
        Add("FPS Boost", "Выключить оптимизацию полного экрана Fortnite", false, delegate {
            var d = new OpenFileDialog { Title = "Выберите FortniteClient-Win64-Shipping.exe (FortniteGame\\Binaries\\Win64)", Filter = "Fortnite|FortniteClient-Win64-Shipping.exe" };
            if (d.ShowDialog() != DialogResult.OK) throw new Exception("файл не выбран");
            Set(CU + @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", d.FileName, "~ DISABLEDXMAXIMIZEDWINDOWEDMODE");
        });
        Add("Windows", "Отключить акселерацию мыши", true, delegate {
            foreach (string n in new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" }) Set(CU + @"Control Panel\Mouse", n, "0");
        });
        Game("Выключить VSync", "bUseVSync=False");
        Game("Выключить размытие в движении и траву", "bMotionBlur=False", "bShowGrass=False");
        Game("Минимальные тени и эффекты", "sg.ShadowQuality=0", "sg.EffectsQuality=0", "sg.PostProcessQuality=0");
        Game("Минимальные текстуры, сглаживание и растительность", "sg.TextureQuality=0", "sg.AntiAliasingQuality=0", "sg.FoliageQuality=0");
        Game("Применить лимит FPS", "FrameRateLimit=");
    }

    void Game(string name, params string[] pairs) {
        Add("Fortnite", name, true, delegate {
            foreach (string s in pairs) {
                string[] p = s.Split('=');
                gfx[p[0]] = p[0] == "FrameRateLimit" ? (int)fps.Value + ".000000" : p[1];
            }
        });
    }

    void Set(string key, string name, object value) {
        string id = key + "\t" + name;
        if (!bak.ContainsKey(id)) {
            object old = Registry.GetValue(key, name, null);
            bak[id] = old == null ? new[] { "none", "" } : new[] { old is int ? "int" : "str", old.ToString() };
            Save();
        }
        Registry.SetValue(key, name, value);
    }

    void Save() {
        var lines = new List<string>();
        foreach (var p in bak) lines.Add(p.Key + "\t" + p.Value[0] + "\t" + p.Value[1]);
        File.WriteAllLines(BakFile, lines.ToArray());
    }

    static string PowerCfg(string args) {
        var p = Process.Start(new ProcessStartInfo("powercfg", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
        string o = p.StandardOutput.ReadToEnd(); p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception("план питания недоступен на этом ПК");
        return o;
    }

    void Power() {
        if (!bak.ContainsKey("power\t")) {
            string g = Regex.Match(PowerCfg("/getactivescheme"), "[0-9a-f-]{36}").Value;
            bak["power\t"] = new[] { "str", g }; Save();
        }
        PowerCfg("/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    }

    void CleanTemp() {
        var temp = new DirectoryInfo(Path.GetTempPath());
        foreach (var item in temp.GetFileSystemInfos()) {
            try {
                var d = item as DirectoryInfo;
                if (d != null) d.Delete(true); else item.Delete();
            } catch (Exception) { } // занятые файлы пропускаем
        }
    }

    static void CheckGame() {
        if (Process.GetProcessesByName("FortniteClient-Win64-Shipping").Length > 0) throw new Exception("сначала закройте игру");
    }

    void Apply() {
        gfx.Clear();
        foreach (Tweak t in tweaks) {
            if (!t.Box.Checked) continue;
            try { t.Run(); if (t.Page != "Fortnite") Log("Готово: " + t.Name); }
            catch (Exception e) { Log("Ошибка: " + t.Name + ". " + e.Message); }
        }
        if (gfx.Count > 0) {
            try {
                CheckGame();
                if (!File.Exists(Ini)) throw new Exception("нет файла настроек, запустите игру один раз");
                if (!File.Exists(IniBak)) File.Copy(Ini, IniBak);
                string text = File.ReadAllText(Ini);
                foreach (var p in gfx)
                    text = Regex.Replace(text, "(?m)^" + Regex.Escape(p.Key) + @"=[^\r\n]*", p.Key + "=" + p.Value);
                File.WriteAllText(Ini, text);
                Log("Настройки игры изменены.");
            } catch (Exception e) { Log("Ошибка настроек игры: " + e.Message); }
        }
        Log("Перезагрузите компьютер.");
    }

    void Undo() {
        bool ok = true;
        foreach (string id in new List<string>(bak.Keys)) {
            try {
                string[] p = id.Split('\t'), v = bak[id];
                if (p[0] == "power") PowerCfg("/setactive " + v[1]);
                else if (v[0] == "int") Registry.SetValue(p[0], p[1], int.Parse(v[1]));
                else if (v[0] == "str") Registry.SetValue(p[0], p[1], v[1]);
                else {
                    var root = p[0].StartsWith(CU) ? Registry.CurrentUser : Registry.LocalMachine;
                    using (var k = root.OpenSubKey(p[0].Substring(p[0].IndexOf('\\') + 1), true))
                        if (k != null) k.DeleteValue(p[1], false);
                }
                bak.Remove(id);
            } catch (Exception e) { ok = false; Log("Не удалось вернуть: " + e.Message); }
        }
        Save();
        if (File.Exists(IniBak)) {
            try { CheckGame(); File.Copy(IniBak, Ini, true); File.Delete(IniBak); }
            catch (Exception e) { ok = false; Log("Настройки игры не возвращены: " + e.Message); }
        }
        if (ok) Log("Всё возвращено. Перезагрузите компьютер.");
    }

    void Log(string s) { log.AppendText(s + "\r\n"); }
}

class Toggle : CheckBox {
    public Toggle() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); AutoSize = false; }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics; g.Clear(Color.FromArgb(26, 26, 26));
        TextRenderer.DrawText(g, Text, Font, new Point(14, 13), Color.White);
        using (var track = new SolidBrush(Checked ? App.Red : Color.FromArgb(70, 70, 70)))
            g.FillRectangle(track, Width - 62, 12, 46, 22);
        g.FillRectangle(Brushes.White, Width - (Checked ? 35 : 59), 15, 16, 16);
    }
}
