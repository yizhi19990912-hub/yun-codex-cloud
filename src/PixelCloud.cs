using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Length == 2 && args[0] == "--motion-gallery")
        {
            RenderMotionGallery(args[1]);
            return;
        }
        if (args.Length == 2 && args[0] == "--completion-preview")
        {
            Directory.CreateDirectory(args[1]);
            var completion = new CompletionCue();
            if (completion.Observe(false, 0, true) || completion.Observe(true, 100, true) ||
                completion.Observe(false, 800, true) || completion.Observe(false, 1000, true) ||
                !completion.Observe(false, 1600, true) || completion.Observe(false, 1800, true))
                throw new InvalidOperationException("Completion cue must fire only once after a running turn stabilizes.");
            var restarted = new CompletionCue();
            var ending = new TurnSignal { Stage = TurnStage.Completed, When = DateTime.UtcNow };
            var interrupted = new TurnSignal { Stage = TurnStage.Interrupted, When = ending.When.AddSeconds(1) };
            if (!restarted.Observe(false, 3000, true, ending) ||
                restarted.Observe(false, 3600, true, ending) ||
                restarted.Observe(false, 4000, true, interrupted))
                throw new InvalidOperationException("An explicit completion must fire once even after a widget restart.");
            const int frameInterval = 40;
            const int leadIn = 120;
            const int hold = 200;
            int frameCount = (leadIn + Widget.CompletionDuration + hold) / frameInterval;
            for (int i = 0; i < frameCount; i++)
            {
                int elapsed = i * frameInterval - leadIn;
                using (var preview = new Bitmap(184, 216))
                using (var graphics = Graphics.FromImage(preview))
                {
                    graphics.Clear(Color.White);
                    graphics.ScaleTransform(4, 4);
                    Widget.Draw(graphics, false, elapsed < 0, false, Widget.CompletionBounce(elapsed),
                        i, null, Point.Empty, elapsed);
                    preview.Save(Path.Combine(args[1], "frame-" + i.ToString("00") + ".png"));
                }
            }
            File.WriteAllBytes(Path.Combine(args[1], "biu.wav"), CompletionCue.Sound());
            File.WriteAllBytes(Path.Combine(args[1], "complete.wav"), CompletionCue.FinishedSound());
            return;
        }
        if (args.Length == 2 && args[0] == "--check")
        {
            if (Widget.FormatCountdown(new TimeSpan(1, 19, 23, 50)) != "43:23:50" ||
                Widget.FormatCountdown(TimeSpan.FromDays(7)) != "168:00:00" ||
                Widget.FormatCountdown(TimeSpan.FromMilliseconds(400)) != "00:00:01" ||
                Widget.FormatCountdown(TimeSpan.FromSeconds(-1)) != "00:00:00")
                throw new InvalidOperationException("The battery countdown does not preserve total hours or seconds.");
            var target = Native.CodexWindow();
            var activity = CloudActivityReader.Read();
            var status = Quota.ReadAsync().GetAwaiter().GetResult();
            int fiveHourInset = Widget.FiveHourInset(status);
            using (var preview = new Bitmap(2 * (Widget.ExpandedDisplayWidth + fiveHourInset), 2 * Widget.DisplayHeight))
            {
                using (var graphics = Graphics.FromImage(preview))
                {
                    graphics.Clear(Color.White);
                    graphics.ScaleTransform(2, 2);
                    Widget.Draw(graphics, true, true, false, 0, 0, status,
                        Widget.GazeAt(new Point(75, 6), new Point(22, 30)), -1, default(CloudPose), Widget.MascotScale, fiveHourInset);
                }
                preview.Save(Path.ChangeExtension(args[1], ".png"));
            }
            var cloud = Native.FindWindow(null, "Codex 像素云");
            var weekly = status == null ? null : status.Weekly;
            var fiveHour = status == null ? null : status.FiveHour;
            File.WriteAllText(args[1], string.Format("window={0}\r\nweekly={1}\r\nreset={2:o}\r\ncloud={3}\r\ncloudBounds={4}\r\nactiveTurn={5}\r\nlastRecognizedTool={6}\r\nrecentError={7}\r\ncloudShown={8}\r\nfiveHour={9}\r\nfiveHourReset={10:o}\r\n",
                target, weekly == null ? "unavailable" : weekly.Left + "%", weekly == null ? DateTime.MinValue : weekly.Reset,
                cloud, cloud == IntPtr.Zero ? Rectangle.Empty : Native.Bounds(cloud), activity.Busy, activity.Tool,
                DateTime.UtcNow - activity.FailureWhen < TimeSpan.FromSeconds(8), cloud != IntPtr.Zero && Native.IsWindowVisible(cloud),
                fiveHour == null ? "unavailable" : fiveHour.Left + "%", fiveHour == null ? DateTime.MinValue : fiveHour.Reset));
            return;
        }
        bool first;
        using (var instance = new System.Threading.Mutex(true, @"Local\CodexPixelCloudQuota", out first))
            if (first) Application.Run(new Widget());
    }

    static void RenderMotionGallery(string folder)
    {
        if (CloudActivityReader.Classify("custom_tool_call", "exec", "await tools.web__run({})") != CloudTool.Search ||
            CloudActivityReader.Classify("custom_tool_call", "exec", "await tools.exec_command({})") != CloudTool.Terminal ||
            CloudActivityReader.Classify("function_call", "apply_patch", null) != CloudTool.Edit ||
            CloudActivityReader.Classify("custom_tool_call", "exec", "await tools.view_image({})") != CloudTool.Preview ||
            CloudActivityReader.Classify("function_call", "mcp__cua_repl__js", null) != CloudTool.Browser ||
            CloudActivityReader.Classify("function_call", "mcp__app__list", null) != CloudTool.Browser ||
            CloudActivityReader.Classify("custom_tool_call", "exec", "await tools.mcp__app__list({})") != CloudTool.Browser ||
            CloudActivityReader.Classify("custom_tool_call", "exec", "await tools.image_gen__imagegen({})") != CloudTool.Draw ||
            CloudActivityReader.Classify("function_call", "collaboration.spawn_agent", null) != CloudTool.Delegate ||
            CloudActivityReader.Classify("context_compaction", null, null) != CloudTool.Compact ||
            CloudArt.IsNight(21) || !CloudArt.IsNight(22) || !CloudArt.IsNight(6) || CloudArt.IsNight(7) ||
            CloudArt.IsSleeping(true, true, CloudArt.IdleDelay - 1) || !CloudArt.IsSleeping(true, true, CloudArt.IdleDelay) ||
            CloudArt.IsSleeping(true, false, CloudArt.IdleDelay + 1000) ||
            CloudArt.DaySpin(false, true, CloudArt.IdleDelay + 320) != 320 ||
            CloudArt.DayFish(false, true, CloudArt.IdleDelay + CloudArt.SpinDuration - 1) != 0 ||
            CloudArt.DayFish(false, true, CloudArt.IdleDelay + CloudArt.SpinDuration) != 1 ||
            CloudArt.DayFish(true, true, CloudArt.IdleDelay + CloudArt.SpinDuration) != 0 ||
            CloudArt.DayFish(false, false, CloudArt.IdleDelay + CloudArt.SpinDuration) != 0)
            throw new InvalidOperationException("Tool mapping or idle schedule failed its check.");
        Directory.CreateDirectory(folder);
        var tools = new[] { CloudTool.Search, CloudTool.Terminal, CloudTool.Edit, CloudTool.Preview, CloudTool.Browser,
            CloudTool.Reconnect, CloudTool.Draw, CloudTool.Delegate, CloudTool.Compact, CloudTool.None, CloudTool.None,
            CloudTool.None, CloudTool.None, CloudTool.None };
        var captions = new[] { "搜索", "跑命令", "写代码", "预览图片", "操作浏览器", "重新连接",
            "生图画板", "子代理交接", "压缩上下文", "夜晚待机", "白天待机", "长按彩蛋", "操作失败", "思考" };
        const int columns = 7, cellWidth = 148, cellHeight = 150;
        for (int frame = 0; frame * 40 < CloudArt.RainDuration + 200; frame++)
        {
            long elapsed = frame * 40;
            using (var sheet = new Bitmap(columns * cellWidth, 2 * cellHeight))
            using (var graphics = Graphics.FromImage(sheet))
            using (var font = new Font("Microsoft YaHei UI", 13, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var ink = new SolidBrush(Color.FromArgb(83, 66, 119)))
            using (var align = new StringFormat { Alignment = StringAlignment.Center })
            {
                graphics.Clear(Color.FromArgb(250, 247, 255));
                for (int i = 0; i < tools.Length; i++)
                {
                    int left = i % columns * cellWidth, top = i / columns * cellHeight;
                    var pose = new CloudPose { Tool = tools[i], ToolElapsed = elapsed, Time = elapsed };
                    if (i == 9) pose.Sleeping = elapsed >= 750;
                    if (i == 10)
                    {
                        long inactive = CloudArt.IdleDelay + elapsed - 250;
                        pose.DaySpin = CloudArt.DaySpin(false, true, inactive);
                        pose.DayFish = CloudArt.DayFish(false, true, inactive);
                    }
                    if (i == 11) { pose.Rain = elapsed < CloudArt.RainDuration; pose.RainElapsed = elapsed; }
                    if (i == 12) { pose.Failed = elapsed < CloudArt.FailureDuration; pose.FailureElapsed = elapsed; }
                    var state = graphics.Save();
                    graphics.TranslateTransform(left + (cellWidth - (pose.Rain ? 104 : 92)) / 2, top + (pose.Rain ? 1 : 12));
                    float previewScale = pose.Rain ? 1.50f : 2f;
                    graphics.ScaleTransform(previewScale, previewScale);
                    Widget.Draw(graphics, false, i == 13, frame % 36 < 2, 0, frame, null, Point.Empty, -1, pose);
                    graphics.Restore(state);
                    graphics.DrawString(captions[i], font, ink, left + cellWidth / 2, top + 124, align);
                }
                sheet.Save(Path.Combine(folder, "frame-" + frame.ToString("00") + ".png"));
            }
        }
        File.WriteAllBytes(Path.Combine(folder, "keyboard-rain.wav"), CompletionCue.KeyboardRainSound());
    }
}

