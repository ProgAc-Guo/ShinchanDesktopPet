using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

internal static class Program
{
    internal static Random AnimationRandom { get; } = new();

    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(true, @"Local\ShinchanTransparentDesktopPet", out bool first);
        if (!first) return;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DesktopPet());
    }
}

internal sealed class DesktopPet : Form
{
    private const int SourceWidth = 520, SourceHeight = 435;
    private const int Layered = 0x80000, ToolWindow = 0x80, NoActivate = 0x8000000;
    private readonly FrameBank frames = new();
    private readonly VoiceLines voice = new();
    private readonly LayeredSurface surface = new();
    private readonly DesktopKeyboard keyboard = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private readonly List<Bubble> bubbles = [];
    private readonly Dictionary<int, PressedKey> presses = [];
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip menu = new();
    private readonly Icon trayIcon;
    private readonly Font largeText = new("Microsoft YaHei UI", 23, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font smallText = new("Microsoft YaHei UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly StringFormat centered = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    private readonly ShuffleBag actionOrder = new(ActionLengths.Length);
    private bool sayingGoodbye, goodbyeFinished;
    private bool started;
    private int currentAction = -1, widthAt96Dpi = 420, displayedDpi = 96;
    private long actionAt, pendingAfter = -1;
    private string previousFrame = "";
    private (Point Window, Point Cursor)? drag;
    private bool dragging;
    private const int MouseKey = -1;

    private static readonly int[] ActionLengths = [1250, 1510, 1470, 1610, 1150, 1350, 1470];
    private static readonly Color[] BubbleColors =
        [Color.FromArgb(255, 235, 173), Color.FromArgb(255, 218, 220), Color.FromArgb(226, 240, 186), Color.FromArgb(232, 222, 255)];
    private static readonly Dictionary<string, string> Labels = new()
    {
        [" "] = "空格", ["Enter"] = "回车", ["Backspace"] = "退格", ["Delete"] = "删除", ["Escape"] = "Esc",
        ["ArrowLeft"] = "←", ["ArrowRight"] = "→", ["ArrowUp"] = "↑", ["ArrowDown"] = "↓",
        ["CapsLock"] = "Caps", ["Control"] = "Ctrl", ["Meta"] = "Win", ["PageUp"] = "PgUp", ["PageDown"] = "PgDn"
    };

    public DesktopPet()
    {
        Text = "蜡笔小新桌宠";
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)!;
        tray = new NotifyIcon { Icon = trayIcon, Text = Text, ContextMenuStrip = menu, Visible = true };
        var scale = new ToolStripMenuItem("桌宠大小");
        foreach (var (name, width) in new[] { ("小", 300), ("中", 420), ("大", 520) })
            scale.DropDownItems.Add(name, null, (_, _) => ResizePet(width));
        menu.Items.Add(scale);
        menu.Items.Add("退出", null, (_, _) => Close());
        timer.Tick += (_, _) =>
        {
            MoveWithMouse();
            ReconcileInput();
            Redraw();
        };
        Shown += (_, _) => StartPet();
        MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            drag = (Location, Cursor.Position);
            dragging = false;
            var pointer = new PointF(e.X * SourceWidth / (float)Width, e.Y * SourceHeight / (float)Height);
            var key = frames.KeyAt(pointer);
            if (key.Key is not null) Press(MouseKey, key.Code, key.Key.Label);
        };
        MouseUp += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                MoveWithMouse();
                drag = null;
                Release(MouseKey);
            }
            else if (e.Button == MouseButtons.Right)
            {
                drag = null;
                menu.Show(Cursor.Position);
            }
        };
        DpiChanged += (_, e) => { displayedDpi = e.DeviceDpiNew; ResizePet(widthAt96Dpi); };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= Layered | ToolWindow | NoActivate;
            return parameters;
        }
    }

    private void StartPet()
    {
        displayedDpi = (int)GetDpiForWindow(Handle);
        Size = ScaledSize();
        var screen = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(screen.Right - Width - 20, screen.Bottom - Height - 13);
        keyboard.Enable(Handle);
        started = true;
        Redraw();
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0013);
        timer.Start();
    }

    private Size ScaledSize()
    {
        int width = widthAt96Dpi * displayedDpi / 96;
        return new Size(width, width * SourceHeight / SourceWidth);
    }

    private void ResizePet(int width)
    {
        widthAt96Dpi = width;
        var area = Screen.FromRectangle(Bounds).WorkingArea;
        var updated = ScaledSize();
        Bounds = new Rectangle(Math.Max(area.Left, Math.Min(Right - updated.Width, area.Right - updated.Width)),
            Math.Max(area.Top, Math.Min(Bottom - updated.Height, area.Bottom - updated.Height)),
            updated.Width, updated.Height);
        previousFrame = "";
        Redraw();
    }

    private void MoveWithMouse()
    {
        if (drag is not { } origin) return;
        var pointer = Cursor.Position;
        int dx = pointer.X - origin.Cursor.X, dy = pointer.Y - origin.Cursor.Y;
        if (!dragging && dx * dx + dy * dy >= 36)
        {
            dragging = true;
            Release(MouseKey, allowAction: false);
        }
        if (dragging)
        {
            var next = new Point(origin.Window.X + dx, origin.Window.Y + dy);
            if (Location != next) Location = next;
        }
        if (GetAsyncKeyState(1) >= 0)
        {
            drag = null;
            Release(MouseKey);
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x21) { message.Result = new IntPtr(3); return; } // WM_MOUSEACTIVATE: keep the typing app focused.
        if (message.Msg == DesktopKeyboard.InputMessage && keyboard.Enabled)
        {
            var key = keyboard.Read(message.LParam);
            if (key is not null && !sayingGoodbye)
            {
                if (key.Released) Release(key.Identity);
                else Press(key.Identity, key.Code, key.Value, key.PhysicalKey);
            }
        }
        base.WndProc(ref message);
    }

    private void Press(int identity, string code, string value, int physicalKey = 0)
    {
        if (sayingGoodbye) return;
        var now = clock.ElapsedMilliseconds;
        var key = frames.FindKey(code);
        var point = key.Key is { } spot ? new Point(spot.X, spot.Y) : new Point(260, 335);
        if (bubbles.Count >= 32) bubbles.RemoveAt(0);
        var label = Labels.TryGetValue(value, out var shortLabel) ? shortLabel : value;
        bubbles.Add(new Bubble(label, point, now, Program.AnimationRandom.Next(BubbleColors.Length)));
        presses[identity] = new PressedKey(key.Code, key.Key, point,
            code is "Enter" or "NumpadEnter" || value == "Enter", now, physicalKey);
        pendingAfter = -1;
        currentAction = -1;
        Redraw();
    }

    private void Release(int identity, bool allowAction = true)
    {
        if (!presses.TryGetValue(identity, out var key) || key.ReleasedAt.HasValue) return;
        long now = clock.ElapsedMilliseconds;
        key.ReleasedAt = now;
        if (key.Enter && allowAction)
        {
            pendingAfter = Math.Max(now + 70, key.StartedAt + 150);
            voice.PlayNext();
        }
        Redraw();
    }

    private void ReconcileInput()
    {
        if (presses.Count == 0) return;
        if (presses.ContainsKey(MouseKey) && GetAsyncKeyState(1) >= 0) Release(MouseKey);
        long now = clock.ElapsedMilliseconds;
        foreach (var press in presses.Where(pair => pair.Value is
                 { ReleasedAt: null, PhysicalKey: > 0 } button && now - button.StartedAt >= 145 &&
                 GetAsyncKeyState(button.PhysicalKey) >= 0).ToArray())
        {
            keyboard.Forget(press.Key);
            Release(press.Key);
        }
    }

    private void Redraw()
    {
        if (!started || sayingGoodbye) return;
        long now = clock.ElapsedMilliseconds;
        if (pendingAfter >= 0 && now >= pendingAfter)
        {
            currentAction = actionOrder.Next();
            actionAt = now;
            pendingAfter = -1;
        }
        if (currentAction >= 0 && now - actionAt >= ActionLengths[currentAction]) currentAction = -1;
        int idle = (int)(now/105%16);
        string path = currentAction >= 0
            ? $"action/{currentAction}/{Math.Min(28, (now-actionAt)*29/ActionLengths[currentAction])}"
            : $"idle/{idle}";
        int removed = bubbles.RemoveAll(bubble => now - bubble.StartedAt >= 940);
        foreach (int id in presses.Where(pair => pair.Value.Finished(now)).Select(pair => pair.Key).ToArray())
        {
            presses.Remove(id);
            removed++;
        }
        if (previousFrame == path && bubbles.Count == 0 && presses.Count == 0 && removed == 0) return;
        previousFrame = path;
        surface.Draw(Handle, Bounds, graphics =>
        {
            graphics.ScaleTransform(Width/(float)SourceWidth, Height/(float)SourceHeight);
            graphics.DrawImage(frames.Get(path), new Rectangle(0, 0, SourceWidth, SourceHeight));
            if (currentAction < 0)
            {
                var breath = (float)Math.Sin(2 * Math.PI * idle / 16) * 1.25f;
                var leftHand = HandKey(-1);
                var rightHand = HandKey(1);
                DrawHand(graphics, -1, leftHand, breath, now, foreground: false);
                DrawHand(graphics, 1, rightHand, breath, now, foreground: false);
                graphics.DrawImage(frames.Get("board"), new Rectangle(0, 0, SourceWidth, SourceHeight));
                foreach (var key in presses.Values)
                {
                    int depth = (int)Math.Ceiling(key.Depth(now) * 4);
                    if (key.Layout is { } location && depth > 0)
                    {
                        var cap = frames.Get($"key/{key.Code}/{depth}");
                        graphics.DrawImage(cap, new Rectangle(location.PatchX, location.PatchY, cap.Width, cap.Height));
                    }
                }
                DrawHand(graphics, -1, leftHand, breath, now, foreground: true);
                DrawHand(graphics, 1, rightHand, breath, now, foreground: true);
            }
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            foreach (var bubble in bubbles) PaintBubble(graphics, bubble, now);
        });
    }

    private PressedKey? HandKey(int side) =>
        presses.Values.Where(key => (key.Point.X < 260 ? -1 : 1) == side)
            .OrderBy(key => key.ReleasedAt.HasValue).ThenByDescending(key => key.StartedAt).FirstOrDefault();

    private static void DrawHand(Graphics graphics, int side, PressedKey? key, float breath, long now, bool foreground)
    {
        float depth = key?.Depth(now) ?? 0;
        if ((depth > .18f) != foreground) return;
        TypingArms.Draw(graphics, side, key?.Point, depth, breath);
    }

    private void PaintBubble(Graphics graphics, Bubble bubble, long now)
    {
        float t = (now - bubble.StartedAt) / 940f;
        float remaining = 1 - t;
        float eased = 1 - remaining * remaining * remaining;
        float alpha = Math.Min(1, t * 17) * Math.Min(1, (1 - t) * 3.4f);
        float width = bubble.Text.Length == 1 ? 47 : Math.Max(62, bubble.Text.Length * 13 + 17);
        float scale = Math.Min(1, .66f + t * 4);
        float margin = width / 2 + 3;
        float drift = (bubble.Origin.X < 260 ? -1 : 1) * 37 * eased;
        float x = Math.Max(margin, Math.Min(bubble.Origin.X + drift, SourceWidth - margin));
        float y = bubble.Origin.Y - 15 - 124 * eased;
        var area = new RectangleF(x-width*scale/2, y-21*scale, width*scale, 42*scale);
        using var shape = RoundRectangle(area, 11 * scale);
        using var fill = new SolidBrush(Color.FromArgb((int)(253*alpha), BubbleColors[bubble.Palette]));
        using var stroke = new Pen(Color.FromArgb((int)(250*alpha), 75, 35, 44), 2.4f);
        using var ink = new SolidBrush(Color.FromArgb((int)(255*alpha), 62, 34, 41));
        graphics.FillPath(fill, shape);
        graphics.DrawPath(stroke, shape);
        graphics.DrawString(bubble.Text, bubble.Text.Length == 1 ? largeText : smallText, ink, area, centered);
    }

    private static GraphicsPath RoundRectangle(RectangleF rectangle, float radius)
    {
        var path = new GraphicsPath();
        float d = radius*2;
        path.AddArc(rectangle.Left, rectangle.Top, d, d, 180, 90);
        path.AddArc(rectangle.Right-d, rectangle.Top, d, d, 270, 90);
        path.AddArc(rectangle.Right-d, rectangle.Bottom-d, d, d, 0, 90);
        path.AddArc(rectangle.Left, rectangle.Bottom-d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel || e.CloseReason != CloseReason.UserClosing || goodbyeFinished) return;
        e.Cancel = true;
        if (sayingGoodbye) return;
        sayingGoodbye = true;
        timer.Stop();
        keyboard.Disable();
        tray.Visible = false;
        Hide();
        _ = FinishFarewell();
    }

    private async Task FinishFarewell()
    {
        int duration = voice.PlayFarewell();
        if (duration > 0) await Task.Delay(duration);
        else await Task.Yield();
        if (IsDisposed) return;
        goodbyeFinished = true;
        Close();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        keyboard.Disable();
        tray.Visible = false;
        tray.Dispose();
        trayIcon.Dispose();
        menu.Dispose();
        timer.Dispose();
        voice.Dispose();
        frames.Dispose();
        surface.Dispose();
        centered.Dispose();
        smallText.Dispose();
        largeText.Dispose();
        base.OnFormClosed(e);
    }

    private sealed record Bubble(string Text, Point Origin, long StartedAt, int Palette);

    private sealed record PressedKey(string Code, FrameBank.KeyLocation? Layout, Point Point, bool Enter,
                                     long StartedAt, int PhysicalKey)
    {
        public long? ReleasedAt { get; set; }
        private long? ReboundAt => ReleasedAt is long release ? Math.Max(release, StartedAt + 85) : null;
        public bool Finished(long now) => ReboundAt is long rebound && now - rebound >= 95;
        public float Depth(long now)
        {
            if (ReboundAt is long rebound && now >= rebound) return Math.Max(0, 1 - (now - rebound) / 95f);
            return Math.Min(1, (now - StartedAt) / 58f);
        }
    }

    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint insertAfter,
        int x, int y, int width, int height, uint flags);
}
