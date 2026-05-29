using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace JxcClient.Services;

/// <summary>
/// 激活码服务 — HMAC-SHA256 离线激活
/// 
/// 激活码 = HMAC-SHA256(密钥, 机器码) 的前 20 位 hex
/// 验证时用同样的密钥和机器码重新计算比对
/// 
/// 开发者用 tools/激活码生成器/ 生成激活码发给客户
/// </summary>
public static class ActivationService
{
    // 密钥分拆存放，防简单搜索
    private static readonly char[] KeySeed = "JxcAct2026!@#SecureKey".ToCharArray();
    private static readonly int[] KeyOffsets = { 3, 7, 1, 9, 4, 2, 8, 6, 0, 5 };

    private static string GetSecretKey()
    {
        var sb = new StringBuilder();
        foreach (var offset in KeyOffsets)
            if (offset < KeySeed.Length) sb.Append(KeySeed[offset]);
        return sb.ToString();
    }

    public static bool Validate(string machineCode, string activationCode)
    {
        if (string.IsNullOrWhiteSpace(machineCode) || string.IsNullOrWhiteSpace(activationCode))
            return false;
        return string.Equals(activationCode.Trim().ToUpperInvariant(),
            GenerateCode(machineCode).ToUpperInvariant());
    }

    public static string GenerateCode(string machineCode)
    {
        var key = GetSecretKey();
        var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(machineCode));
        return Convert.ToHexString(hash)[..20].ToUpperInvariant();
    }

    public static bool IsActivated(string baseDir)
    {
        try
        {
            var file = Path.Combine(baseDir, "activated.key");
            if (!File.Exists(file)) return false;
            var content = File.ReadAllText(file, Encoding.UTF8).Trim();
            return Validate(MachineId.Get(), content);
        }
        catch { return false; }
    }

    public static bool Activate(string baseDir, string activationCode)
    {
        try
        {
            if (!Validate(MachineId.Get(), activationCode)) return false;
            File.WriteAllText(Path.Combine(baseDir, "activated.key"), activationCode, Encoding.UTF8);
            return true;
        }
        catch { return false; }
    }
}

/// <summary>
/// 设备唯一标识生成
/// </summary>
public static class MachineId
{
    public static string Get()
    {
        var parts = new List<string>();
        try { foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady)) { var v = d.VolumeLabel; if (!string.IsNullOrEmpty(v)) parts.Add(v); } } catch { }
        parts.Add(Environment.UserName ?? "unknown");
        try
        {
            using var s = new System.Management.ManagementObjectSearcher("SELECT MacAddress FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled=True");
            foreach (var mo in s.Get()) { var mac = mo["MacAddress"]?.ToString(); if (!string.IsNullOrEmpty(mac)) parts.Add(mac.Replace(":", "").Replace("-", "").ToUpperInvariant()); }
        }
        catch { }
        var raw = string.Join("-", parts);
        using var sha256 = SHA256.Create();
        return Convert.ToHexString(sha256.ComputeHash(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }
}
