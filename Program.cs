using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

if (args.Length == 2 && args[0] == "--index")
{
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(DemoIndex.Read(File.ReadAllBytes(args[1]))));
    return;
}
string Option(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
var game = Option("--tribes") ?? Environment.GetEnvironmentVariable("TRIBES_HOME");
var opened = new List<FileInfo>();
for (int i = 0; i < args.Length; ++i)
{
    if (args[i] is "--tribes" or "--ffmpeg") { ++i; continue; }
    if (!args[i].EndsWith(".rec", StringComparison.OrdinalIgnoreCase)) continue;
    var file = new FileInfo(args[i]);
    if (!file.Exists) { Console.Error.WriteLine("Recording not found: " + file.FullName); continue; }
    opened.Add(file);
    if (game == null && file.Directory?.Parent is { } parent && File.Exists(Path.Combine(parent.FullName, "Tribes.exe")))
        game = parent.FullName;
}
var ffmpeg = Option("--ffmpeg") ?? Environment.GetEnvironmentVariable("FFMPEG_PATH") ?? "ffmpeg";
if (ffmpeg == "ffmpeg" && OperatingSystem.IsWindows())
{
    string shotcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Shotcut", "ffmpeg.exe");
    if (File.Exists(shotcut)) ffmpeg = shotcut;
}
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = Array.Empty<string>(), WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot") });
builder.WebHost.ConfigureKestrel(k => {
    k.Listen(IPAddress.Loopback, 0);
    k.Limits.MaxRequestBodySize = null;
});
var app = builder.Build();
var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
app.Use(async (ctx, next) => {
    if (ctx.Request.Host.Host != "127.0.0.1") { ctx.Response.StatusCode = 403; return; }
    if (ctx.Request.Path.StartsWithSegments("/api") && ctx.Request.Headers["X-Studio-Key"] != token)
    { ctx.Response.StatusCode = 403; return; }
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    try { await next(); }
    catch (Exception e) when (!ctx.Response.HasStarted && !ctx.RequestAborted.IsCancellationRequested)
    {
        ctx.Response.StatusCode = e is BadHttpRequestException b ? b.StatusCode : 400;
        await ctx.Response.WriteAsync(e.Message);
    }
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/api/opened", () => opened.Select((f, i) => new { id = i, f.Name, modified = new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds() }));
app.MapGet("/api/opened/{id:int}", (int id) => id >= 0 && id < opened.Count
    ? Results.File(opened[id].FullName, "application/octet-stream") : Results.NotFound());
app.MapPost("/api/index", async (HttpRequest req) => {
    var bytes = await RecordingBody(req);
    return Results.Json(DemoIndex.Read(bytes));
});
app.MapPost("/api/native", async (HttpRequest req) => {
    if (string.IsNullOrEmpty(game)) throw new InvalidOperationException("Set TRIBES_HOME to the folder that contains Tribes.exe. Restart Demo Studio.");
    var bytes = await RecordingBody(req);
    string at = req.Query["at"];
    double time = 0;
    if (at != null && (!double.TryParse(at, NumberStyles.Float, CultureInfo.InvariantCulture, out time) || !double.IsFinite(time) || time < 0))
        throw new InvalidDataException("Invalid playback time.");
    NativePlayback.Start(game, bytes, time);
    return Results.Ok();
});
app.MapPost("/api/{operation:regex(^(export|finalize)$)}", async (HttpContext ctx, string operation) => {
    var query = ctx.Request.Query;
    bool finalize = operation == "finalize";
    string format = finalize ? "webm" : query["format"].ToString();
    if (!finalize && format != "mp4" && format != "mkv") throw new InvalidDataException("Select MP4 or MKV.");
    double Number(string name) => double.TryParse(query[name], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v)
        ? v : throw new InvalidDataException("Invalid clip time.");
    double start = finalize ? 0 : Number("start"), end = finalize ? 0 : Number("end");
    if (!finalize && (start < 0 || end <= start)) throw new InvalidDataException("Set the end after the start.");
    var cancel = ctx.RequestAborted;
    var folder = Directory.CreateTempSubdirectory("t1-clip-");
    try
    {
        string input = Path.Combine(folder.FullName, "capture"), output = Path.Combine(folder.FullName, "clip." + format);
        await using (var f = File.Create(input)) await ctx.Request.Body.CopyToAsync(f, cancel);
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var arg in new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-protocol_whitelist","file,pipe",
            "-format_whitelist","matroska,webm,mov,mp4,m4a,3gp,3g2,mj2,avi", "-ss", start.ToString("R", CultureInfo.InvariantCulture),
            "-i", input, "-map", "0:v:0", "-map", "0:a:0?" }) info.ArgumentList.Add(arg);
        var encoding = finalize ? new[] { "-c", "copy" } : new[] {
            "-t", (end - start).ToString("R", CultureInfo.InvariantCulture), "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2",
            "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac" };
        foreach (var arg in encoding) info.ArgumentList.Add(arg);
        info.ArgumentList.Add(output);
        using var process = Process.Start(info);
        using var stop = cancel.Register(() => { try { process.Kill(true); } catch (InvalidOperationException) {} });
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(cancel);
        if (process.ExitCode != 0) throw new InvalidDataException("FFmpeg could not export the clip. " + await error);
        ctx.Response.ContentType = finalize ? "video/webm" : format == "mp4" ? "video/mp4" : "video/x-matroska";
        ctx.Response.ContentLength = new FileInfo(output).Length;
        await ctx.Response.SendFileAsync(output, cancel);
    }
    finally { folder.Delete(true); }
});
await app.StartAsync();
var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single() + "/#" + token;
Console.WriteLine("Open Demo Studio: " + url);
if (!args.Contains("--no-browser")) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
await app.WaitForShutdownAsync();

static async Task<byte[]> RecordingBody(HttpRequest req)
{
    const int limit = 128 * 1024 * 1024;
    if (req.ContentLength > limit) throw new BadHttpRequestException("The recording exceeds 128 MiB.", 413);
    using var data = new MemoryStream();
    byte[] block = new byte[65536];
    int n;
    while ((n = await req.Body.ReadAsync(block, req.HttpContext.RequestAborted)) > 0)
    {
        if (data.Length + n > limit) throw new BadHttpRequestException("The recording exceeds 128 MiB.", 413);
        data.Write(block, 0, n);
    }
    return data.ToArray();
}
