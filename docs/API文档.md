# 进销存管理系统 — API 接口文档

> Base URL: `http://localhost:5090` | Auth: Bearer JWT

## 认证

### POST /api/auth/login
```
Body: {"username":"admin","password":"admin123"}
→ 200: {"token":"eyJ...","displayName":"系统管理员","role":"管理员"}
```

## 合同管理

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | /api/contracts | 列表（分页：`?page=1&pageSize=50&keyword=&customerId=&status=`） |
| POST | /api/contracts | 新增 `{type,customerId,products,content,totalAmount,status}` |
| PUT | /api/contracts/{id} | 修改 |
| DELETE | /api/contracts/{id} | 删除（执行中/有关联订单不可删） |
| GET | /api/contracts/{id}/pdf | 生成 PDF |

## 订单管理

| 方法 | 路径 | 说明 |
|------|------|------|
| GET | /api/orders | 列表（分页：`?orderType=0` 采购 / 1 销售） |
| POST | /api/orders | 新增 `{orderType,customerId,warehouseId,items:[{productId,quantity,price}]}` |
| PUT | /api/orders/{id} | 修改（仅草稿） |
| POST | /api/orders/{id}/submit | 提交审批（0→1） |
| POST | /api/orders/{id}/approve | 审批通过（1→2） |
| POST | /api/orders/{id}/receive | 入库（2→3，采购） |
| POST | /api/orders/{id}/ship | 出库（2→3，销售） |

## 基础资料

| 方法 | 路径 | 分页 |
|------|------|------|
| GET | /api/products | `?keyword=&categoryId=&page=&pageSize=` |
| GET | /api/customers | `?keyword=&type=0/1&page=&pageSize=` |
| GET | /api/warehouses | 平铺 |
| GET | /api/categories | 平铺 |

## 库存

| 方法 | 路径 |
|------|------|
| GET | /api/inventory | 列表（分页） |
| POST | /api/inventory/transfer | 调拨 `{productId,fromWarehouseId,toWarehouseId,quantity}` |

## 报表

| 路径 | 说明 |
|------|------|
| /api/reports/purchase-summary | 采购汇总 `?startDate=&endDate=&supplierId=` |
| /api/reports/sales-summary | 销售汇总 `?startDate=&endDate=&customerId=` |
| /api/reports/sales-profit | 销售利润 |
| /api/reports/inventory-monthly | 库存月报 `?warehouseId=&year=&month=` |

## 系统

| 路径 | 说明 |
|------|------|
| GET /api/health | 健康检查（免登录） |
| GET /api/system/stats | 统计面板数据 |
| GET /api/system/backup | 下载数据库备份 |
| GET /api/audit-logs | 审计日志 |

## 通用错误码

| 状态码 | 场景 |
|--------|------|
| 200 | 成功 |
| 201 | 创建成功 |
| 204 | 删除成功 |
| 400 | 参数校验失败 `{"message":"..."}` |
| 401 | Token 无效 |
| 403 | 无权限 |
| 404 | 资源不存在 |
