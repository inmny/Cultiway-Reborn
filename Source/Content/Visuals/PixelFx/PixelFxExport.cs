using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PixelFx;
using UnityEngine;

namespace Cultiway.Content.Visuals.PixelFx;

/// <summary>在游戏实际画完之后录制，生成能离线打开的普通 HTML。</summary>
public static class PixelFxExport
{
    /// <summary>一个镜头只对应一份导出。</summary>
    private static PixelFxRecorder active;
    /// <summary>公开最后一次导出结果，供按钮与演示脚本查询。</summary>
    public static string LastExport { get; private set; }
    /// <summary>最近一次不能继续的原因，正常完成时为空。</summary>
    public static string LastError { get; private set; }
    /// <summary>是否还有录制或视频编码正在进行。</summary>
    public static bool Recording => active != null;

    /// <summary>选取当前场景的一段实际画面。</summary>
    public static string Begin(string title, float seconds = 5, int fps = 24, string folder = null,
        object settings = null, Action<string, string> completed = null)
        => Begin(title, seconds, fps, folder, settings, completed, null, null);

    /// <summary>从编辑器的游戏内预演纹理录制，保存本次草稿与预演时钟。</summary>
    internal static string BeginPreview(string title, RenderTexture image, Func<double> clock, float seconds,
        object settings, Action<string, string> completed) =>
        Begin(title, seconds, 24, null, settings, completed, image, clock);

    private static string Begin(string title, float seconds, int fps, string folder, object settings,
        Action<string, string> completed, RenderTexture preview, Func<double> clock)
    {
        if (active != null) throw new InvalidOperationException("已有正在导出的画面");
        if (World.world == null || !MapBox.isRenderGameplay())
            throw new InvalidOperationException("进入世界后才能导出画面");
        if (float.IsNaN(seconds) || seconds <= 0 || seconds > 60 || fps < 1 || fps > 60)
            throw new ArgumentOutOfRangeException(nameof(seconds), "录像时长为 0 至 60 秒，帧率为 1 至 60");
        string root = folder ?? Path.Combine(Application.persistentDataPath, "Cultiway", "PixelFx");
        string output = Path.GetFullPath(Path.Combine(root,
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6)));
        Directory.CreateDirectory(Path.Combine(output, "frames"));
        LastError = null;
        LastExport = null;
        JToken details = settings == null ? null : JToken.FromObject(settings);
        active = new GameObject("PixelFxRecorder").AddComponent<PixelFxRecorder>();
        active.Begin(title, output, seconds, fps, details, completed, preview, clock);
        return output;
    }

    /// <summary>完成当前录制，已录下的帧交给编码器。</summary>
    public static void End() => active?.StopRecording();

    /// <summary>按实际提交的方向和像素片大小记录外沿。</summary>
    internal static void Pixels(long actor, long cast, string ability, string form, string painter,
        IReadOnlyList<PixelDraw> pieces, int first = 0, bool fallback = false)
    {
        if (!Recording) return;
        for (int i = first; i < pieces.Count; i++)
        {
            PixelDraw piece = pieces[i];
            if (piece.Tint.A == 0 || piece.Image == null) continue;
            var p = piece.Position;
            var extent = System.Numerics.Vector3.Abs(piece.Right) + System.Numerics.Vector3.Abs(piece.Up);
            Drawn(actor, cast, ability, form, painter, new Vector3(p.X, p.Y, p.Z),
                new Vector3(extent.X, extent.Y, extent.Z), fallback);
        }
    }

    internal static void Drawn(long actor, long cast, string ability, string form, string painter,
        Vector3 center, Vector3 size, bool fallback = false) =>
        active?.Trace(actor, cast, ability, form, painter, center, size, fallback);

    /// <summary>只记已确认事件，录制以外没有额外开销。</summary>
    internal static void Note(string ability, long cast, in EffectEvent value) => active?.Note(ability, cast, in value);

    /// <summary>世界卸载时停止采集旧世界，已经录下的帧仍可浏览。</summary>
    internal static void Clear() => active?.StopRecording("世界切换前取得的画面");

    /// <summary>发布完成路径或明确的失败原因。</summary>
    internal static void Finish(PixelFxRecorder recorder, string output, string error)
    {
        if (active != recorder) return;
        LastExport = output;
        LastError = error;
        active = null;
    }

    /// <summary>把多个独立导出的单招或视角组成总览。</summary>
    public static string WriteGallery(string output, string title, IEnumerable<string> cases)
    {
        output = Directory.CreateDirectory(output).FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var html = new StringBuilder(Header(title));
        html.Append("<div class=\"clips\">");
        foreach (string entry in cases)
        {
            string child = Path.GetFullPath(Path.Combine(output, entry));
            if (Path.GetDirectoryName(child) != output || !File.Exists(Path.Combine(child, "index.html")))
                throw new ArgumentException("总览条目必须是当前目录中的已完成导出：" + entry, nameof(cases));
            string relative = Uri.EscapeDataString(entry);
            var record = JObject.Parse(File.ReadAllText(Path.Combine(child, "record.json")));
            html.Append("<section><h2><a href=\"").Append(relative).Append("/index.html\">")
                .Append(WebUtility.HtmlEncode((string)record["title"])).Append("</a></h2>");
            html.Append("<p>").Append(WebUtility.HtmlEncode((string)record["view"])).Append("</p>");
            if (File.Exists(Path.Combine(child, "battle.mp4")))
                html.Append("<video controls preload=\"metadata\" src=\"").Append(relative).Append("/battle.mp4\"></video>");
            html.Append("</section>");
        }

        string path = Path.Combine(output, "index.html");
        File.WriteAllText(path, html.Append("</div></body></html>").ToString(), new UTF8Encoding(false));
        return path;
    }

    /// <summary>输出可离线浏览的页面壳。</summary>
    internal static string Header(string title)
    {
        string escaped = WebUtility.HtmlEncode(title);
        return "<!doctype html><html lang=\"zh-CN\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\">"
               + "<title>" + escaped + "</title><style>body{max-width:1100px;margin:24px auto;padding:0 16px;background:#171b18;"
               + "color:#eee;font:16px system-ui}a{color:#e7bf71}video,img{width:100%;height:auto}section{margin:24px 0}"
               + "video{background:#111}p{line-height:1.6}li{margin:6px 0}"
               + ".clips{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,420px),1fr));gap:16px}"
               + "</style><body><h1>" + escaped + "</h1>";
    }
}

