# 进销存管理系统

面向中小企业的 Windows 桌面进销存软件。覆盖采购、销售、库存、合同、财务全流程。

## 项目结构

```
进销存/
├── publish.bat          ← 一键发布（双击打包）
├── JxcSystem.sln        ← 解决方案文件
├── src/
│   ├── JxcApi/          ← 后端 API（ASP.NET Core + SQLite）
│   │   ├── Controllers/     ← 接口控制器
│   │   ├── Models/          ← 数据模型
│   │   ├── Data/            ← 数据库上下文
│   │   ├── Middleware/      ← 中间件（权限/审计/日志）
│   │   └── Program.cs       ← 启动入口
│   └── JxcClient/       ← 桌面客户端（WPF + MVVM）
│       ├── Views/           ← 界面页面
│       ├── ViewModels/      ← 页面逻辑
│       ├── Services/        ← API 调用
│       ├── Models/          ← 数据类型
│       └── App.xaml.cs      ← 入口 + 启动 API
├── docs/                    ← 设计文档
│   ├── 2026-05-17-进销存系统-plan.md
│   └── 2026-05-17-进销存系统-design.md
└── .gitignore
```

## 快速开始

## 快速开始

### 安装
双击 `setup.bat` → 选择安装目录 → 自动创建桌面和开始菜单快捷方式。

### 打包绿色版
双击 `publish.bat` → 输出到 `dist\` 目录，拷走就能用。

### 默认账号
管理员: `admin` / `admin123`

### 从源码启动
```bash
cd src\JxcClient
dotnet run
```

## 功能模块

| 模块 | 功能 |
|------|------|
| 商品管理 | 商品 + 分类 CRUD，库存预警 |
| 客户/供应商 | 客户 + 供应商管理 |
| 合同管理 | 模板 + 合同 + PDF 生成 |
| 进货管理 | 采购订单 → 审批 → 入库 → 退货 |
| 销售管理 | 销售订单 → 审批 → 出库 → 退货 |
| 库存管理 | 实时库存、调拨、盘点、流水 |
| 财务报表 | 6 种报表 + Excel 导出 |
| 用户管理 | 多角色权限控制 |
| 审计日志 | 操作全记录 |
| 数据库备份 | 一键下载 .db 文件 |

## 技术栈

- .NET 8 / C#
- WPF + CommunityToolkit.Mvvm
- ASP.NET Core Web API
- SQLite + Entity Framework Core
- QuestPDF（合同 PDF 生成）
- EPPlus（Excel 导出）
- JWT 认证