sealed class CompletionCue
{
    internal bool Busy { get; private set; }
    long idleSince = -1;
    long fallbackAt = -10000;
    DateTime handledTerminal;

    internal bool Observe(bool running, long now, bool attached, TurnSignal signal = null)
    {
        if (attached && signal != null && signal.Stage != TurnStage.Started)
        {
            Busy = false;
            idleSince = -1;
            if (signal.When <= handledTerminal) return false;
            handledTerminal = signal.When;
            return !signal.Quiet && signal.Stage == TurnStage.Completed && now - fallbackAt >= 5000;
        }
        if (!attached || running)
        {
            Busy = attached && running;
            idleSince = -1;
            return false;
        }
        if (!Busy) return false;
        if (idleSince < 0) idleSince = now;
        if (now - idleSince < 550) return false;
        Busy = false;
        idleSince = -1;
        fallbackAt = now;
        return true;
    }

    const int SampleRate = 24000;

    internal static byte[] Sound() { return Wave(Chirp()); }

    internal static byte[] FinishedSound()
    {
        // One playback, so each bark has room to finish without reopening the device.
        var bark = Chirp();
        const int gap = SampleRate * 310 / 1000;
        var samples = new short[2 * gap + bark.Length];
        for (int i = 0; i < 3; i++) Array.Copy(bark, 0, samples, i * gap, bark.Length);
        return Wave(samples);
    }

    static short[] Chirp()
    {
        var samples = new short[3360];
        double phase = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / samples.Length;
            double pitch = t < .16 ? 850 + 400 * t / .16 : 1250 - 780 * (t - .16) / .84;
            phase += 2 * Math.PI * pitch / SampleRate;
            double envelope = Math.Min(1, t * 25) * Math.Pow(1 - t, 1.9);
            samples[i] = (short)(4600 * envelope * (Math.Sin(phase) + .14 * Math.Sin(2 * phase)));
        }
        return samples;
    }

    internal static byte[] KeyboardRainSound()
    {
        var random = new Random(27);
        var samples = new short[SampleRate * CloudArt.RainDuration / 1000];
        for (int beat = 0; beat < CloudArt.RainTaps; beat++)
        {
            int start = CloudArt.RainTapMs(beat) * SampleRate / 1000;
            if (start + 1200 > samples.Length) break;
            double strength = random.Next(1500, 3200);
            double tone = random.Next(900, 1750) * 2 * Math.PI / SampleRate;
            for (int tick = 0; tick < 920; tick++)
            {
                double attack = Math.Min(1, tick / 8.0), falloff = Math.Exp(-tick / 132.0);
                double tap = (random.NextDouble() * 2 - 1) * .65 + Math.Sin(tick * tone) * .35;
                samples[start + tick] = (short)(strength * attack * falloff * tap);
                if (tick < 330)
                    samples[start + 870 + tick] += (short)(strength * .32 * attack * falloff * tap);
            }
        }
        return Wave(samples);
    }

    static byte[] Wave(short[] samples)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + 2 * samples.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(2 * samples.Length);
            foreach (short sample in samples) writer.Write(sample);
            writer.Flush();
            return stream.ToArray();
        }
    }
}

sealed class QuotaWindow
{
    internal readonly int Left;
    internal readonly DateTime Reset;

    internal QuotaWindow(double used, DateTime reset)
    {
        Left = (int)Math.Round(100 - used);
        Reset = reset;
    }
}

sealed class Quota
{
    static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    internal readonly QuotaWindow Weekly;
    internal readonly QuotaWindow FiveHour;

    Quota(QuotaWindow weekly, QuotaWindow fiveHour)
    {
        Weekly = weekly;
        FiveHour = fiveHour;
    }

    static Dictionary<string, object> Obj(object value) { return value as Dictionary<string, object>; }
    static object Field(object value, string key)
    {
        object found;
        var row = Obj(value);
        return row != null && row.TryGetValue(key, out found) ? found : null;
    }

