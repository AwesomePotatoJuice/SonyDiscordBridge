using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

internal readonly record struct GestureShortcut(uint Modifiers, uint Key)
{
    internal int StoredValue => (int)(Modifiers << 16 | Key);
    internal static bool TryTake(Keys data, out GestureShortcut shortcut)
    {
        uint mods = 0;
        if ((data & Keys.Alt) != 0) mods |= 1;
        if ((data & Keys.Control) != 0) mods |= 2;
        if ((data & Keys.Shift) != 0) mods |= 4;
        shortcut = new(mods, (uint)(data & Keys.KeyCode));
        return shortcut.IsValid;
    }

    internal static GestureShortcut FromStored(int stored) => new((uint)stored >> 16, (uint)stored & 0xffffu);

    internal bool IsValid
    {
        get
        {
            if (Modifiers is 0 or > 7) return false;
            var k = (Keys)Key;
            if (k is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9)
                return (Modifiers & 3) != 0; // Don't reserve uppercase typing.
            return k is >= Keys.F1 and <= Keys.F22 && k != Keys.F12;
        }
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if ((Modifiers & 2) != 0) parts.Add("Ctrl");
        if ((Modifiers & 1) != 0) parts.Add("Alt");
        if ((Modifiers & 4) != 0) parts.Add("Shift");
        parts.Add(Key is >= (uint)Keys.D0 and <= (uint)Keys.D9 ? (Key - (uint)Keys.D0).ToString() : ((Keys)Key).ToString());
        return string.Join("+", parts);
    }
}

internal sealed class GestureHotkey : NativeWindow, IDisposable
{
    private const string SettingsPath = @"Software\IndependentUtility\SonyDiscord";
    private const string ValueName = "GestureToggleHotkey";
    private const int FirstId = 71;
    private const int SecondId = 72;
    private const int HotkeyMessage = 0x0312;
    private const uint NoRepeat = 0x4000;
    private int registration;
    private GestureShortcut? active;
    internal GestureShortcut? Saved { get; private set; }
    internal bool Registered => registration != 0;
    internal event Action? Pressed;

    internal GestureHotkey() => CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE.

    internal void Restore()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
            if (key?.GetValue(ValueName) is int encoded)
            {
                var saved = GestureShortcut.FromStored(encoded);
                if (!saved.IsValid) return;
                Saved = saved;
                if (RegisterHotKey(Handle, FirstId, saved.Modifiers | NoRepeat, saved.Key))
                {
                    registration = FirstId;
                    active = saved;
                }
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            // The application still works if the profile settings can't be read.
        }
    }

    internal string? Save(GestureShortcut? requested)
    {
        if (requested is { } combo)
        {
            if (!combo.IsValid) return "Choose a valid shortcut.";
            if (active == combo) return null;
            int next = registration == FirstId ? SecondId : FirstId;
            if (!RegisterHotKey(Handle, next, combo.Modifiers | NoRepeat, combo.Key))
            {
                int errno = Marshal.GetLastWin32Error();
                return errno == 1409
                    ? "That shortcut is already in use. Try another."
                    : "Windows couldn't register that shortcut: " + new Win32Exception(errno).Message;
            }
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
                key.SetValue(ValueName, combo.StoredValue, RegistryValueKind.DWord);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                UnregisterHotKey(Handle, next);
                return "Couldn't save the shortcut. Your previous shortcut is unchanged.";
            }
            Release();
            registration = next;
            active = Saved = combo;
            return null;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return "Couldn't clear the shortcut.";
        }
        Release();
        Saved = null;
        return null;
    }

    private void Release()
    {
        if (registration != 0) UnregisterHotKey(Handle, registration);
        registration = 0;
        active = null;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotkeyMessage && registration != 0 && message.WParam.ToInt32() == registration)
        {
            Pressed?.Invoke();
            return;
        }
        base.WndProc(ref message);
    }

    public void Dispose()
    {
        if (Handle == IntPtr.Zero) return;
        Release();
        DestroyHandle();
    }

    private const uint probeKey = (uint)Keys.F22;

    // Probe Windows registration and the shortcut format without editing registry values.
    internal static bool Probe()
    {
        if (!GestureShortcut.TryTake(Keys.Control | Keys.Shift | Keys.F9, out var expected)
            || GestureShortcut.FromStored(expected.StoredValue) != expected
            || expected.ToString() != "Ctrl+Shift+F9"
            || GestureShortcut.TryTake(Keys.Control | Keys.F23, out _)
            || GestureShortcut.TryTake(Keys.Shift | Keys.A, out _)) return false;
        using var test = new GestureHotkey();
        for (uint key = probeKey; key >= (uint)Keys.F19; key--)
        {
            if (!RegisterHotKey(test.Handle, FirstId, 7 | NoRepeat, key)) continue;
            return UnregisterHotKey(test.Handle, FirstId);
        }
        return false;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}

internal sealed class ShortcutRecorder : Form
{
    private readonly Func<GestureShortcut?, string?> save;
    private readonly Label feedback = new() { MaximumSize = new Size(365, 0), AutoSize = true };

    internal ShortcutRecorder(Func<GestureShortcut?, string?> saveShortcut, GestureShortcut? current)
    {
        save = saveShortcut;
        Text = "Record gesture toggle";
        ClientSize = new Size(400, 145);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12) };
        Controls.Add(flow);
        flow.Controls.Add(new Label { Text = "Press a shortcut, e.g. Ctrl+Shift+F9.", AutoSize = true });
        feedback.Text = current is { } combo ? "Current: " + combo : "No shortcut set.";
        flow.Controls.Add(feedback);
        var row = new FlowLayoutPanel { AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        var clear = new Button { Text = "Clear", AutoSize = true, Enabled = current.HasValue };
        clear.Click += (_, _) => Submit(null);
        row.Controls.Add(clear);
        row.Controls.Add(cancel);
        flow.Controls.Add(row);
        CancelButton = cancel;
    }

    internal void KeepCurrent() => DialogResult = DialogResult.OK;

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (keyData is Keys.Escape or Keys.Tab or (Keys.Shift | Keys.Tab)) return base.ProcessCmdKey(ref message, keyData);
        var key = keyData & Keys.KeyCode;
        if (key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return true;
        if (GestureShortcut.TryTake(keyData, out var shortcut))
        {
            Submit(shortcut);
            return true;
        }
        if (keyData is Keys.Space or Keys.Enter) return base.ProcessCmdKey(ref message, keyData);
        feedback.Text = "Use Ctrl or Alt with a letter/number, or a modifier with a function key.";
        return true;
    }

    private void Submit(GestureShortcut? shortcut)
    {
        var error = save(shortcut);
        if (error is null) DialogResult = DialogResult.OK;
        else feedback.Text = error;
    }
}