/// <summary>主线程按显示帧读取屏幕，视频编码可在后台完成。</summary>
internal sealed class PixelFxRecorder : MonoBehaviour
{
    /// <summary>导出使用的显示名称和目录。</summary>
    private string title, output, view;
    /// <summary>实际画面对应的世界和录制间隔。</summary>
    private double startWorld;
    private float seconds;
    private int fps, frameCount;
    /// <summary>是否已经提前结束采集。</summary>
    private bool stopping;
    private string stopReason;
    private JToken settings;
    private Action<string, string> completed;
    private RenderTexture preview;
    private Func<double> clock;
    /// <summary>相机、世界时钟与录制时点保持对应。</summary>
    private readonly List<double> frameTimes = new();
    private readonly List<float> displayTimes = new();
    private readonly List<string> frameViews = new();
    /// <summary>确认事件和实际联系点，供导出关键帧与复验。</summary>
    private readonly List<ExportEvent> events = new();
    private readonly Dictionary<(long, long, string, string, string, bool), RenderTrace> traces = new();

    /// <summary>同一施放相同画法只留一条，记录最大一片的实际三轴尺寸和出现位置。</summary>
    private sealed class RenderTrace
    {
        public long Actor, Cast;
        public string Ability, Form, Painter;
        public bool Fallback;
        public double First, Last;
        public float[] Point = new float[3], Size = new float[3];
    }

    internal void Trace(long actor, long cast, string ability, string form, string painter,
        Vector3 point, Vector3 size, bool fallback)
    {
        if (clock != null || stopReason != null || frozen) return;
        var key = (actor, cast, ability, form, painter, fallback);
        double now = TimePoint();
        if (!traces.TryGetValue(key, out var trace))
        {
            trace = new RenderTrace { Actor = actor, Cast = cast, Ability = ability, Form = form,
                Painter = painter, Fallback = fallback, First = now };
            traces.Add(key, trace);
        }
        trace.Last = now;
        if (size.sqrMagnitude <= new Vector3(trace.Size[0], trace.Size[1], trace.Size[2]).sqrMagnitude) return;
        for (int i = 0; i < 3; i++)
        {
            trace.Point[i] = point[i];
            trace.Size[i] = size[i];
        }
    }

