using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        _ = SetCurrentProcessExplicitAppUserModelID(MediaPlaybackRelay.AppId);
        using var appIcon = LoadIcon();
        if (args is ["--self-test"])
        {
            Task.Run(MediaPlaybackRelay.ProbeAsync).GetAwaiter().GetResult();
            using var w = new Form();
            _ = SystemMediaTransportControlsInterop.GetForWindow(w.Handle);
            using var small = new Icon(appIcon, SystemInformation.SmallIconSize);
            if (!GestureHotkey.Probe()) return 3;
            return small.Handle != IntPtr.Zero && Marshal.SizeOf<KeyInput>() == 40 ? 0 : 2;
        }
        using var mutex = new Mutex(true, @"Local\SonyDiscordMediaBridge", out var first);
        if (!first) return 0;
        ApplicationConfiguration.Initialize();
        using var bridge = new Bridge(appIcon);
        if (args is ["--startup"])
        {
            using var context = new ApplicationContext();
            bridge.FormClosed += (_, _) => context.ExitThread();
            bridge.StartInTray();
            Application.Run(context);
        }
        else
        {
            Application.Run(bridge);
        }
        return 0;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

    private static Icon LoadIcon()
    {
        using var stream = typeof(Program).Assembly.GetManifestResourceStream("SonyDiscord.AppIcon")
            ?? throw new InvalidOperationException("Application icon is missing.");
        return new Icon(stream);
    }
}
internal sealed class Bridge : Form
{
    private readonly Label status = new() { AutoSize = true, MaximumSize = new Size(410, 0), Text = "Off. Bind both keys in Discord before enabling." };
    private readonly Button enable = new() { Text = "Enable gestures", AutoSize = true };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
    private SystemMediaTransportControls? media;
    private ushort pending;
    private bool active;
    private readonly NotifyIcon tray = new() { Text = "Sony XM5 for Discord", Icon = null };
    private readonly ContextMenuStrip trayMenu = new();
    private readonly Icon smallIcon;
    private long previousTick, nextTick, playbackTick;
    private readonly MediaPlaybackRelay playback = new();
    private bool playbackInFlight;
    private readonly GestureHotkey gestureHotkey;
    private ShortcutRecorder? recorder;
    private readonly Label shortcutText = new() { AutoSize = true, Margin = new Padding(8, 8, 0, 0) };
    public Bridge(Icon appIcon)
    {
        Text = "Sony XM5 for Discord";
        Icon = appIcon;
        smallIcon = new Icon(appIcon, SystemInformation.SmallIconSize);
        tray.Icon = smallIcon;
        ClientSize = new Size(455, 245);
        gestureHotkey = new GestureHotkey();
        gestureHotkey.Pressed += HandleToggleShortcut;
        gestureHotkey.Restore();
        RefreshShortcutLabel();
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, Padding = new Padding(12), WrapContents = false };
        Controls.Add(flow);
        flow.Controls.Add(new Label { Text = "Previous > Toggle Mute (F23)\nNext > Toggle Deafen (F24)", AutoSize = true });
        var bindMute = new Button { Text = "Send F23 in 5 sec", AutoSize = true };
        var bindDeafen = new Button { Text = "Send F24 in 5 sec", AutoSize = true };
        var row = new FlowLayoutPanel { AutoSize = true };
        row.Controls.Add(bindMute); row.Controls.Add(bindDeafen);
        flow.Controls.Add(row);
        flow.Controls.Add(enable);
        var shortcutRow = new FlowLayoutPanel { AutoSize = true };
        var recordShortcut = new Button { Text = "Record toggle shortcut", AutoSize = true };
        recordShortcut.Click += (_, _) => RecordToggleShortcut();
        shortcutRow.Controls.Add(recordShortcut);
        shortcutRow.Controls.Add(shortcutText);
        flow.Controls.Add(shortcutRow);
        flow.Controls.Add(status);
        trayMenu.Items.Add("Open", null, (_, _) => OpenFromTray());
        var toggle = trayMenu.Items.Add("Enable gestures", null, (_, _) => {
            if (active) DisableBridge(); else EnableBridge();
        });
        trayMenu.Opening += (_, _) => toggle.Text = active ? "Disable gestures" : "Enable gestures";
        trayMenu.Items.Add("Exit", null, (_, _) => Close());
        tray.ContextMenuStrip = trayMenu;
        tray.MouseClick += (_, args) => { if (args.Button == MouseButtons.Left) OpenFromTray(); };
        Shown += (_, _) => tray.Visible = true;
        Resize += (_, _) => {
            if (Visible && WindowState == FormWindowState.Minimized) Hide();
        };
        bindMute.Click += (_, _) => Arm(0x86);
        bindDeafen.Click += (_, _) => Arm(0x87);
        enable.Click += (_, _) => { if (active) DisableBridge(); else EnableBridge(); };
        timer.Tick += (_, _) => {
            timer.Stop();
            var key = pending;
            pending = 0;
            status.Text = KeyInput.DiscordForeground()
                ? (KeyInput.Send(key) ? "Binding key sent." : "Windows rejected the key.")
                : "Canceled: Discord was not in the foreground.";
        };
    }
    internal void StartInTray()
    {
        tray.Visible = true;
        EnableBridge();
    }
    private void OpenFromTray()
    {
        if (trayMenu.Visible) trayMenu.Close();
        WindowState = FormWindowState.Normal;
        Show();
        ShowWindow(Handle, 9); // SW_RESTORE, including the first show after tray-only startup.
        BringToFront();
        if (!SetForegroundWindow(Handle))
        {
            // A user initiated this action; raise it once, without leaving it always-on-top.
            bool previous = TopMost;
            try { TopMost = true; Activate(); }
            finally { TopMost = previous; }
        }
    }
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
    private void RecordToggleShortcut()
    {
        using var dialog = new ShortcutRecorder(gestureHotkey.Save, gestureHotkey.Saved);
        recorder = dialog;
        try { _ = dialog.ShowDialog(this); }
        finally
        {
            recorder = null;
            RefreshShortcutLabel();
        }
    }

    private void RefreshShortcutLabel()
    {
        shortcutText.Text = gestureHotkey.Saved is { } combo
            ? (gestureHotkey.Registered ? combo.ToString() : combo + " (unavailable)")
            : "Not set";
    }

    private void HandleToggleShortcut()
    {
        if (recorder is { } dialog)
        {
            dialog.KeepCurrent(); // The current shortcut was pressed while recording it.
            return;
        }
        if (active) DisableBridge(); else EnableBridge();
    }

    private void Arm(ushort key)
    {
        if (active) DisableBridge();
        timer.Stop();
        pending = key;
        status.Text = "Switch to Discord and start recording the bind now.";
        timer.Start();
    }
    private void EnableBridge()
    {
        timer.Stop();
        try
        {
            if (media is null)
            {
                media = SystemMediaTransportControlsInterop.GetForWindow(Handle);
                media.ButtonPressed += MediaPressed;
            }
            media.IsPreviousEnabled = true;
            media.IsNextEnabled = true;
            media.IsPlayEnabled = true;
            media.IsPauseEnabled = true;
            media.DisplayUpdater.Type = MediaPlaybackType.Music;
            media.DisplayUpdater.MusicProperties.Title = MediaPlaybackRelay.BridgeTitle;
            media.DisplayUpdater.Update();
            media.IsEnabled = true;
            // Advertise the media controls without opening any audio stream.
            media.PlaybackStatus = MediaPlaybackStatus.Playing;
            active = true;
            enable.Text = "Disable gestures";
            status.Text = "On. Swipe for Discord; double-tap for music.";
        }
        catch (Exception ex)
        {
            DisableBridge();
            status.Text = "Windows could not register media controls: " + ex.Message;
        }
    }
    private void DisableBridge()
    {
        active = false;
        timer.Stop();
        if (media is not null)
        {
            try { media.PlaybackStatus = MediaPlaybackStatus.Closed; media.IsEnabled = false; }
            catch (COMException) { }
        }
        enable.Text = "Enable gestures";
        status.Text = "Off.";
    }
    private void MediaPressed(SystemMediaTransportControls sender, SystemMediaTransportControlsButtonPressedEventArgs args)
    {
        var button = args.Button;
        if (button is not (SystemMediaTransportControlsButton.Previous or SystemMediaTransportControlsButton.Next
                        or SystemMediaTransportControlsButton.Play or SystemMediaTransportControlsButton.Pause)) return;
        if (!IsHandleCreated || IsDisposed) return;
        try
        {
            BeginInvoke(() =>
            {
                if (!active) return;
                if (button is SystemMediaTransportControlsButton.Play or SystemMediaTransportControlsButton.Pause)
                {
                    _ = RelayPlayPauseAsync();
                    return;
                }
                var previous = button == SystemMediaTransportControlsButton.Previous;
                ref long last = ref (previous ? ref previousTick : ref nextTick);
                long now = Environment.TickCount64;
                if (now - last < 350) return;
                last = now;
                if (!KeyInput.DiscordRunning()) { status.Text = "No desktop Discord process."; return; }
                status.Text = KeyInput.Send((ushort)(previous ? 0x86 : 0x87))
                    ? (previous ? "Previous received: F23 sent." : "Next received: F24 sent.")
                    : "Windows rejected the key.";
            });
        }
        catch (InvalidOperationException) { }
    }
    private async Task RelayPlayPauseAsync()
    {
        var now = Environment.TickCount64;
        if (playbackInFlight || now - playbackTick < 350) return;
        playbackInFlight = true;
        playbackTick = now;
        try
        {
            var result = await playback.ToggleAsync(() => active && !IsDisposed);
            if (!active || IsDisposed) return;
            status.Text = result switch
            {
                MediaPlaybackRelay.Result.Sent => "Play/Pause sent to the media player.",
                MediaPlaybackRelay.Result.NoPlayer => "Play/Pause: no active player. Start media on this PC.",
                MediaPlaybackRelay.Result.Disabled => "Off.",
                _ => "Play/Pause: the player did not accept the command."
            };
        }
        catch (Exception) when (!IsDisposed)
        {
            status.Text = "Windows could not send Play/Pause.";
        }
        finally { playbackInFlight = false; }
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        DisableBridge();
        if (media is not null) media.ButtonPressed -= MediaPressed;
        timer.Dispose();
        gestureHotkey.Dispose();
        tray.Visible = false;
        tray.Dispose();
        smallIcon.Dispose();
        trayMenu.Dispose();
        base.OnFormClosed(e);
    }
}

