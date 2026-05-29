using System.Diagnostics;
using System.IO;
using System.Text;

namespace JxcClient;

/// <summary>
/// 简单文件日志 — 写入 logs/client-YYYY-MM-DD.log
/// </summary>
public static class Log
{
    private static readonly string LogDir;

    static Log()
    {
        LogDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
        Directory.CreateDirectory(LogDir);
    }

    public static void Info(string message)
    {
        Write("INFO", message);
    }

    public static void Error(string message)
    {
        Write("ERROR", message);
    }

    public static void Error(string message, Exception ex)
    {
        Write("ERROR", message);
        Write("ERROR", ex.ToString());
    }

    private static void Write(string level, string message)
    {
        try
        {
            var file = Path.Combine(LogDir, $"client-{DateTime.Now:yyyy-MM-dd}.log");
            var line = $"[{DateTime.Now:HH:mm:ss.fff}] [{level}] {message}";
            File.AppendAllText(file, line + Environment.NewLine, Encoding.UTF8);

            // 限制日志文件行数，超过 10000 行截断前半
            var lines = File.ReadAllLines(file);
            if (lines.Length > 10000)
            {
                File.WriteAllLines(file, lines.Skip(lines.Length - 5000), Encoding.UTF8);
            }
        }
        catch
        {
            // 写日志失败不影响主程序
        }
    }
}
