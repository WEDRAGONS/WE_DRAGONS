using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DragonAI.Brain.Antigravity;
// ═══════════════════════════════════════════════════════════════════════════
//  PUNTO 2 — Funzioni interne "fai-tutto": Dragon agisce come un VERO utente.
//  Controllo reale e completo del PC (Windows x64) via Win32 + .NET:
//  mouse, tastiera, finestre, clipboard, schermo/pixel, media, processi, file.
//  Comando = prima parola (verbo) + resto. Usa "caps" per la lista completa.
// ═══════════════════════════════════════════════════════════════════════════
public class DesktopAutomation
{
    private readonly LoggingService _log;
    public DesktopAutomation(LoggingService log) { _log = log; }

    public async Task<string> ExecuteAsync(string command)
    {
        command = (command ?? "").Trim();
        if (string.IsNullOrWhiteSpace(command)) return "Comando desktop vuoto";
        var sp = command.IndexOf(' ');
        var verb = (sp < 0 ? command : command[..sp]).ToLowerInvariant();
        var rest = sp < 0 ? "" : command[(sp + 1)..].Trim();
        try
        {
            switch (verb)
            {
                // ── MOUSE ──
                case "move": case "moveto": return Move(rest);
                case "click": case "leftclick": return Click(rest, MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP);
                case "rightclick": case "rclick": return Click(rest, MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP);
                case "middleclick": case "mclick": return Click(rest, MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP);
                case "doubleclick": case "dblclick": return DoubleClick(rest);
                case "drag": return Drag(rest);
                case "scroll": return Scroll(rest, false);
                case "hscroll": return Scroll(rest, true);
                case "mousepos": case "cursorpos": return MousePos();

                // ── TASTIERA ──
                case "type": case "text": case "write": return TypeText(rest);
                case "key": case "press": case "hotkey": return PressKeys(rest);
                case "keydown": return KeyUpDown(rest, false);
                case "keyup": return KeyUpDown(rest, true);

                // ── FINESTRE ──
                case "focus": case "activate": return FocusWindow(rest);
                case "minimize": case "min": return WinShow(rest, SW_MINIMIZE);
                case "maximize": case "max": return WinShow(rest, SW_MAXIMIZE);
                case "restore": return WinShow(rest, SW_RESTORE);
                case "hidewindow": return WinShow(rest, SW_HIDE);
                case "showwindow": return WinShow(rest, SW_SHOW);
                case "closewindow": case "close": return CloseWindow(rest);
                case "movewindow": return MoveWindow(rest);
                case "resizewindow": return ResizeWindow(rest);
                case "listwindows": case "windows": return ListWindows();
                case "foreground": case "activewindow": return Foreground();
                case "topmost": case "alwaysontop": return TopMost(rest, true);
                case "untopmost": return TopMost(rest, false);

                // ── CLIPBOARD ──
                case "clipget": case "getclip": return ClipGet();
                case "clipset": case "setclip": return ClipSet(rest);
                case "clipclear": return ClipClear();

                // ── SCHERMO / PIXEL ──
                case "screen": case "size": return ScreenSize();
                case "pixel": case "color": return Pixel(rest);
                case "monitors": case "displays": return Monitors();

                // ── MEDIA / SISTEMA ──
                case "volup": return Media(VK_VOLUME_UP, "volume su");
                case "voldown": return Media(VK_VOLUME_DOWN, "volume giu");
                case "mute": return Media(VK_VOLUME_MUTE, "muto");
                case "play": case "pause": case "mediaplay": return Media(VK_MEDIA_PLAY_PAUSE, "play/pausa");
                case "next": case "medianext": return Media(VK_MEDIA_NEXT_TRACK, "traccia successiva");
                case "prev": case "mediaprev": return Media(VK_MEDIA_PREV_TRACK, "traccia precedente");
                case "stopmedia": return Media(VK_MEDIA_STOP, "stop media");
                case "lock": case "lockscreen": return LockWorkStation() ? "Workstation bloccata" : "Lock non riuscito";
                case "messagebox": case "msgbox": case "alert": return MsgBox(rest);
                case "beep": Console.Beep(800, 200); return "Beep";

                // ── APP / PROCESSI ──
                case "launch": case "start": case "run": return await LaunchAsync(rest);
                case "open": return await OpenAsync(rest);
                case "explorer": case "reveal": return Explorer(rest);
                case "proclist": case "processes": return ProcList();
                case "prockill": case "kill": return ProcKill(rest);
                case "procrunning": case "isrunning": return ProcRunning(rest);

                // ── FILE ──
                case "filewrite": case "writefile": return FileWrite(rest);
                case "fileread": case "readfile": return FileRead(rest);
                case "fileappend": return FileAppend(rest);
                case "filedelete": case "del": return FileDelete(rest);
                case "filecopy": case "copy": return FileCopy(rest);
                case "filemove": case "movefile": return FileMove(rest);
                case "fileexists": return File.Exists(rest) || Directory.Exists(rest) ? "Esiste" : "Non esiste";
                case "mkdir": case "makedir": Directory.CreateDirectory(rest); return $"Cartella creata: {rest}";
                case "listdir": case "ls": case "dir": return ListDir(rest);

                // ── TIMING / INFO ──
                case "wait": case "sleep": case "delay": return await WaitAsync(rest);
                case "caps": case "help": case "capabilities": return Caps();

                // ── CONTROLLO DI SISTEMA AVANZATO (vero utente, pieno controllo PC) ──
                case "shutdown": case "spegni": return RunExe("shutdown", "/s /t 0");
                case "restart": case "reboot": case "riavvia": return RunExe("shutdown", "/r /t 0");
                case "logoff": case "disconnetti": return RunExe("shutdown", "/l");
                case "hibernate": case "iberna": return RunExe("shutdown", "/h");
                case "sleepwin": case "sospendi": return RunExe("rundll32.exe", "powrprof.dll,SetSuspendState 0,1,0");
                case "envget": return Environment.GetEnvironmentVariable(rest) ?? "(variabile non impostata)";
                case "envset": { var ev = rest.Split("|||", 2); if (ev.Length == 2) { Environment.SetEnvironmentVariable(ev[0].Trim(), ev[1]); return $"Variabile {ev[0].Trim()} impostata"; } return "Uso: envset NOME|||VALORE"; }
                case "envlist": return string.Join("\n", Environment.GetEnvironmentVariables().Keys.Cast<object>().Select(k => k?.ToString() ?? ""));
                case "service": case "servizio": { var sv = rest.Split(' ', 2); if (sv.Length < 2) return "Uso: service start|stop|query NOME"; var act = sv[0].ToLowerInvariant(); var nm = sv[1].Trim(); return act switch { "start" => RunExe("net", $"start \"{nm}\""), "stop" => RunExe("net", $"stop \"{nm}\""), _ => RunExe("sc", $"query \"{nm}\"") }; }
                case "runadmin": case "admin": { try { Process.Start(new ProcessStartInfo(rest) { UseShellExecute = true, Verb = "runas" }); return $"Avviato come amministratore: {rest}"; } catch (Exception ex) { return "Errore: " + ex.Message; } }
                case "tasklist": case "processi2": return RunExe("tasklist", "");
                case "ipconfig": case "network": case "rete": return RunExe("ipconfig", "/all");
                case "ping": return RunExe("ping", $"-n 2 {rest}");
                case "setwallpaper": case "sfondo": return SetWallpaper(rest);
                case "regget": { var rg = rest.Split("|||", 2); if (rg.Length == 2) return RunExe("reg", $"query \"{rg[0].Trim()}\" /v \"{rg[1].Trim()}\""); return RunExe("reg", $"query \"{rest.Trim()}\""); }
                case "regset": { var rs = rest.Split("|||"); if (rs.Length >= 3) return RunExe("reg", $"add \"{rs[0].Trim()}\" /v \"{rs[1].Trim()}\" /d \"{rs[2].Trim()}\" /f"); return "Uso: regset CHIAVE|||NOME|||VALORE"; }
                default: return $"Comando desktop sconosciuto: '{verb}'. Usa 'caps' per la lista completa.";
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"[Desktop] '{verb}' errore: {ex.Message}");
            throw; // l'AgentLoop lo tratta come ostacolo e scavalca (punto 1)
        }
    }

