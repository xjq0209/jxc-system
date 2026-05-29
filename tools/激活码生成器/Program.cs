using System.Security.Cryptography;
using System.Text;

// 激活码生成工具
// 用法: dotnet run <机器码>
// 输出: 激活码

if (args.Length == 0)
{
    Console.WriteLine("用法: dotnet run <机器码>");
    Console.WriteLine("示例: dotnet run A1B2C3D4E5F6...");
    return;
}

var machineCode = args[0].Trim();

// 密钥必须与 ActivationService.cs 中一致
var keySeed = "JxcAct2026!@#SecureKey";
var keyOffsets = new[] { 3, 7, 1, 9, 4, 2, 8, 6, 0, 5 };
var sb = new StringBuilder();
foreach (var o in keyOffsets) { if (o < keySeed.Length) sb.Append(keySeed[o]); }
var key = sb.ToString();

var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(machineCode));
var code = Convert.ToHexString(hash).Substring(0, 20).ToUpperInvariant();

Console.WriteLine($"机器码: {machineCode}");
Console.WriteLine($"激活码: {code}");
Console.WriteLine();
Console.WriteLine("将激活码发给客户，客户在「关于」页面输入即可激活。");