    private bool frozen;

    /// <summary>开始在帧末读图。</summary>
    internal void Begin(string label, string directory, float duration, int rate, JToken details,
        Action<string, string> callback, RenderTexture image, Func<double> previewTime)
    {
        title = string.IsNullOrWhiteSpace(label) ? "像素斗法实机预览" : label;
        output = directory;
        seconds = duration;
        fps = rate;
        settings = details;
        completed = callback;
        preview = image;
        clock = previewTime;
        startWorld = TimePoint();
        view = ViewName();
        StartCoroutine(Capture());
    }

    /// <summary>停止当前世界的录制。</summary>
    internal void StopRecording(string reason = null)
    {
        stopping = true;
        stopReason = reason ?? stopReason;
    }

    /// <summary>保存实际事件坐标，避免序列化游戏对象。</summary>
    internal void Note(string ability, long cast, in EffectEvent value)
    {
        if (clock == null) events.Add(new ExportEvent(ability, cast, frameCount, value));
    }

    /// <summary>按实际显示时点录制，帧完成后生成网页。</summary>
    private IEnumerator Capture()
    {
        Texture2D buffer = null;
        float startedAt = Time.realtimeSinceStartup;
        float next = startedAt;
        string error = null;
        while (!stopping && Time.realtimeSinceStartup - startedAt < seconds)
        {
            yield return new WaitForEndOfFrame();
            if (stopping || Time.realtimeSinceStartup < next) continue;
            try
            {
                if (clock != null && (preview == null || !preview.IsCreated()))
                {
                    error = "预演关闭前取得的画面";
                    break;
                }
                int width = preview == null ? Screen.width : preview.width;
                int height = preview == null ? Screen.height : preview.height;
                buffer ??= new Texture2D(width, height, TextureFormat.RGB24, false);
                if (width != buffer.width || height != buffer.height)
                {
                    error = "录制期间画面大小改变";
                    break;
                }

                RenderTexture target = RenderTexture.active;
                try
                {
                    if (preview != null) RenderTexture.active = preview;
                    buffer.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                }
                finally { RenderTexture.active = target; }
                File.WriteAllBytes(Path.Combine(output, FramePath(frameCount)), buffer.EncodeToPNG());
                frameTimes.Add(TimePoint());
                displayTimes.Add(Time.realtimeSinceStartup - startedAt);
                frameViews.Add(ViewName());
                frameCount++;
                next = Time.realtimeSinceStartup + 1f / fps;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                break;
            }
        }

        if (buffer != null) Destroy(buffer);
        error ??= stopReason;
        if (frameCount == 0 && error == null) error = "没有取得可以导出的帧";
        frozen = true;
        RenderTrace[] drawings = traces.Values.ToArray();
        ExportEvent[] facts = events.ToArray();
        double[] times = frameTimes.ToArray();
        float[] display = displayTimes.ToArray();
        string[] views = frameViews.ToArray();
        string[] modules = [typeof(PixelFxPresentation).Assembly.ManifestModule.ModuleVersionId.ToString()];
        Task<string> finish = Task.Run(() => WriteExport(error, facts, drawings, times, display, views, modules));
        while (!finish.IsCompleted) yield return null;
        string failure = finish.IsFaulted ? finish.Exception?.GetBaseException().Message : finish.Result;
        PixelFxExport.Finish(this, output, failure);
        if (failure != null) UnityEngine.Debug.LogWarning("[PixelFX] " + failure);
        completed?.Invoke(output, failure);
        Destroy(gameObject);
    }

    private double TimePoint() => clock?.Invoke() ?? World.world.getCurWorldTime();

    private string ViewName() => clock != null ? "草稿预演" : "原版";

    /// <summary>固定一个机器可读的帧名。</summary>
    private static string FramePath(int frame) => "frames/frame_" + frame.ToString("D5", CultureInfo.InvariantCulture) + ".png";