    static bool ReadNumber(object row, string key, out double value)
    {
        return double.TryParse(Convert.ToString(Field(row, key), CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    static QuotaWindow ReadWindow(object limits, string slot, int minutes, DateTime now)
    {
        var row = Field(limits, slot);
        double duration, used, reset;
        if (!ReadNumber(row, "windowDurationMins", out duration) || duration != minutes ||
            !ReadNumber(row, "usedPercent", out used) || !(used >= 0 && used <= 100) ||
            !ReadNumber(row, "resetsAt", out reset) || !(reset > (now - UnixEpoch).TotalSeconds &&
            reset < (DateTime.MaxValue - UnixEpoch).TotalSeconds)) return null;
        return new QuotaWindow(used, UnixEpoch.AddSeconds(reset));
    }

    internal static Quota Parse(object result, DateTime now)
    {
        var limits = Obj(Field(Field(result, "rateLimitsByLimitId"), "codex")) ?? Obj(Field(result, "rateLimits"));
        if (limits == null) return null;
        var limitId = Field(limits, "limitId") as string;
        if (!string.IsNullOrEmpty(limitId) && limitId != "codex") return new Quota(null, null);
        return new Quota(
            ReadWindow(limits, "secondary", 10080, now) ?? ReadWindow(limits, "primary", 10080, now),
            ReadWindow(limits, "primary", 300, now) ?? ReadWindow(limits, "secondary", 300, now));
    }

    static string Executable()
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OpenAI\Codex\bin");
        if (!Directory.Exists(root)) return "codex.exe";
        var found = Directory.EnumerateFiles(root, "codex.exe", SearchOption.AllDirectories)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        return found ?? "codex.exe";
    }

    static async Task<object> Receive(StreamReader reader, int id)
    {
        var json = new JavaScriptSerializer();
        string line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            if (line.Length > 262144) continue;
            var msg = json.DeserializeObject(line);
            if (Convert.ToString(Field(msg, "id")) == id.ToString()) return Field(msg, "result");
        }
        return null;
    }

    internal static async Task<Quota> ReadAsync()
    {
        try
        {
            using (var proc = new Process { StartInfo = new ProcessStartInfo(Executable(), "app-server --listen stdio:// -c analytics.enabled=false") {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath(),
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true } })
            {
                proc.ErrorDataReceived += (s, e) => {};
                proc.Start();
                proc.BeginErrorReadLine();
                try
                {
                    proc.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"codex_pixel_cloud\",\"title\":\"Codex Pixel Cloud\",\"version\":\"1.0\"}}}");
                    var init = Receive(proc.StandardOutput, 1);
                    if (await Task.WhenAny(init, Task.Delay(7000)) != init || await init == null) return null;
                    proc.StandardInput.WriteLine("{\"method\":\"initialized\",\"params\":{}}");
                    proc.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
                    var reply = Receive(proc.StandardOutput, 2);
                    if (await Task.WhenAny(reply, Task.Delay(9500)) != reply) return null;
                    return Parse(await reply, DateTime.UtcNow);
                }
                finally
                {
                    proc.StandardInput.Close();
                    if (!proc.WaitForExit(500)) proc.Kill();
                }
            }
        }
        catch (Exception) { }
        return null;
    }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct Rect { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct LastInput { internal uint Size, Tick; }
    internal delegate bool EnumWindow(IntPtr window, IntPtr value);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string windowClass, string title);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h, int command);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out Rect bounds);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumWindow callback, IntPtr value);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out Rect bounds, int size);

    internal static uint LastInputTick()
    {
        var input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
        return GetLastInputInfo(ref input) ? input.Tick : 0;
    }

    internal static Rectangle Bounds(IntPtr h)
    {
        Rect b;
        if (DwmGetWindowAttribute(h, 9, out b, Marshal.SizeOf(typeof(Rect))) != 0 && !GetWindowRect(h, out b)) return Rectangle.Empty;
        return Rectangle.FromLTRB(b.Left, b.Top, b.Right, b.Bottom);
    }

    internal static bool IsCodex(IntPtr h)
    {
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return false;
        uint id;
        GetWindowThreadProcessId(h, out id);
        try
        {
            using (var process = Process.GetProcessById((int)id))
            {
                if (process.ProcessName != "ChatGPT" || !process.MainModule.FileName.Contains(@"\OpenAI.Codex_")) return false;
            }
        }
        catch (Exception) { return false; }
        return Bounds(h).Width >= 350 && Bounds(h).Height >= 220;
    }

    internal static IntPtr CodexWindow()
    {
        var front = CodexForeground(GetForegroundWindow());
        if (front != IntPtr.Zero) return front;
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, value) => {
            if (!IsCodex(h)) return true;
            found = h;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    internal static IntPtr CodexForeground(IntPtr foreground)
    {
        var owner = GetAncestor(foreground, 3); // GA_ROOTOWNER
        if (owner != foreground && IsCodex(owner)) return owner;
        return IsCodex(foreground) ? foreground : IntPtr.Zero;
    }

}

sealed class CloudLayer : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct BitmapHeader
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, ImageSize;
        internal int XResolution, YResolution;
        internal uint UsedColors, ImportantColors;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        internal byte Operation, Flags, Opacity, AlphaFormat;
    }

    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader info,
        uint usage, out IntPtr pixels, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr value);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr value);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr window, IntPtr destinationDc,
        IntPtr destinationPoint, ref Size size, IntPtr sourceDc, ref Point sourcePoint, uint key, ref Blend blend, uint mode);

    IntPtr dc, section, previous;
    Bitmap canvas;

    internal Graphics DrawAt(Size size)
    {
        if (canvas == null || canvas.Size != size)
        {
            ReleaseCanvas();
            if (dc == IntPtr.Zero) dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
            var header = new BitmapHeader { Size = (uint)Marshal.SizeOf(typeof(BitmapHeader)),
                Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32 };
            IntPtr pixels;
            section = CreateDIBSection(dc, ref header, 0, out pixels, IntPtr.Zero, 0);
            if (section == IntPtr.Zero || pixels == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
            previous = SelectObject(dc, section);
            canvas = new Bitmap(size.Width, size.Height, size.Width * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, pixels);
        }
        var g = Graphics.FromImage(canvas);
        g.Clear(Color.Transparent);
        return g;
    }

    internal void Present(IntPtr window, byte alpha)
    {
        if (canvas == null) return;
        var size = canvas.Size;
        var source = Point.Empty;
        var blend = new Blend { Opacity = alpha, AlphaFormat = 1 };
        if (!UpdateLayeredWindow(window, IntPtr.Zero, IntPtr.Zero, ref size, dc, ref source, 0, ref blend, 2))
            throw new System.ComponentModel.Win32Exception();
    }

    void ReleaseCanvas()
    {
        if (canvas != null) { canvas.Dispose(); canvas = null; }
        if (section == IntPtr.Zero) return;
        SelectObject(dc, previous);
        DeleteObject(section);
        section = IntPtr.Zero;
    }

    public void Dispose()
    {
        ReleaseCanvas();
        if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; }
    }
}

