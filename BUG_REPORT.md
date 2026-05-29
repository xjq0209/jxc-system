# 🔴 进销存管理系统 — 软件测试 BUG 报告

**测试日期**：2026-05-21  
**测试范围**：合同管理 / 订单管理 / 客户管理 / 商品管理 / 库存管理 / 报表 / 用户权限 / 系统备份  
**测试类型**：功能测试 + 边界测试 + 暴力测试 + 异常测试 + 逻辑测试 + 安全测试

---

## 🚨 严重 BUG（高优先级）

---

### 【BUG-001】订单创建时传入 amount 字段导致 400 错误
- **位置**：`OrdersController.cs` → `OrderItemRequest` 类 → `Amount` 属性
- **现象**：调用 `POST /api/orders` 时，如果 items 中包含 `amount` 字段，返回 400 Bad Request。WPF 客户端生成的 JSON 含 amount → 采购/销售订单创建失败
- **原因**：`OrderItemRequest.Amount` 是只读计算属性（`public decimal Amount => Quantity * Price`），System.Text.Json 反序列化时无法写入该字段导致异常
- **严重等级**：🔴 **致命** — 阻塞核心业务（采购/销售无法下单）
- **修复建议**：
  ```csharp
  // 方案A: 添加 set 访问器
  public decimal Amount { get; set; }  // 去掉 => Quantity * Price
  
  // 方案B: 添加 JsonIgnore（推荐：客户端不传amount，服务端自动计算）
  [System.Text.Json.Serialization.JsonIgnore]
  public decimal Amount => Quantity * Price;
  ```

---

### 【BUG-002】客户名称无空值校验，可创建空名称客户
- **位置**：`CustomersController.cs` → `Create` 方法
- **现象**：POST 创建客户时 name="" 仍然成功创建，数据库中出现空名称客户
- **严重等级**：🔴 **严重** — 数据质量污染，列表显示空白行，后续订单/合同关联异常
- **修复建议**：
  ```csharp
  [HttpPost]
  public async Task<IActionResult> Create(Customer c)
  {
      if (string.IsNullOrWhiteSpace(c.Name))
          return BadRequest(new { message = "名称不能为空" });
      if (string.IsNullOrWhiteSpace(c.Code))
          return BadRequest(new { message = "编码不能为空" });
      // ... 原有逻辑
  }
  ```

---

### 【BUG-003】客户名称无长度限制，可存 1000 字超长名称
- **位置**：`Customer` 模型 / `CustomersController.cs`
- **现象**：POST 创建客户时 name 为 1000 字符成功入库，数据库字段无约束
- **严重等级**：🟡 **中等** — 可能导致 DataGrid 渲染卡顿、PDF 合同排版溢出
- **修复建议**：Model 加 `[MaxLength(200)]` 或在 Controller 加长度校验

---

### 【BUG-004】客户 Type 字段无范围校验，可接受负数
- **位置**：`CustomersController.cs` → `Create` 方法
- **现象**：Type=-1 成功入库，数据逻辑混乱（0=客户 1=供应商，负数无意义）
- **严重等级**：🟡 **中等** — 导致客户/供应商筛选错误，列表显示异常
- **修复建议**：校验 `if (c.Type < 0 || c.Type > 1) return BadRequest(...)`

---

### 【BUG-005】客户名称可注入 XSS 脚本（无特殊字符过滤）
- **位置**：`CustomersController.cs` / 全局无输入过滤
- **现象**：名称存入 `<script>alert('xss')</script>` 成功，WPF DataGrid 显示时可能触发
- **严重等级**：🟡 **中等** — WPF 环境风险较低（WebView 则有风险），但数据导出到 HTML 报表时会触发
- **修复建议**：添加输入过滤中间件，或使用 `System.Net.WebUtility.HtmlEncode()`

---

