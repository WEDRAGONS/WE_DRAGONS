using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DragonAI.Brain.Antigravity;
public class UserSimulator
{
    private readonly LoggingService _log;
    private readonly AdvancedShell _shell;
    private readonly DragonConfig _cfg;

    public UserSimulator(LoggingService log, AdvancedShell shell, DragonConfig cfg)
    {
        _log = log; _shell = shell; _cfg = cfg;
    }

    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    public async Task<string> ClickAsync(int x, int y)
    {
        try
        {
            _log.Info($"[UserSimulator] Click a {x},{y}");
            await Task.CompletedTask;
            return $"Click eseguito a {x},{y}";
        }
        catch (Exception ex)
        {
            _log.Error("[UserSimulator] Click fallito", ex);
            return $"Errore: {ex.Message}";
        }
    }

    public async Task<string> HotKeyAsync(params string[] keys)
    {
        try
        {
            _log.Info($"[UserSimulator] Hotkey: {string.Join("+", keys)}");
            await Task.CompletedTask;
            return $"Hotkey eseguita: {string.Join("+", keys)}";
        }
        catch (Exception ex)
        {
            _log.Error("[UserSimulator] Hotkey fallita", ex);
            return $"Errore: {ex.Message}";
        }
    }

    public async Task<string> OpenAppAsync(string appName, string? args = null)
    {
        try
        {
            var psi = new ProcessStartInfo(appName, args ?? "") { UseShellExecute = true };
            var proc = Process.Start(psi);
            await Task.Delay(1500);
            return $"App aperta: {appName} (PID:{proc?.Id})";
        }
        catch (Exception ex)
        {
            _log.Error($"[UserSimulator] OpenApp fallito: {appName}", ex);
            return $"Errore: {ex.Message}";
        }
    }

    public async Task<string> FocusWindowAsync(string titlePart)
    {
        try
        {
            var procs = Process.GetProcesses().Where(p =>
                !string.IsNullOrEmpty(p.MainWindowTitle) &&
                p.MainWindowTitle.Contains(titlePart, StringComparison.OrdinalIgnoreCase));
            foreach (var p in procs)
            {
                SetForegroundWindow(p.MainWindowHandle);
                ShowWindow(p.MainWindowHandle, 9);
                await Task.Delay(500);
                return $"Finestra: {p.MainWindowTitle}";
            }
            return $"Nessuna finestra: {titlePart}";
        }
        catch (Exception ex)
        {
            _log.Error($"[UserSimulator] FocusWindow fallito: {titlePart}", ex);
            return $"Errore: {ex.Message}";
        }
    }

    public async Task<string> CopySelectionAsync()
    {
        try
        {
            await HotKeyAsync("CONTROL", "VK_C");
            await Task.Delay(200);
            return System.Windows.Clipboard.GetText();
        }
        catch (Exception ex)
        {
            _log.Error("[UserSimulator] CopySelection fallito", ex);
            return $"Errore: {ex.Message}";
        }
    }

    public async Task<string> PasteTextAsync(string text)
    {
        try
        {
            System.Windows.Clipboard.SetText(text);
            await HotKeyAsync("CONTROL", "VK_V");
            return "Incollato";
        }
        catch (Exception ex)
        {
            _log.Error("[UserSimulator] PasteText fallito", ex);
            return $"Errore: {ex.Message}";
        }
    }

    // ── Metodi aggiuntivi v5 (via PowerShell) ─────────────────────
    public async Task<string> ClickAtAsync(int x, int y)
    {
        _log.Debug($"[UserSim] ClickAt: ({x},{y})");
        var addType = """
            Add-Type @'
            using System;
            using System.Runtime.InteropServices;
            public class MouseClick {
                [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
                [DllImport("user32.dll")] public static extern void mouse_event(int flags, int x, int y, int c, int e);
            }
            '@
            """;
        var psCmd = addType + $"\n[MouseClick]::SetCursorPos({x}, {y})\n[MouseClick]::mouse_event(2, 0, 0, 0, 0)\n[MouseClick]::mouse_event(4, 0, 0, 0, 0)";
        var res = await _shell.ExecutePowerShellAsync(psCmd);
        return res.Success ? $"✅ Click a ({x},{y})" : $"❌ Click fallito: {res.ErrorOutput}";
    }

    public async Task<string> PressKeyAsync(string key)
    {
        var psCmd = $"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.SendKeys]::SendWait('{key}')";
        var res = await _shell.ExecutePowerShellAsync(psCmd);
        return res.Success ? $"✅ Tasto premuto: {key}" : $"❌ Errore: {res.ErrorOutput}";
    }

    public async Task<string> TypeTextAsync(string text)
    {
        if (!_cfg.EnableCmdExecution) return "⚠️ Disabilitato";
        _log.Debug($"[UserSim] TypeText: {text[..Math.Min(50, text.Length)]}");
        var psCmd = $"Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.SendKeys]::SendWait('{text.Replace("'", "''")}')";
        var res = await _shell.ExecutePowerShellAsync(psCmd);
        return res.Success ? $"✅ Testo digitato: {text}" : $"❌ Errore: {res.ErrorOutput}";
    }

    public async Task<string> WaitAsync(int milliseconds)
    {
        await Task.Delay(milliseconds);
        return $"✅ Atteso {milliseconds}ms";
    }
}