[StructLayout(LayoutKind.Explicit, Size = 40)]
internal struct KeyInput
{
    [FieldOffset(0)] private uint type;
    [FieldOffset(8)] private ushort vk;
    [FieldOffset(12)] private uint flags;
    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] KeyInput[] inputs, int size);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

    internal static bool Send(ushort key) => SendInput(2, [
        new KeyInput { type = 1, vk = key },
        new KeyInput { type = 1, vk = key, flags = 2 }
    ], Marshal.SizeOf<KeyInput>()) == 2;

    internal static bool DiscordForeground()
    {
        if (GetWindowThreadProcessId(GetForegroundWindow(), out uint pid) == 0) return false;
        try { using var p = Process.GetProcessById((int)pid); return IsDiscord(p.ProcessName); }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
    internal static bool DiscordRunning()
    {
        foreach (var name in new[] {"Discord", "DiscordPTB", "DiscordCanary"})
        {
            var procs = Process.GetProcessesByName(name);
            foreach (var p in procs) p.Dispose();
            if (procs.Length != 0) return true;
        }
        return false;
    }
    private static bool IsDiscord(string proc) => proc.Equals("Discord", StringComparison.OrdinalIgnoreCase)
        || proc.Equals("DiscordPTB", StringComparison.OrdinalIgnoreCase)
        || proc.Equals("DiscordCanary", StringComparison.OrdinalIgnoreCase);
}