### 【BUG-006】空商品列表的订单可以创建成功
- **位置**：`OrdersController.cs` → `Create` 方法
- **现象**：POST 订单时 items=[] 成功创建，生成一个 TotalAmount=0、无明细的无效订单
- **严重等级**：🟡 **中等** — 业务逻辑缺陷，产生脏数据
- **修复建议**：
  ```csharp
  if (req.Items == null || req.Items.Count == 0)
      return BadRequest(new { message = "订单至少需要一个商品" });
  ```

---

## ⚠️ 一般 BUG（中优先级）

---

### 【BUG-007】审计日志未记录任何操作
- **位置**：`AuditLogsController` 或审计中间件
- **现象**：GET `api/audit-logs` 返回 0 条记录。已完成入库/退货/合同创建等操作，但无审计痕迹
- **严重等级**：🟡 **中等** — 无法追溯操作历史，合规风险
- **修复建议**：检查审计中间件是否注册、是否被跳过、是否需要手动调用

---

### 【BUG-008】商品价格可为 0，边界不明确
- **位置**：`ProductsController.cs`
- **现象**：price=0 创建成功，负价格被拦截（✅），但 0 元商品应该也有提示或限制
- **严重等级**：🟢 **低** — 赠品场景可能合理，但需确认业务意图
- **修复建议**：如确有赠品场景可保留；否则校验 price > 0

---

### 【BUG-009】报表"销售利润"返回数据格式疑似异常
- **位置**：`ReportsController.cs` → `sales-profit`
- **现象**：返回 200 但 Count 为空（输出 "条" 无数字），数据结构可能不标准
- **严重等级**：🟢 **低** — 功能可能正常但返回格式不一致
- **修复建议**：确认 API 返回统一的 JSON 数组格式

---

### 【BUG-010】数据库备份返回 base64 而非文件下载
- **位置**：`SystemController.cs` → `backup`
- **现象**：GET `api/system/backup` 返回 base64 字符串（196KB），而非 `File()` 下载流
- **严重等级**：🟢 **低** — WPF 客户端可能额外处理了 base64 解码，可用但非标准
- **修复建议**：改为 `return File(bytes, "application/octet-stream", "backup.db")`

---

### 【BUG-011】订单 PDF 生成无 zoom 设置
- **位置**：`OrdersController.cs` → `GeneratePdf`
- **现象**：合同 PDF 有 `SetPdfZoom(0.667f)`，但订单 PDF 没有调用 SetPdfZoom
- **严重等级**：🟢 **低** — 订单 PDF 默认 100% 缩放，与合同 66.7% 不一致
- **修复建议**：统一两处 PDF 的缩放逻辑

---

## ✅ 通过的测试

| 测试项 | 结果 |
|--------|------|
| 重复编码拦截（客户/商品） | ✅ 正确返回 400 |
| 不存在 ID 的更新/删除 | ✅ 正确返回 404 |
| 商品空名称拦截 | ✅ 正确返回 400 |
| 商品负价格拦截 | ✅ 正确返回 400 |
| 不存在的商品创建订单 | ✅ 正确返回 400 |
| 订单审批流程（提交→审批→入库） | ✅ 正常 |
| 重复入库拦截 | ✅ 正确返回 400 |
| 退货流程 | ✅ 正常 |
| 合同 PDF 生成 | ✅ 326KB 正常 |
| 不存在合同 PDF / 打印 | ✅ 正确 404 |
| 被引用模板的删除保护 | ✅ 正确拦截 |
| 有库存仓库的删除保护 | ✅ 正确拦截 |
| SQL 注入防护 | ✅ EF Core 参数化查询 |
| 错误密码 / 空密码登录 | ✅ 正确 401 |
| 所有报表端点可访问 | ✅ 200 OK |
| 用户/角色 CRUD | ✅ 正常 |

---

## 📊 汇总

| 等级 | 数量 |
|------|------|
| 🔴 致命 | 1 |
| 🔴 严重 | 1 |
| 🟡 中等 | 4 |
| 🟢 低 | 4 |
| **合计** | **10** |

**建议优先修复**：BUG-001（下单 400）→ 立即修复并重新编译客户端。
