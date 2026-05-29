using System.Diagnostics;
using System.Text;

namespace JxcApi.Middleware;

/// <summary>
/// 请求日志中间件 — 记录每次 API 请求到 logs/api-YYYY-MM-DD.log
/// </summary>
public class RequestLogMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _logDir;

    public RequestLogMiddleware(RequestDelegate next, string logDir)
    {
        _next = next;
        _logDir = logDir;
        Directory.CreateDirectory(_logDir);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        var method = context.Request.Method;
        var path = context.Request.Path + context.Request.QueryString;

        try
        {
            await _next(context);
            sw.Stop();

            if (context.Response.StatusCode >= 400)
            {
                WriteLog($"[{GetTimestamp()}] {method} {path} → {context.Response.StatusCode} ({sw.ElapsedMilliseconds}ms)");
            }
        }
        catch (Exception ex)
        {
            sw.Stop();
            WriteLog($"[{GetTimestamp()}] {method} {path} → 500 ({sw.ElapsedMilliseconds}ms) [ERROR] {ex.GetType().Name}: {ex.Message}");
            WriteLog(ex.ToString());
            throw; // 让 ASP.NET Core 的异常处理中间件继续处理
        }
    }

    private static readonly object _logLock = new();

    private void WriteLog(string message)
    {
        try
        {
            var file = Path.Combine(_logDir, $"api-{DateTime.Now:yyyy-MM-dd}.log");
            lock (_logLock)
            {
                File.AppendAllText(file, message + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch { /* 日志写入失败不中断程序 */ }
    }

    private static string GetTimestamp() => DateTime.Now.ToString("HH:mm:ss.fff");
}