    // ════════════════════ MOUSE ════════════════════
    private string Move(string a) { var (x, y, ok) = XY(a); if (!ok) return "Formato: move X Y"; SetCursorPos(x, y); return $"Mouse a ({x},{y})"; }

    private string Click(string a, uint down, uint up)
    {
        var (x, y, ok) = XY(a); if (ok) SetCursorPos(x, y);
        mouse_event(down, 0, 0, 0, 0); mouse_event(up, 0, 0, 0, 0);
        return ok ? $"Click a ({x},{y})" : "Click eseguito";
    }

    private string DoubleClick(string a)
    {
        var (x, y, ok) = XY(a); if (ok) SetCursorPos(x, y);
        for (int i = 0; i < 2; i++) { mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0); mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0); }
        return ok ? $"Doppio click a ({x},{y})" : "Doppio click";
    }

    private string Drag(string a)
    {
        var p = a.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 4 || !int.TryParse(p[0], out var x1) || !int.TryParse(p[1], out var y1)
            || !int.TryParse(p[2], out var x2) || !int.TryParse(p[3], out var y2))
            return "Formato: drag X1 Y1 X2 Y2";
        SetCursorPos(x1, y1);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
        for (int i = 1; i <= 10; i++) { SetCursorPos(x1 + (x2 - x1) * i / 10, y1 + (y2 - y1) * i / 10); Thread.Sleep(15); }
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
        return $"Trascinato da ({x1},{y1}) a ({x2},{y2})";
    }

    private string Scroll(string a, bool horizontal)
    {
        if (!int.TryParse(a.Trim(), out var n)) n = horizontal ? 1 : -1;
        mouse_event(horizontal ? MOUSEEVENTF_HWHEEL : MOUSEEVENTF_WHEEL, 0, 0, unchecked((uint)(n * 120)), 0);
        return $"Scroll {(horizontal ? "orizzontale" : "verticale")} {n}";
    }

    private string MousePos() { GetCursorPos(out var pt); return $"Mouse a ({pt.X},{pt.Y})"; }

    // ════════════════════ TASTIERA ════════════════════
    private string TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return "Niente da digitare";
        var inputs = new List<INPUT>(text.Length * 2);
        foreach (var ch in text) { inputs.Add(KeyUnicode(ch, false)); inputs.Add(KeyUnicode(ch, true)); }
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        return $"Digitato: \"{(text.Length > 40 ? text[..40] + "..." : text)}\"";
    }

    private string PressKeys(string combo)
    {
        if (string.IsNullOrWhiteSpace(combo)) return "Nessun tasto";
        var keys = combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var vks = keys.Select(MapVk).Where(v => v != 0).ToList();
        if (vks.Count == 0) return $"Tasto non riconosciuto: {combo}";
        foreach (var v in vks) keybd_event(v, 0, 0, 0);
        for (int i = vks.Count - 1; i >= 0; i--) keybd_event(vks[i], 0, KEYEVENTF_KEYUP, 0);
        return $"Premuto: {combo}";
    }

    private string KeyUpDown(string key, bool up)
    {
        var vk = MapVk(key.Trim());
        if (vk == 0) return $"Tasto non riconosciuto: {key}";
        keybd_event(vk, 0, up ? KEYEVENTF_KEYUP : 0, 0);
        return $"Tasto {(up ? "rilasciato" : "premuto e tenuto")}: {key}";
    }

    // ════════════════════ FINESTRE ════════════════════
    private string FocusWindow(string title)
    {
        var h = FindWindowByTitle(title);
        if (h == IntPtr.Zero) return $"Finestra non trovata: {title}";
        ShowWindow(h, SW_RESTORE); SetForegroundWindow(h);
        return $"Finestra in primo piano: {title}";
    }

    private string WinShow(string title, int cmd)
    {
        var h = FindWindowByTitle(title);
        if (h == IntPtr.Zero) return $"Finestra non trovata: {title}";
        ShowWindow(h, cmd);
        return $"Finestra '{title}' -> {cmd switch { SW_MINIMIZE => "minimizzata", SW_MAXIMIZE => "massimizzata", SW_RESTORE => "ripristinata", SW_HIDE => "nascosta", _ => "ok" }}";
    }

    private string CloseWindow(string title)
    {
        var h = FindWindowByTitle(title);
        if (h == IntPtr.Zero) return $"Finestra non trovata: {title}";
        PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        return $"Finestra chiusa: {title}";
    }

    private string MoveWindow(string rest)
    {
        var p = rest.Split("|||");
        if (p.Length < 3 || !int.TryParse(p[1], out var x) || !int.TryParse(p[2], out var y))
            return "Formato: movewindow Titolo|||X|||Y";
        var h = FindWindowByTitle(p[0].Trim());
        if (h == IntPtr.Zero) return $"Finestra non trovata: {p[0]}";
        SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER);
        return $"Finestra '{p[0].Trim()}' spostata a ({x},{y})";
    }

    private string ResizeWindow(string rest)
    {
        var p = rest.Split("|||");
        if (p.Length < 3 || !int.TryParse(p[1], out var w) || !int.TryParse(p[2], out var hh))
            return "Formato: resizewindow Titolo|||W|||H";
        var h = FindWindowByTitle(p[0].Trim());
        if (h == IntPtr.Zero) return $"Finestra non trovata: {p[0]}";
        SetWindowPos(h, IntPtr.Zero, 0, 0, w, hh, SWP_NOMOVE | SWP_NOZORDER);
        return $"Finestra '{p[0].Trim()}' ridimensionata a {w}x{hh}";
    }

    private string TopMost(string title, bool on)
    {
        var h = FindWindowByTitle(title);
        if (h == IntPtr.Zero) return $"Finestra non trovata: {title}";
        SetWindowPos(h, on ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE);
        return $"Finestra '{title}' {(on ? "sempre in primo piano" : "primo piano normale")}";
    }

    private string Foreground()
    {
        var h = GetForegroundWindow();
        var sb = new StringBuilder(512);
        GetWindowText(h, sb, sb.Capacity);
        return $"Finestra attiva: {sb}";
    }

    private string ListWindows()
    {
        var sb = new StringBuilder("Finestre aperte:\n");
        EnumWindows((h, l) =>
        {
            if (IsWindowVisible(h))
            {
                int len = GetWindowTextLength(h);
                if (len > 0)
                {
                    var t = new StringBuilder(len + 1);
                    GetWindowText(h, t, t.Capacity);
                    if (t.Length > 0) sb.AppendLine("• " + t);
                }
            }
            return true;
        }, IntPtr.Zero);
        return sb.ToString().Trim();
    }

    // ════════════════════ CLIPBOARD ════════════════════
    private static string ClipGet()
    {
        string r = "";
        RunOnUi(() => { if (System.Windows.Clipboard.ContainsText()) r = System.Windows.Clipboard.GetText(); });
        return string.IsNullOrEmpty(r) ? "(clipboard vuota)" : r;
    }
    private static string ClipSet(string text) { RunOnUi(() => System.Windows.Clipboard.SetText(text ?? "")); return "Clipboard impostata"; }
    private static string ClipClear() { RunOnUi(() => System.Windows.Clipboard.Clear()); return "Clipboard svuotata"; }

    // ════════════════════ SCHERMO / PIXEL ════════════════════
    private string ScreenSize() => $"Schermo primario: {GetSystemMetrics(SM_CXSCREEN)}x{GetSystemMetrics(SM_CYSCREEN)}";

    private string Pixel(string a)
    {
        var (x, y, ok) = XY(a);
        if (!ok) return "Formato: pixel X Y";
        var hdc = GetDC(IntPtr.Zero);
        uint c = GetPixel(hdc, x, y);
        ReleaseDC(IntPtr.Zero, hdc);
        int r = (int)(c & 0xFF), g = (int)((c >> 8) & 0xFF), b = (int)((c >> 16) & 0xFF);
        return $"Pixel ({x},{y}): RGB({r},{g},{b}) #{r:X2}{g:X2}{b:X2}";
    }

    private string Monitors()
        => $"Monitor: {GetSystemMetrics(SM_CMONITORS)} | Area virtuale: {GetSystemMetrics(SM_CXVIRTUALSCREEN)}x{GetSystemMetrics(SM_CYVIRTUALSCREEN)} da ({GetSystemMetrics(SM_XVIRTUALSCREEN)},{GetSystemMetrics(SM_YVIRTUALSCREEN)})";

    // ════════════════════ MEDIA / SISTEMA ════════════════════
    private string Media(byte vk, string label)
    {
        keybd_event(vk, 0, 0, 0);
        keybd_event(vk, 0, KEYEVENTF_KEYUP, 0);
        return $"Media: {label}";
    }

    private string MsgBox(string text)
    {
        RunOnUi(() => System.Windows.MessageBox.Show(text, "Dragon AI"));
        return "MessageBox mostrato";
    }

    // ════════════════════ APP / PROCESSI ════════════════════
    private async Task<string> LaunchAsync(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return "Niente da avviare";
        var parts = target.Split("|||", 2);
        var psi = new ProcessStartInfo(parts[0].Trim()) { UseShellExecute = true };
        if (parts.Length > 1) psi.Arguments = parts[1];
        var p = Process.Start(psi);
        await Task.Delay(300);
        return $"Avviato: {parts[0].Trim()} (PID:{p?.Id})";
    }

    private async Task<string> OpenAsync(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return "Niente da aprire";
        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        await Task.Delay(200);
        return $"Aperto: {target}";
    }

    private string Explorer(string path)
    {
        if (File.Exists(path)) Process.Start("explorer.exe", $"/select,\"{path}\"");
        else Process.Start("explorer.exe", $"\"{path}\"");
        return $"Explorer: {path}";
    }

    private string ProcList()
    {
        var names = Process.GetProcesses().Select(p => p.ProcessName).Distinct().OrderBy(n => n).Take(60);
        return "Processi attivi:\n" + string.Join(", ", names);
    }

    private string ProcKill(string name)
    {
        name = name.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        var procs = int.TryParse(name, out var pid)
            ? new[] { Process.GetProcessById(pid) }
            : Process.GetProcessesByName(name);
        int n = 0;
        foreach (var p in procs) { try { p.Kill(); n++; } catch { } }
        return n > 0 ? $"Terminati {n} processi: {name}" : $"Nessun processo: {name}";
    }

    private string ProcRunning(string name)
    {
        name = name.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase);
        return Process.GetProcessesByName(name).Any() ? $"In esecuzione: {name}" : $"Non in esecuzione: {name}";
    }

    // ════════════════════ FILE ════════════════════
    private string FileWrite(string rest)
    {
        var p = rest.Split("|||", 2);
        if (p.Length < 2) return "Formato: filewrite path|||contenuto";
        File.WriteAllText(p[0].Trim(), p[1]);
        return $"Scritto: {p[0].Trim()} ({p[1].Length} char)";
    }
    private string FileAppend(string rest)
    {
        var p = rest.Split("|||", 2);
        if (p.Length < 2) return "Formato: fileappend path|||contenuto";
        File.AppendAllText(p[0].Trim(), p[1]);
        return $"Aggiunto a: {p[0].Trim()}";
    }
    private string FileRead(string path)
    {
        if (!File.Exists(path)) return $"File non trovato: {path}";
        var t = File.ReadAllText(path);
        return t.Length > 4000 ? t[..4000] + "\n...(troncato)" : t;
    }
    private string FileDelete(string path)
    {
        if (File.Exists(path)) { File.Delete(path); return $"File eliminato: {path}"; }
        if (Directory.Exists(path)) { Directory.Delete(path, true); return $"Cartella eliminata: {path}"; }
        return $"Non trovato: {path}";
    }
    private string FileCopy(string rest)
    {
        var p = rest.Split("|||", 2);
        if (p.Length < 2) return "Formato: filecopy src|||dst";
        File.Copy(p[0].Trim(), p[1].Trim(), true);
        return $"Copiato {p[0].Trim()} -> {p[1].Trim()}";
    }
    private string FileMove(string rest)
    {
        var p = rest.Split("|||", 2);
        if (p.Length < 2) return "Formato: filemove src|||dst";
        File.Move(p[0].Trim(), p[1].Trim(), true);
        return $"Spostato {p[0].Trim()} -> {p[1].Trim()}";
    }
    private string ListDir(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) path = Directory.GetCurrentDirectory();
        if (!Directory.Exists(path)) return $"Cartella non trovata: {path}";
        var entries = Directory.GetDirectories(path).Select(d => (Path.GetFileName(d) ?? "") + "/")
            .Concat(Directory.GetFiles(path).Select(f => Path.GetFileName(f) ?? ""));
        return $"Contenuto di {path}:\n" + string.Join("\n", entries.Take(100));
    }

    // ════════════════════ TIMING ════════════════════
    private async Task<string> WaitAsync(string a)
    {
        if (!int.TryParse(a.Trim(), out var ms)) ms = 1000;
        await Task.Delay(ms);
        return $"Atteso {ms}ms";
    }

    // Esegue un eseguibile e cattura l'output (per i comandi di sistema avanzati).
    private static string RunExe(string exe, string args)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            using var pr = Process.Start(psi)!;
            string o = pr.StandardOutput.ReadToEnd();
            string e = pr.StandardError.ReadToEnd();
            pr.WaitForExit(8000);
            if (!string.IsNullOrWhiteSpace(o)) return o.Trim();
            return string.IsNullOrWhiteSpace(e) ? "(eseguito)" : e.Trim();
        }
        catch (Exception ex) { return "Errore: " + ex.Message; }
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern bool SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);
    private static string SetWallpaper(string path)
    {
        try { SystemParametersInfo(20, 0, path, 3); return "Sfondo desktop impostato: " + path; }
        catch (Exception ex) { return "Errore: " + ex.Message; }
    }


    private static string Caps() =>
        "MOUSE: move/click/rightclick/middleclick/doubleclick/drag/scroll/hscroll/mousepos | " +
        "TASTIERA: type/key/keydown/keyup | " +
        "FINESTRE: focus/minimize/maximize/restore/closewindow/movewindow/resizewindow/listwindows/foreground/topmost | " +
        "CLIPBOARD: clipget/clipset/clipclear | " +
        "SCHERMO: screen/pixel/monitors | " +
        "MEDIA/SISTEMA: volup/voldown/mute/play/next/prev/lock/messagebox/beep | " +
        "APP/PROCESSI: launch/open/explorer/proclist/prockill/procrunning | " +
        "FILE: filewrite/fileread/fileappend/filedelete/filecopy/filemove/fileexists/mkdir/listdir | " +
        "ALTRO: wait/caps";

    // ════════════════════ HELPER ════════════════════
    private static (int x, int y, bool ok) XY(string a)
    {
        var p = a.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (p.Length >= 2 && int.TryParse(p[0], out var x) && int.TryParse(p[1], out var y)) return (x, y, true);
        return (0, 0, false);
    }

    private static void RunOnUi(Action a)
    {
        var app = System.Windows.Application.Current;
        if (app?.Dispatcher != null && !app.Dispatcher.CheckAccess()) app.Dispatcher.Invoke(a);
        else a();
    }

    private static IntPtr FindWindowByTitle(string titlePart)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            if (!IsWindowVisible(h)) return true;
            int len = GetWindowTextLength(h);
            if (len <= 0) return true;
            var t = new StringBuilder(len + 1);
            GetWindowText(h, t, t.Capacity);
            if (t.ToString().Contains(titlePart, StringComparison.OrdinalIgnoreCase)) { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }

    private static INPUT KeyUnicode(char ch, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        U = new InputUnion { ki = new KEYBDINPUT { wVk = 0, wScan = ch, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0), time = 0, dwExtraInfo = IntPtr.Zero } }
    };

    private static byte MapVk(string key) => key.ToLowerInvariant() switch
    {
        "enter" or "return" => 0x0D, "tab" => 0x09, "esc" or "escape" => 0x1B, "space" => 0x20,
        "backspace" or "back" => 0x08, "delete" or "del" => 0x2E, "insert" or "ins" => 0x2D,
        "up" => 0x26, "down" => 0x28, "left" => 0x25, "right" => 0x27,
        "home" => 0x24, "end" => 0x23, "pageup" or "pgup" => 0x21, "pagedown" or "pgdn" => 0x22,
        "ctrl" or "control" => 0x11, "alt" => 0x12, "shift" => 0x10, "win" or "windows" => 0x5B,
        "capslock" => 0x14, "printscreen" or "prtsc" => 0x2C,
        "f1" => 0x70, "f2" => 0x71, "f3" => 0x72, "f4" => 0x73, "f5" => 0x74, "f6" => 0x75,
        "f7" => 0x76, "f8" => 0x77, "f9" => 0x78, "f10" => 0x79, "f11" => 0x7A, "f12" => 0x7B,
        _ when key.Length == 1 => (byte)char.ToUpperInvariant(key[0]),
        _ => 0
    };

    // ════════════════════ WIN32 ════════════════════
    private const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020, MOUSEEVENTF_MIDDLEUP = 0x0040;
    private const uint MOUSEEVENTF_WHEEL = 0x0800, MOUSEEVENTF_HWHEEL = 0x1000;
    private const int SW_HIDE = 0, SW_SHOW = 5, SW_MINIMIZE = 6, SW_MAXIMIZE = 3, SW_RESTORE = 9;
    private const int SM_CXSCREEN = 0, SM_CYSCREEN = 1, SM_CMONITORS = 80;
    private const int SM_XVIRTUALSCREEN = 76, SM_YVIRTUALSCREEN = 77, SM_CXVIRTUALSCREEN = 78, SM_CYVIRTUALSCREEN = 79;
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004;
    private const uint WM_CLOSE = 0x0010;
    private static readonly IntPtr HWND_TOPMOST = new(-1), HWND_NOTOPMOST = new(-2);
    private const byte VK_VOLUME_MUTE = 0xAD, VK_VOLUME_DOWN = 0xAE, VK_VOLUME_UP = 0xAF;
    private const byte VK_MEDIA_NEXT_TRACK = 0xB0, VK_MEDIA_PREV_TRACK = 0xB1, VK_MEDIA_STOP = 0xB2, VK_MEDIA_PLAY_PAUSE = 0xB3;

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, int dwExtraInfo);
    [DllImport("user32.dll")] private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool LockWorkStation();
    [DllImport("user32.dll")] private static extern IntPtr PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr hdc, int x, int y);

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public InputUnion U; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct HARDWAREINPUT { public uint uMsg; public ushort wParamL; public ushort wParamH; }
}
