using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using JxcApi.Data;

var baseDir = AppContext.BaseDirectory;
var logDir = Path.Combine(baseDir, "logs");
Directory.CreateDirectory(logDir);

// ── JWT 密钥：首次运行自动生成随机密钥并保存到 jwt.key ──
var jwtKeyFile = Path.Combine(baseDir, "jwt.key");
string jwtKey;
if (File.Exists(jwtKeyFile))
{
    jwtKey = File.ReadAllText(jwtKeyFile).Trim();
}
else
{
    var randomBytes = new byte[64];
    using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
    rng.GetBytes(randomBytes);
    jwtKey = Convert.ToBase64String(randomBytes);
    File.WriteAllText(jwtKeyFile, jwtKey);
}

var builder = WebApplication.CreateBuilder(args);

// ── 用运行时密钥覆盖配置，AuthController 的 IConfiguration 也能读到同一个密钥 ──
builder.Configuration["Jwt:Key"] = jwtKey;

builder.WebHost.UseUrls("http://localhost:5090");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default"),
        o => o.CommandTimeout(30))
    .AddInterceptors(new JxcApi.Data.ForeignKeyPragmaInterceptor()));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddControllers(options =>
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter()));

var app = builder.Build();

app.UseMiddleware<JxcApi.Middleware.RequestLogMiddleware>(logDir);

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<JxcApi.Middleware.PermissionMiddleware>();
app.UseMiddleware<JxcApi.Middleware.AuditMiddleware>();

app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (!db.Roles.Any())
    {
        db.Roles.AddRange(
            new JxcApi.Models.Role { Name = "管理员", Permissions = "[]" },
            new JxcApi.Models.Role { Name = "采购员", Permissions = "[]" },
            new JxcApi.Models.Role { Name = "销售员", Permissions = "[]" },
            new JxcApi.Models.Role { Name = "仓管员", Permissions = "[]" },
            new JxcApi.Models.Role { Name = "财务", Permissions = "[]" }
        );
        db.SaveChanges();
    }

    if (!db.Users.Any())
    {
        db.Users.Add(new JxcApi.Models.User
        {
            Username = "admin",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Environment.GetEnvironmentVariable("JXC_ADMIN_PASSWORD") ?? "admin123"),
            DisplayName = "系统管理员",
            RoleId = db.Roles.First(r => r.Name == "管理员").Id
        });
        db.SaveChanges();
    }

    if (!db.Warehouses.Any())
    {
        db.Warehouses.AddRange(
            new JxcApi.Models.Warehouse { Name = "主仓库", Address = "公司一楼101室" },
            new JxcApi.Models.Warehouse { Name = "二楼仓库", Address = "公司二楼202室" }
        );
        db.SaveChanges();
    }

    if (!db.Products.Any())
    {
        db.Products.AddRange(
            new JxcApi.Models.Product { Code = "SP001", Name = "螺丝刀", Spec = "6mm", Unit = "把", Barcode = "6900000001", PurchasePrice = 5.5m, SalePrice = 12m, MinStock = 10, MaxStock = 200 },
            new JxcApi.Models.Product { Code = "SP002", Name = "电钻", Spec = "800W", Unit = "台", Barcode = "6900000002", PurchasePrice = 180m, SalePrice = 350m, MinStock = 3, MaxStock = 50 },
            new JxcApi.Models.Product { Code = "SP003", Name = "膨胀螺丝", Spec = "M8x80", Unit = "盒", Barcode = "6900000003", PurchasePrice = 8m, SalePrice = 18m, MinStock = 20, MaxStock = 500 },
            new JxcApi.Models.Product { Code = "SP004", Name = "电线", Spec = "2.5mm2/100m", Unit = "卷", Barcode = "6900000004", PurchasePrice = 85m, SalePrice = 150m, MinStock = 5, MaxStock = 100 },
            new JxcApi.Models.Product { Code = "SP005", Name = "钢锯", Spec = "12寸", Unit = "把", Barcode = "6900000005", PurchasePrice = 15m, SalePrice = 30m, MinStock = 5, MaxStock = 100 }
        );
        db.SaveChanges();
    }

    if (!db.Customers.Any())
    {
        db.Customers.AddRange(
            new JxcApi.Models.Customer { Type = 0, Code = "KH001", Name = "张三五金店", TaxNo = "91310100123456789X", Contact = "张三", Phone = "13800138001", Address = "上海市浦东新区张江路100号", BankName = "工商银行浦东支行", BankAccount = "6222021001000001" },
            new JxcApi.Models.Customer { Type = 0, Code = "KH002", Name = "李明建材批发", TaxNo = "91310100987654321Y", Contact = "李明", Phone = "13900139002", Address = "上海市闵行区七宝镇8号", BankName = "建设银行闵行支行", BankAccount = "6227001002000002" },
            new JxcApi.Models.Customer { Type = 1, Code = "GYS001", Name = "上海工具批发公司", TaxNo = "91310100765432109Z", Contact = "李四", Phone = "15900159001", Address = "上海市嘉定区安亭镇50号", BankName = "农业银行嘉定支行", BankAccount = "6228001003000003" },
            new JxcApi.Models.Customer { Type = 1, Code = "GYS002", Name = "江苏五金制造厂", TaxNo = "91320400123456780A", Contact = "王五", Phone = "15800158002", Address = "江苏省苏州市工业园区18号", BankName = "中国银行苏州分行", BankAccount = "6217001004000004" }
        );
        db.SaveChanges();
    }

    if (!db.ContractTemplates.Any())
    {
        db.ContractTemplates.AddRange(
            new JxcApi.Models.ContractTemplate
            {
                Name = "标准销售合同",
                Type = 0,
                Content = @"销售合同

合同编号：{{ContractCode}}

甲方（供方）：________________
乙方（需方）：{{CustomerName}}
税号：{{CustomerTaxNo}}
地址：{{CustomerAddress}}
联系人：{{CustomerContact}}  电话：{{CustomerPhone}}
开户行：{{BankName}}  账号：{{BankAccount}}

经甲乙双方协商一致，就以下商品达成购销协议：

{{ProductTable}}

合同总金额：¥{{TotalAmount}}

签订日期：{{SignDate}}
开始日期：{{StartDate}}
结束日期：{{EndDate}}

甲方签字：___________  乙方签字：___________
日期：___________      日期：___________",
                IsActive = true
            },
            new JxcApi.Models.ContractTemplate
            {
                Name = "标准采购合同",
                Type = 1,
                Content = @"采购合同

合同编号：{{ContractCode}}

甲方（采购方）：________________
乙方（供应方）：{{CustomerName}}
税号：{{CustomerTaxNo}}
地址：{{CustomerAddress}}
联系人：{{CustomerContact}}  电话：{{CustomerPhone}}
开户行：{{BankName}}  账号：{{BankAccount}}

经甲乙双方协商一致，就以下商品达成采购协议：

{{ProductTable}}

合同总金额：¥{{TotalAmount}}

签订日期：{{SignDate}}
开始日期：{{StartDate}}
结束日期：{{EndDate}}

甲方签字：___________  乙方签字：___________
日期：___________      日期：___________",
                IsActive = true
            }
        );
        db.SaveChanges();
    }
}

app.Run();