sealed class Widget : Form
{
    const uint NoActivate = 0x0010, ShowLayer = 0x0040;
    static readonly IntPtr TopmostWindow = new IntPtr(-1);
    static readonly uint WidgetProcessId = (uint)Process.GetCurrentProcess().Id;
    const int CompletionLoop = 1200, CompletionMotion = 1050, CompletionRepeats = 3;
    internal const int CompletionDuration = CompletionLoop * CompletionRepeats;
    const int CloudSize = 40, IconWidth = 46, FullWidth = 112, HeightDip = 54;
    const int ToolHoldDuration = 3000, InputQuietPeriod = 950;
    const int ClickBounceDuration = 380, ClickFrameInterval = 15;
    const int QuotaRefreshInterval = 60000, QuotaRetryDelay = 15000, QuotaResultDisplayTime = 3000;
    internal const float MascotScale = 1.5f;
    internal const int IconDisplayWidth = (int)(IconWidth * MascotScale);
    internal const int DisplayHeight = (int)(HeightDip * MascotScale);
    internal const int ExpandedDisplayWidth = FullWidth + IconDisplayWidth - IconWidth;
    const int GlyphHeight = 10;
    const int BatteryLeft = 46, BatteryTop = 24, BatteryHeight = 22, BatteryWidth = 56;
    const int ClockTop = 9;
    const int FiveHourBatteryLeft = 4;
    const int FiveHourColumnWidth = 72;
    static readonly BatteryPalette WeeklyBattery = new BatteryPalette(
        Color.FromArgb(247, 239, 255), Color.FromArgb(213, 193, 255), Color.FromArgb(157, 120, 219),
        Color.FromArgb(78, 44, 132), Color.FromArgb(67, 49, 103));
    static readonly BatteryPalette FiveHourBattery = new BatteryPalette(
        Color.FromArgb(233, 246, 255), Color.FromArgb(170, 218, 252), Color.FromArgb(88, 150, 208),
        Color.FromArgb(23, 71, 118), Color.FromArgb(31, 72, 115));
    const string BatteryGlyphs = "0123456789%:-";
    static readonly byte[,] PixelRows =
    {
        { 30, 63, 51, 51, 51, 51, 51, 51, 63, 30 }, // 0
        { 12, 28, 12, 12, 12, 12, 12, 12, 30, 30 }, // 1
        { 30, 63,  3,  3,  6, 12, 24, 48, 63, 63 }, // 2
        { 62, 63,  3,  3, 14, 14,  3,  3, 63, 62 }, // 3
        { 51, 51, 51, 51, 63, 63,  3,  3,  3,  3 }, // 4
        { 63, 63, 48, 48, 62, 63,  3,  3, 63, 62 }, // 5
        { 30, 62, 48, 48, 62, 63, 51, 51, 63, 30 }, // 6
        { 63, 63,  3,  6,  6, 12, 12, 24, 24, 24 }, // 7
        { 30, 63, 51, 51, 30, 30, 51, 51, 63, 30 }, // 8
        { 30, 63, 51, 51, 63, 31,  3,  3, 31, 30 }, // 9
        { 49, 51,  6,  6, 12, 12, 24, 24, 51, 35 }, // %
        {  0,  0,  3,  3,  0,  0,  3,  3,  0,  0 }, // :
        {  0,  0,  0,  0, 30, 30,  0,  0,  0,  0 }  // -
    };
    readonly CloudLayer layer = new CloudLayer();
    bool layerVisible;
    static readonly Color CloudColor = ColorTranslator.FromHtml("#AFA5FF");
    static readonly Bitmap Cloud = LoadCloud();
    static readonly Point[] SpinnerRing =
    {
        new Point(0, -6), new Point(3, -5), new Point(5, -3), new Point(6, 0),
        new Point(5, 3), new Point(3, 5), new Point(0, 6), new Point(-3, 5),
        new Point(-5, 3), new Point(-6, 0), new Point(-5, -3), new Point(-3, -5)
    };
    static readonly Point[,] FlashRays =
    {
        { new Point(6, 14), new Point(38, 9), new Point(43, 23) },
        { new Point(4, 23), new Point(20, 5), new Point(42, 13) },
        { new Point(8, 10), new Point(42, 19), new Point(36, 6) }
    };
    static readonly string PositionFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "position.txt");
    readonly Timer timer = new Timer { Interval = 45 };
    readonly Stopwatch age = Stopwatch.StartNew();
    readonly CompletionCue completion = new CompletionCue();
    static readonly byte[] clickSound = CompletionCue.Sound();
    static readonly byte[] completionSound = CompletionCue.FinishedSound();
    static readonly byte[] rainSound = CompletionCue.KeyboardRainSound();
    IntPtr target, checkedForeground;
    IntPtr activityTarget;
    Point down, pointerOffset, lastPointer;
    PointF eyePosition;
    long eyeTime = -1, followUntil;
    Point? freePoint;
    bool freePointRelative;
    bool pressed, dragging, heldAction, jumpFramePending, rainFramePending;
    long pressedAt, rainAt = -10000;
    long jumpAt = -1000, completedAt = -1, pendingCompletion = -1, hideAt, nextQuota, nextBusy, nextWindow;
    long reconnectAt = -1, reconnectUntil, lastForegroundInput = -10000, nextPaint;
    long failureAt = -10000;
    DateTime seenFailure, seenRetry;
    readonly DateTime listeningSince = DateTime.UtcNow;
    long lastInteraction, toolStarted, toolVisibleUntil;
    uint lastInputTick;
    string displayedCall;
    DateTime displayedToolWhen;
    CloudActivity latestMotion;
    CloudTool activeTool;
    bool toolRunning;
    int visualFrame, cloudInset;
    float scale = 1;
    Quota quota;
    bool quotaLoading;
    Task<Quota> quotaRequest;
    Task<CloudActivity> activityRequest;
    TurnSignal watchedTurn;

    internal Widget()
    {
        Text = "Codex 像素云";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(IconDisplayWidth, DisplayHeight);
        WindowState = FormWindowState.Normal;
        ReadPosition();
        var menu = new ContextMenuStrip();
        bool chinese = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
        menu.Items.Add(chinese ? "重置位置" : "Reset position", null, (sender, e) => { freePoint = null; SavePosition(); });
        menu.Items.Add(chinese ? "退出像素云" : "Quit Yun Cloud", null, (sender, e) => Close());
        ContextMenuStrip = menu;
        MouseDown += StartDrag;
        MouseMove += MoveDrag;
        MouseUp += EndDrag;
        Load += (sender, e) => { timer.Tick += Tick; timer.Start(); Tick(sender, e); };
        FormClosed += (sender, e) => { timer.Dispose(); menu.Dispose(); layer.Dispose(); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x08080080; return cp; }
    }

    void ReadPosition()
    {
        try
        {
            if (!File.Exists(PositionFile)) return;
            var fields = File.ReadAllText(PositionFile).Split(',');
            int x, y;
            if (fields.Length != 4 && fields.Length != 5 || !int.TryParse(fields[1], out x) || !int.TryParse(fields[2], out y)) return;
            bool legacyDock = fields[0] != "free";
            if (legacyDock && (x == 0 && y == 0 ||
                !new[] { "top", "bottom", "left", "right", "composer", "composer-left", "composer-right" }.Contains(fields[0]))) return;
            freePoint = new Point(x, y);
            freePointRelative = legacyDock || fields.Length == 5 && fields[4] == "relative";
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    void SavePosition()
    {
        try
        {
            if (freePoint.HasValue)
                File.WriteAllText(PositionFile, string.Format("free,{0},{1},right,relative", freePoint.Value.X, freePoint.Value.Y));
            else
                File.Delete(PositionFile);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    int S(int n) { return (int)Math.Round(n * scale); }
    bool Expanded { get { return age.ElapsedMilliseconds < hideAt; } }

    bool BeginLongPress(long now, bool captured)
    {
        if (!pressed || !captured || dragging || heldAction || now - pressedAt < 600) return false;
        heldAction = true;
        rainAt = now;
        completedAt = -1;
        hideAt = 0;
        return true;
    }

    void Tick(object sender, EventArgs e)
    {
        long now = age.ElapsedMilliseconds;
        var foreground = Native.GetForegroundWindow();
        bool foregroundChanged = foreground != checkedForeground;
        // Track motion independently of the keyboard pause and the slower idle animation.
        if (target != IntPtr.Zero && foreground == target)
        {
            var pointer = Cursor.Position;
            uint input = Native.LastInputTick();
            if (pointer != lastPointer)
            {
                followUntil = now + 180;
                lastInteraction = now;
            }
            else if (input != 0 && input != lastInputTick)
            {
                lastForegroundInput = lastInteraction = now;
                followUntil = 0;
            }
            lastPointer = pointer;
            lastInputTick = input;
        }
        else followUntil = 0;
        bool following = now < followUntil;
        if (!foregroundChanged && target != IntPtr.Zero && foreground == target && layerVisible &&
            !pressed && !dragging && !jumpFramePending && !rainFramePending && now - jumpAt >= ClickBounceDuration && now - rainAt >= CloudArt.RainDuration &&
            !(hideAt > 0 && now >= hideAt && now - hideAt < 150))
        {
            bool typing = now - lastForegroundInput < InputQuietPeriod;
            if (following && (typing || now < nextPaint && now < nextWindow))
            {
                if (timer.Interval != ClickFrameInterval) timer.Interval = ClickFrameInterval;
                using (var g = layer.DrawAt(ClientSize)) PaintCompanion(g);
                layer.Present(Handle, 255);
                return;
            }
            if (typing)
            {
                if (timer.Interval != 60) timer.Interval = 60;
                return;
            }
        }
        if (foregroundChanged || now >= nextWindow)
        {
            checkedForeground = foreground;
            nextWindow = now + 3000;
            uint process;
            Native.GetWindowThreadProcessId(foreground, out process);
            if (process != WidgetProcessId) target = Native.CodexForeground(foreground);
        }
        var bounds = target == IntPtr.Zero ? Rectangle.Empty : Native.Bounds(target);
        bool codexActive = target != IntPtr.Zero && Native.IsWindowVisible(target) && !Native.IsIconic(target);
        if (codexActive && BeginLongPress(now, Capture))
        {
            PlayCue(rainSound);
        }
        bool inputQuiet = now - lastForegroundInput >= InputQuietPeriod;
        bool jumping = now - jumpAt < ClickBounceDuration;
        if (!codexActive || now >= reconnectUntil) reconnectAt = -1;
        if (quotaRequest != null && quotaRequest.IsCompleted)
        {
            var result = quotaRequest.GetAwaiter().GetResult();
            if (result != null)
            {
                quota = result;
                if (Expanded) nextPaint = 0;
            }
            else nextQuota = now + QuotaRetryDelay;
            quotaRequest = null;
        }
        // Warm the cache once on entering Codex, then refresh when the battery is open.
        bool expanded = Expanded;
        bool canRequestQuota = expanded ? inputQuiet || jumping : nextQuota == 0 && inputQuiet;
        if (codexActive && canRequestQuota && quotaRequest == null && now >= nextQuota)
        {
            nextQuota = now + QuotaRefreshInterval;
            quotaRequest = Task.Run(() => Quota.ReadAsync());
        }
        bool loading = expanded && quotaRequest != null &&
            (quota == null || quota.Weekly == null || quota.Weekly.Reset <= DateTime.UtcNow);
        if (expanded && (loading || quotaLoading))
            hideAt = Math.Max(hideAt, now + QuotaResultDisplayTime);
        if (loading != quotaLoading) nextPaint = 0;
        quotaLoading = loading;
        if (activityRequest != null && activityRequest.IsCompleted)
        {
            bool attached = codexActive && target == activityTarget;
            var sample = activityRequest.GetAwaiter().GetResult();
            if (attached && sample.RetryWhen != default(DateTime))
            {
                seenRetry = sample.RetryWhen;
                if (reconnectAt < 0)
                {
                    reconnectAt = now;
                    nextPaint = 0;
                }
                // Keep the animation phase across repeated polls of the same warning.
                reconnectUntil = now + ToolHoldDuration;
            }
            else if (attached && reconnectAt >= 0 && now - reconnectAt >= ToolHoldDuration)
                reconnectAt = -1;
            if (attached && sample.FailureWhen > seenFailure)
            {
                seenFailure = sample.FailureWhen;
                if (seenFailure >= listeningSince && DateTime.UtcNow - seenFailure < TimeSpan.FromSeconds(5))
                    failureAt = now;
            }
            var signal = sample.Turn;
            bool freshEnd = signal != null && signal.Stage != TurnStage.Started &&
                signal.When >= listeningSince && DateTime.UtcNow - signal.When < TimeSpan.FromSeconds(12);
            if (freshEnd && signal.When >= seenRetry) reconnectAt = -1;
            latestMotion = attached ? sample : null;
            watchedTurn = signal != null && signal.Stage == TurnStage.Started ? signal : null;
            bool confirmed = freshEnd && reconnectAt < 0;
            bool wasBusy = completion.Busy;
            // Only use the legacy idle fallback for logs with no turn markers.
            bool trackBusy = attached && (sample.Busy || signal == null);
            if (completion.Observe(sample.Busy, now, confirmed || trackBusy, confirmed ? signal : null))
                pendingCompletion = now;
            else if (completion.Busy)
            {
                pendingCompletion = -1;
                completedAt = -1;
            }
            if (completion.Busy != wasBusy) nextPaint = 0;
            activityRequest = null;
        }
        UpdateToolMotion(latestMotion, now);
        // Let a new log write wake the idle cloud after the typing pause.
        bool wake = !completion.Busy && !toolRunning && now >= nextBusy - 700 && CloudActivityReader.ChangePending;
        if (codexActive && inputQuiet && activityRequest == null && (now >= nextBusy || wake))
        {
            nextBusy = now + (completion.Busy || toolRunning ? 320 : 900);
            var handle = target;
            activityTarget = handle;
            activityRequest = Task.Run(() => CloudActivityReader.Read());
        }
        else if (!codexActive && watchedTurn != null && activityRequest == null && now >= nextBusy)
        {
            var turn = watchedTurn;
            nextBusy = now + 800;
            activityTarget = IntPtr.Zero;
            activityRequest = Task.Run(() => CloudActivityReader.Follow(turn));
        }
        if (pendingCompletion >= 0 && now - rainAt >= CloudArt.RainDuration && now - failureAt >= CloudArt.FailureDuration)
        {
            if (now - pendingCompletion < 15000)
            {
                if (codexActive) completedAt = now;
                PlayCue(completionSound);
            }
            pendingCompletion = -1;
        }
        if (completion.Busy) lastInteraction = now;
        bool rains = now - rainAt < CloudArt.RainDuration;
        int tickInterval = codexActive ? (jumping || following ? ClickFrameInterval : rains ? 30 : 45) : 200;
        if (timer.Interval != tickInterval) timer.Interval = tickInterval;
        if (!codexActive)
        {
            if (pressed)
            {
                pressed = dragging = heldAction = false;
                Capture = false;
            }
            HideCompanion();
            return;
        }
        uint dpi = Native.GetDpiForWindow(target);
        scale = Math.Max(96, dpi) / 96f;
        if (!dragging) cloudInset = rains || !Expanded ? 0 : FiveHourInset(quota);
        var size = dragging ? ClientSize : new Size(
            S(rains ? (int)Math.Ceiling(IconDisplayWidth * CloudArt.RainScale) :
                Expanded ? ExpandedDisplayWidth + cloudInset : IconDisplayWidth),
            S(rains ? (int)Math.Ceiling(DisplayHeight * CloudArt.RainScale) : DisplayHeight));
        var position = dragging ? Location : PositionInWindow(bounds);
        if (!dragging) position.Offset(-S(cloudInset), 0);
        if (rains && !dragging) position.Offset(-(size.Width - S(IconDisplayWidth)) / 2, S(DisplayHeight) - size.Height);
        Point fitted;
        if (!TryFitInCodex(bounds, position, size, out fitted))
        {
            HideCompanion();
            return;
        }
        bool restoreLayer = !layerVisible || !Native.IsWindowVisible(Handle) || foregroundChanged;
        if (Width != size.Width || Height != size.Height) nextPaint = 0;
        if (!restoreLayer && (Location != fitted || Size != size))
            Native.SetWindowPos(Handle, TopmostWindow, fitted.X, fitted.Y, size.Width, size.Height, NoActivate);
        visualFrame = (int)(now / 105);
        bool animating = completion.Busy || now < toolVisibleUntil || toolRunning || dragging || reconnectAt >= 0 ||
            rains ||
            now - failureAt < CloudArt.FailureDuration ||
            completedAt >= 0 && now - completedAt < CompletionDuration;
        // Keep the last frame while the user is typing.
        if (restoreLayer || following || jumping || jumpFramePending || (rainFramePending && !rains) || nextPaint == 0 || now >= nextPaint && (rains || inputQuiet || pressed))
        {
            jumpFramePending = jumping;
            rainFramePending = rains;
            nextPaint = now + (rains ? 25 : animating ? 40 : quotaLoading || now - lastInteraction >= CloudArt.IdleDelay ? 120 : 200);
            using (var g = layer.DrawAt(size)) PaintCompanion(g);
            layer.Present(Handle, 255);
            if (restoreLayer)
                layerVisible = Native.SetWindowPos(Handle, TopmostWindow, fitted.X, fitted.Y, size.Width, size.Height,
                    NoActivate | ShowLayer) && Native.IsWindowVisible(Handle);
        }
    }

    void HideCompanion()
    {
        if (Native.IsWindowVisible(Handle)) Native.ShowWindow(Handle, 0);
        layerVisible = false;
    }

    internal static bool TryFitInArea(Rectangle window, Rectangle workArea, Point desired, Size size, out Point position)
    {
        var area = Rectangle.Intersect(window, workArea);
        position = Point.Empty;
        if (area.Width < size.Width || area.Height < size.Height) return false;
        position = new Point(Math.Min(Math.Max(desired.X, area.Left), area.Right - size.Width),
            Math.Min(Math.Max(desired.Y, area.Top), area.Bottom - size.Height));
        return true;
    }

    bool TryFitInCodex(Rectangle bounds, Point desired, Size size, out Point position)
    {
        var inset = Rectangle.Inflate(bounds, -S(3), -S(3));
        return TryFitInArea(inset, Screen.FromPoint(desired).WorkingArea, desired, size, out position) ||
            TryFitInArea(inset, Screen.FromRectangle(bounds).WorkingArea, desired, size, out position);
    }

    void UpdateToolMotion(CloudActivity sample, long now)
    {
        if (sample == null)
        {
            activeTool = CloudTool.None;
            toolVisibleUntil = 0;
            displayedCall = null;
            displayedToolWhen = default(DateTime);
            toolRunning = false;
            return;
        }
        bool startsNew = sample.ToolWhen >= displayedToolWhen;
        bool resumes = sample.ToolRunning && now >= toolVisibleUntil;
        if (sample.Tool != CloudTool.None && displayedCall != sample.CallId && (startsNew || resumes))
        {
            bool sameGesture = activeTool == sample.Tool && (toolRunning || now < toolVisibleUntil) &&
                activeTool != CloudTool.Compact && activeTool != CloudTool.Delegate;
            displayedCall = sample.CallId;
            displayedToolWhen = sample.ToolWhen;
            activeTool = sample.Tool;
            if (!sameGesture) toolStarted = now;
            toolVisibleUntil = now + ToolHoldDuration;
            if (sample.ToolWhen > seenFailure) failureAt = -10000;
            lastInteraction = now;
        }
        toolRunning = sample.ToolRunning && displayedCall == sample.CallId;
    }

    Point PositionInWindow(Rectangle window)
    {
        if (!freePoint.HasValue)
            return new Point(window.Right - S(ExpandedDisplayWidth) - S(148), window.Top + S(3));

        Point offset = freePoint.Value;
        if (!freePointRelative)
        {
            offset.Offset(-window.Left, -window.Top);
            freePoint = offset;
            freePointRelative = true;
            SavePosition();
        }
        return new Point(window.Left + offset.X, window.Top + offset.Y);
    }

    void StartDrag(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        pressed = true;
        lastInteraction = pressedAt = age.ElapsedMilliseconds;
        dragging = false;
        heldAction = false;
        down = Cursor.Position;
        pointerOffset = new Point(down.X - Left, down.Y - Top);
        Capture = true;
    }

    void MoveDrag(object sender, MouseEventArgs e)
    {
        if (!pressed || heldAction || target == IntPtr.Zero) return;
        var point = Cursor.Position;
        if (!dragging && Math.Abs(point.X - down.X) + Math.Abs(point.Y - down.Y) < S(5)) return;
        Point fitted;
        if (!TryFitInCodex(Native.Bounds(target), new Point(point.X - pointerOffset.X, point.Y - pointerOffset.Y), ClientSize, out fitted))
            return;
        dragging = true;
        Location = fitted;
    }

    void EndDrag(object sender, MouseEventArgs e)
    {
        if (!pressed || e.Button != MouseButtons.Left) return;
        pressed = false;
        Capture = false;
        if (heldAction) { heldAction = false; return; }
        if (!dragging)
        {
            long now = age.ElapsedMilliseconds;
            lastInteraction = jumpAt = now;
            hideAt = now + 10000;
            Tick(sender, e);
            PlayBiu();
            return;
        }
        dragging = false;
        var window = target == IntPtr.Zero ? Rectangle.Empty : Native.Bounds(target);
        if (window.IsEmpty) return;
        freePoint = new Point(Left + S(cloudInset) - window.Left, Top - window.Top);
        freePointRelative = true;
        SavePosition();
    }

    void PlayBiu()
    {
        PlayCue(clickSound);
    }

    static void PlayCue(byte[] samples)
    {
        // Reopen the default output for each cue without waiting on the UI thread.
        Task.Run(() => {
            try
            {
                using (var stream = new MemoryStream(samples, false))
                using (var player = new SoundPlayer(stream)) player.PlaySync();
            }
            catch (InvalidOperationException) { }
            catch (System.IO.IOException) { }
        });
    }

    void PaintCompanion(Graphics g)
    {
        g.ScaleTransform(scale, scale);
        long now = age.ElapsedMilliseconds;
        double bounce = Math.Max(0, Math.Sin(Math.PI * Math.Min(1, (now - jumpAt) / (double)ClickBounceDuration))) * 6;
        var cursor = PointToClient(Cursor.Position);
        var aim = GazeAt(new PointF((cursor.X - S(cloudInset)) / (scale * MascotScale),
            cursor.Y / (scale * MascotScale)), new PointF(22, 30));
        var gaze = eyePosition = eyeTime < 0 ? aim : EaseEyes(eyePosition, aim, now - eyeTime);
        eyeTime = now;
        long celebration = completedAt < 0 ? -1 : now - completedAt;
        int lift = Math.Max((int)Math.Round(bounce), CompletionBounce(celebration));
        bool reconnecting = reconnectAt >= 0;
        bool celebrating = !reconnecting && celebration >= 0 && celebration < CompletionDuration;
        bool idle = !completion.Busy && !celebrating && !dragging && !reconnecting;
        bool night = CloudArt.IsNight(DateTime.Now.Hour);
        long inactive = now - lastInteraction;
        long toolElapsed = now - toolStarted;
        var pose = new CloudPose
        {
            Time = now, Sleeping = CloudArt.IsSleeping(night, idle, inactive),
            DaySpin = CloudArt.DaySpin(night, idle, inactive), DayFish = CloudArt.DayFish(night, idle, inactive),
            ToolElapsed = toolElapsed
        };
        if (activeTool == CloudTool.Delegate || activeTool == CloudTool.Compact)
        {
            int animationLength = activeTool == CloudTool.Delegate ? CloudArt.HandoffDuration : CloudArt.CompactDuration;
            if (activeTool == CloudTool.Compact && toolRunning) toolElapsed %= ToolHoldDuration;
            pose.ToolElapsed = Math.Min(animationLength - 1, toolElapsed * animationLength / ToolHoldDuration);
        }
        pose.RainElapsed = now - rainAt;
        pose.Rain = pose.RainElapsed < CloudArt.RainDuration;
        pose.FailureElapsed = now - failureAt;
        pose.Failed = !reconnecting && pose.FailureElapsed < CloudArt.FailureDuration;
        bool showingTool = toolRunning || now < toolVisibleUntil;
        if (reconnecting)
        {
            pose.Tool = CloudTool.Reconnect;
            pose.ToolElapsed = now - reconnectAt;
            celebration = -1;
        }
        else if (!celebrating && showingTool) pose.Tool = activeTool;
        Draw(g, Expanded, completion.Busy, now % 6500 < 135 && now > 150,
            lift, visualFrame, quota, gaze, celebration, pose, MascotScale, cloudInset, quotaLoading);
    }

    internal static int CompletionBounce(long elapsed)
    {
        int phase = CompletionPhase(elapsed);
        if (phase < 0 || phase >= 520) return 0;
        return (int)Math.Round(9 * Math.Sin(Math.PI * phase / 520.0));
    }

    static int CompletionPhase(long elapsed)
    {
        if (elapsed < 0 || elapsed >= CompletionDuration) return -1;
        int phase = (int)(elapsed % CompletionLoop);
        return phase < CompletionMotion ? phase * 2 / 3 : -1;
    }

    internal static PointF EaseEyes(PointF from, PointF to, long elapsed)
    {
        float blend = (float)(1 - Math.Exp(-Math.Min(32, Math.Max(1, elapsed)) / 34.0));
        return new PointF(from.X + (to.X - from.X) * blend, from.Y + (to.Y - from.Y) * blend);
    }

    internal static PointF GazeAt(PointF cursor, PointF center)
    {
        double dx = cursor.X - center.X, dy = cursor.Y - center.Y;
        double divisor = Math.Max(20, Math.Sqrt(dx * dx + dy * dy));
        return new PointF((float)(3 * dx / divisor), (float)(3 * dy / divisor));
    }

    internal static string FormatCountdown(TimeSpan time)
    {
        long seconds = Math.Max(0, (long)Math.Ceiling(time.TotalSeconds));
        return string.Format("{0:00}:{1:00}:{2:00}", seconds / 3600, (seconds / 60) % 60, seconds % 60);
    }

    internal static int FiveHourInset(Quota quota)
    {
        return quota != null && quota.FiveHour != null ? FiveHourColumnWidth : 0;
    }

    internal static void Draw(Graphics g, bool expanded, bool spinning, bool blink, int bounce, int frame,
        Quota counter, PointF gaze, long celebration, CloudPose pose = default(CloudPose), float mascotScale = 1,
        int cloudInset = 0, bool quotaLoading = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        if (pose.Rain)
        {
            g.ScaleTransform(mascotScale * CloudArt.RainScale, mascotScale * CloudArt.RainScale);
            CloudArt.CodeRain(g, pose.RainElapsed);
            return;
        }
        if (expanded)
        {
            var battery = g.Save();
            g.TranslateTransform(0, (int)Math.Round(HeightDip * (mascotScale - 1) / 2));
            DateTime now = DateTime.UtcNow;
            int weeklyLeft = cloudInset + BatteryLeft + (int)Math.Round(IconWidth * (mascotScale - 1));
            DrawBattery(g, weeklyLeft, counter == null ? null : counter.Weekly, now, WeeklyBattery, quotaLoading ? frame : -1);
            if (cloudInset > 0 && counter != null && counter.FiveHour != null)
                DrawBattery(g, FiveHourBatteryLeft, counter.FiveHour, now, FiveHourBattery);
            g.Restore(battery);
        }
        g.TranslateTransform(cloudInset, 0);
        g.ScaleTransform(mascotScale, mascotScale);
        if (pose.Failed)
        {
            int flinch = pose.FailureElapsed < 440 ? (pose.FailureElapsed / 64 % 2 == 0 ? 1 : -1) : 0;
            CloudArt.FailureCross(g, pose.FailureElapsed);
            DrawCloudBody(g, 2 + flinch, 12 - bounce);
            CloudArt.FrightenedEyes(g, 2 + flinch, 12 - bounce, pose.FailureElapsed);
            return;
        }
        int phase = CompletionPhase(celebration);
        bool cheering = phase >= 0;
        bool coding = pose.Tool == CloudTool.Edit;
        bool searching = pose.Tool == CloudTool.Search;
        bool gallery = pose.Tool == CloudTool.Preview;
        bool reconnecting = pose.Tool == CloudTool.Reconnect;
        bool pettingFish = pose.DayFish > 0 && pose.Tool == CloudTool.None && !cheering;
        bool pondering = spinning && !cheering && pose.Tool == CloudTool.None;
        if (pondering) CloudArt.ThinkingFormulas(g, pose.Time);
        CloudArt.BehindCloud(g, pose.Tool, pose.ToolElapsed);
        if (pose.Tool == CloudTool.Compact) bounce = Math.Max(bounce, CloudArt.CompactLift(pose.ToolElapsed));
        if (gallery) bounce = Math.Max(bounce, CloudArt.GalleryLift(pose.ToolElapsed));
        bool turn = pose.DaySpin > 0 && !pose.Sleeping && pose.Tool == CloudTool.None;
        bool roll = turn || gallery;
        if (turn) bounce = Math.Max(bounce, (int)Math.Round(9 * Math.Sin(Math.PI * pose.DaySpin / CloudArt.SpinDuration)));
        int shake = coding ? ((pose.ToolElapsed / 70) % 2 == 0 ? 2 : -1) : 0;
        int cloudY = 12 - bounce + shake;
        int cloudX = pose.Tool == CloudTool.Browser ? 0 : 2;
        var original = g.Save();
        if (roll)
        {
            g.TranslateTransform(22, cloudY + 20);
            g.RotateTransform(gallery ? 360f * (pose.ToolElapsed % 990) / 990 : 360f * pose.DaySpin / CloudArt.SpinDuration);
            g.TranslateTransform(-22, -cloudY - 20);
        }
        else if (pose.Sleeping)
        {
            float breath = .965f + .035f * (float)Math.Cos(pose.Time * .003);
            g.TranslateTransform(0, 52);
            g.ScaleTransform(1, breath);
            g.TranslateTransform(0, -52);
        }
        if (pose.Sleeping || turn) gaze = Point.Empty;
        else if (pose.Tool == CloudTool.Browser) gaze = new Point(5, 3);
        else if (gallery) gaze = new Point(3, 2);
        else if (searching) gaze = new Point(1, -1);
        else if (pose.Tool == CloudTool.Terminal) gaze = CloudArt.CommandGaze(pose.ToolElapsed);
        else if (pose.Tool == CloudTool.Delegate) gaze = new Point(-3, 3);
        else if (pettingFish) gaze = new Point(3, 3);
        bool eyesClosed = !roll && (blink || pose.Sleeping);
        DrawCloudBody(g, cloudX, cloudY);
        if (reconnecting) CloudArt.FrightenedEyes(g, cloudX, cloudY, pose.ToolElapsed);
        else if (!roll) DrawCloudFace(g, cloudX, cloudY, eyesClosed, bounce > 0, gaze, cheering, coding, searching);
        g.Restore(original);
        if (roll) DrawCloudFace(g, cloudX, cloudY, eyesClosed, bounce > 0, gaze, cheering, coding, searching);
        CloudArt.InFrontOfCloud(g, pose.Tool, pose.ToolElapsed, pose.Sleeping, bounce, pose.Time);
        if (pettingFish) CloudArt.PetFish(g, pose.DayFish);
        int flash = cheering && phase < 630 && phase % 210 < 120 ? phase / 210 : -1;
        if (flash >= 0)
        {
            g.SmoothingMode = SmoothingMode.None;
            using (var light = new SolidBrush(Color.FromArgb(230, 167, 47)))
                for (int i = 0; i < 3; i++)
                {
                    var p = FlashRays[flash, i];
                    g.FillRectangle(light, p.X - 2, p.Y, 5, 1);
                    g.FillRectangle(light, p.X, p.Y - 2, 1, 5);
                    g.FillRectangle(Brushes.White, p.X, p.Y, 1, 1);
                }
        }
        if (pondering)
        {
            g.SmoothingMode = SmoothingMode.None;
            CloudArt.ThinkingHand(g, cloudY, pose.Time);
            for (int i = 0; i < 7; i++)
            {
                var dot = SpinnerRing[(frame + i) % SpinnerRing.Length];
                g.FillRectangle(Brushes.Black, 35 + dot.X, 8 - Math.Min(2, bounce) + dot.Y, 2, 2);
            }
        }
    }

    sealed class BatteryPalette
    {
        internal readonly Color Empty, Charge, Border, Value, Clock;

        internal BatteryPalette(Color empty, Color charge, Color border, Color value, Color clock)
        {
            Empty = empty;
            Charge = charge;
            Border = border;
            Value = value;
            Clock = clock;
        }
    }

    static void DrawBattery(Graphics g, int left, QuotaWindow quota, DateTime now, BatteryPalette palette, int loadingFrame = -1)
    {
        var timeLeft = quota == null ? TimeSpan.Zero : quota.Reset - now;
        string remaining = timeLeft > TimeSpan.Zero ? quota.Left + "%" : "--%";
        string reset = quota == null ? "--:--:--" : FormatCountdown(timeLeft);
        float level = timeLeft > TimeSpan.Zero ? quota.Left / 100f : 0f;
        int labelX = left + (BatteryWidth - PixelWidth(remaining)) / 2;
        int clockX = left + (BatteryWidth - PixelWidth(reset)) / 2;
        int capX = left + BatteryWidth + 2;
        int capY = BatteryTop + (BatteryHeight - 8) / 2;
        int textY = BatteryTop + (BatteryHeight - GlyphHeight) / 2;
        using (var shell = RoundedRectangle(left, BatteryTop, BatteryWidth, BatteryHeight, 5))
        using (var cap = new GraphicsPath())
        using (var empty = new SolidBrush(palette.Empty))
        using (var charge = new SolidBrush(palette.Charge))
        using (var terminal = new SolidBrush(palette.Border))
        using (var border = new Pen(terminal, 2f))
        using (var value = new SolidBrush(palette.Value))
        using (var time = new SolidBrush(palette.Clock))
        {
            g.SmoothingMode = SmoothingMode.None;
            g.FillPath(empty, shell);
            cap.AddLine(capX, capY, capX + 1, capY);
            cap.AddArc(capX - 3, capY, 8, 8, 270, 180);
            cap.AddLine(capX + 1, capY + 8, capX, capY + 8);
            cap.CloseFigure();
            g.FillPath(terminal, cap);
            int chargeWidth = (int)Math.Round((BatteryWidth - 6) * level);
            if (chargeWidth > 0)
            {
                using (var fill = RoundedRectangle(left + 3, BatteryTop + 3, chargeWidth, BatteryHeight - 6, 3))
                    g.FillPath(charge, fill);
            }
            g.DrawPath(border, shell);
            if (loadingFrame >= 0)
            {
                int activeDot = loadingFrame / 2 % 3;
                int centerX = left + BatteryWidth / 2;
                int centerY = BatteryTop + BatteryHeight / 2;
                for (int dot = 0; dot < 3; dot++)
                    g.FillRectangle(dot == activeDot ? value : charge, centerX - 2 + (dot - 1) * 7,
                        centerY - (dot == activeDot ? 4 : 2), 4, 4);
                return;
            }
            DrawPixels(g, remaining, labelX, textY, value);
            DrawPixels(g, reset, clockX, ClockTop, time);
        }
    }

    static GraphicsPath RoundedRectangle(float x, float y, float width, float height, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(width, height));
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + width - d, y, d, d, 270, 90);
        path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
        path.AddArc(x, y + height - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static int GlyphWidth(char glyph) { return glyph == ':' ? 2 : 6; }

    static int PixelWidth(string text)
    {
        return text.Sum(glyph => GlyphWidth(glyph) + 1) - 1;
    }

    static void DrawPixels(Graphics g, string text, int x, int y, Brush color)
    {
        foreach (char glyph in text)
        {
            int index = BatteryGlyphs.IndexOf(glyph);
            int width = GlyphWidth(glyph);
            if (index >= 0)
                for (int row = 0; row < GlyphHeight; row++)
                    for (int col = 0; col < width; col++)
                        if ((PixelRows[index, row] & (1 << (width - col - 1))) != 0)
                            g.FillRectangle(color, x + col, y + row, 1, 1);
            x += width + 1;
        }
    }

    static Bitmap LoadCloud()
    {
        using (var resource = typeof(Widget).Assembly.GetManifestResourceStream("CodexCloudLogo"))
        using (var original = new Bitmap(resource))
        {
            int left = original.Width, top = original.Height, right = -1, bottom = -1;
            for (int y = 0; y < original.Height; y++)
                for (int x = 0; x < original.Width; x++)
                    if (original.GetPixel(x, y).A >= 12)
                    {
                        left = Math.Min(left, x);
                        top = Math.Min(top, y);
                        right = Math.Max(right, x);
                        bottom = Math.Max(bottom, y);
                    }

            int sourceWidth = right - left + 1, sourceHeight = bottom - top + 1;
            const int spriteSize = CloudSize * 3;
            double scale = Math.Min((double)spriteSize / sourceWidth, (double)spriteSize / sourceHeight);
            int width = (int)Math.Round(sourceWidth * scale), height = (int)Math.Round(sourceHeight * scale);
            int insetX = (spriteSize - width) / 2, insetY = (spriteSize - height) / 2;
            var pixels = new Bitmap(spriteSize, spriteSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int sourceX = left + (int)((x + 0.5) * sourceWidth / width);
                    int sourceY = top + (int)((y + 0.5) * sourceHeight / height);
                    byte opacity = original.GetPixel(sourceX, sourceY).A;
                    if (opacity > 0) pixels.SetPixel(insetX + x, insetY + y, Color.FromArgb(opacity, CloudColor));
                }
            return pixels;
        }
    }

    static void DrawCloudBody(Graphics g, int x, int y)
    {
        var interpolation = g.InterpolationMode;
        var offset = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(Cloud, new Rectangle(x, y, CloudSize, CloudSize));
        g.InterpolationMode = interpolation;
        g.PixelOffsetMode = offset;
    }

    static void DrawCloudFace(Graphics g, int x, int y, bool blink, bool bouncing, PointF gaze, bool cheering, bool coding,
        bool searching)
    {
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (cheering)
        {
            CloudArt.Chevron(g, x + 9.5f, y + 14, 1, 9, 2.6f);
            CloudArt.Chevron(g, x + 28.5f, y + 14, -1, 9, 2.6f);
        }
        else if (coding)
        {
            CloudArt.CodexFace(g, x, y);
        }
        else if (searching)
        {
            float eye = y + 17 + gaze.Y;
            CloudArt.PixelEye(g, x + 10 + gaze.X, eye, 4, 5);
            CloudArt.PixelEye(g, x + 24 + gaze.X, eye - 1, 4, 6);
            g.FillRectangle(Brushes.White, x + 24 + gaze.X, eye - 4.75f, 2, .8f);
            g.FillRectangle(Brushes.White, x + 26 + gaze.X, eye - 5.25f, 2.4f, .8f);
        }
        else if (blink && !bouncing)
        {
            CloudArt.PixelEye(g, x + 10 + gaze.X, y + 18 + gaze.Y, 5.5f, 1.7f);
            CloudArt.PixelEye(g, x + 24 + gaze.X, y + 18 + gaze.Y, 5.5f, 1.7f);
        }
        else
        {
            float eyeY = y + (bouncing ? 13 : 16) + gaze.Y;
            CloudArt.PixelEye(g, x + 10 + gaze.X, eyeY, 4, 6);
            CloudArt.PixelEye(g, x + 24 + gaze.X, eyeY, 4, 6);
        }
        g.SmoothingMode = smoothing;
    }
}