    /// <summary>写入原生网页、现场记录和视频；编码失败仍能查看原始截图。</summary>
    private string WriteExport(string error, ExportEvent[] facts, RenderTrace[] drawings, double[] times, float[] display,
        string[] views, string[] modules)
    {
        bool video = false;
        if (times.Length > 0)
        {
            try
            {
                var timeline = new StringBuilder("ffconcat version 1.0\n");
                for (int i = 0; i < display.Length; i++)
                {
                    float length = i + 1 < display.Length ? display[i + 1] - display[i] : 1f / fps;
                    timeline.Append("file '").Append(FramePath(i)).Append("'\nduration ")
                        .Append(Math.Max(.001f, length).ToString("0.######", CultureInfo.InvariantCulture)).Append('\n');
                }
                timeline.Append("file '").Append(FramePath(display.Length - 1)).Append("'\n");
                File.WriteAllText(Path.Combine(output, "frames.ffconcat"), timeline.ToString(), new UTF8Encoding(false));
                using Process process = Process.Start(new ProcessStartInfo
                {
                    FileName = "ffmpeg",
                    Arguments = "-y -v error -f concat -safe 1 -i frames.ffconcat -c:v libx264 -threads 2 -fps_mode vfr "
                        + "-vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -pix_fmt yuv420p -movflags +faststart battle.mp4",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    WorkingDirectory = output
                });
                string encodingError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                video = process.ExitCode == 0;
                if (!video) error = JoinError(error, "视频编码失败：" + encodingError.Trim());
            }
            catch (Exception exception) { error = JoinError(error, "视频编码失败：" + exception.Message); }
        }

        var html = new StringBuilder(PixelFxExport.Header(title));
        html.Append("<p>").Append(string.Join(" / ", views.Distinct())).Append(" · ")
            .Append(times.Length).Append(" 帧</p>");
        if (error != null) html.Append("<p>").Append(WebUtility.HtmlEncode(error)).Append("</p>");
        if (video) html.Append("<video controls preload=\"metadata\" src=\"battle.mp4\"></video>");
        else if (times.Length > 0) html.Append("<img alt=\"实机首帧\" src=\"").Append(FramePath(0)).Append("\">");
        html.Append("<p><a href=\"record.json\">施放与接触记录</a></p>");
        if (times.Length > 0 && facts.Length > 0)
        {
            html.Append("<h2>确认事件</h2><ul>");
            foreach (ExportEvent fact in facts.Take(64))
                html.Append("<li><a href=\"").Append(FramePath(Math.Min(fact.Frame, times.Length - 1))).Append("\">")
                    .Append(WebUtility.HtmlEncode(fact.Kind + " · " + fact.Ability))
                    .Append("</a></li>");
            html.Append("</ul>");
        }

        File.WriteAllText(Path.Combine(output, "record.json"), JsonConvert.SerializeObject(
            new { title, view, startWorld, fps, settings, frameTimes = times, displayTimes = display, views,
                modules, events = facts, drawings, error }, Formatting.Indented));
        File.WriteAllText(Path.Combine(output, "index.html"), html.Append("</body></html>").ToString(), new UTF8Encoding(false));
        return error;
    }

    private static string JoinError(string previous, string current) =>
        previous == null ? current : previous + "；" + current;

    /// <summary>只保存能够独立复验的事件值。</summary>
    private sealed class ExportEvent
    {
        public readonly string Ability, Kind;
        public readonly long Cast;
        public readonly int Frame, Node, Sequence;
        public readonly double Time;
        public readonly float[] Point, Direction;
        public readonly long Source, Target;
        public readonly string Marker;
        public readonly float Strength;

        internal ExportEvent(string ability, long cast, int frame, in EffectEvent value)
        {
            Ability = ability;
            Kind = value.Kind.ToString();
            Cast = cast;
            Frame = frame;
            Time = value.Time;
            Point = new[] { value.Point.X, value.Point.Y, value.Point.Z };
            Direction = new[] { value.Direction.X, value.Direction.Y, value.Direction.Z };
            Node = value.Node;
            Sequence = value.Sequence;
            Source = value.Source;
            Target = value.Target;
            Marker = value.Marker;
            Strength = value.Strength;
        }
    }
}
