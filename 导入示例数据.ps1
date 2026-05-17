$ErrorActionPreference = "Stop"
$baseUrl = "http://localhost:5090/api"

Write-Host "=== 进销存批量数据导入工具 ===" -ForegroundColor Green

# 1. 登录获取token
Write-Host "正在登录..." -ForegroundColor Yellow
$login = @{username="admin";password="admin123"} | ConvertTo-Json
$result = Invoke-RestMethod -Uri "$baseUrl/auth/login" -Method Post -Body $login -ContentType "application/json"
$token = $result.token
$headers = @{Authorization="Bearer $token"; "Content-Type"="application/json"}
Write-Host "登录成功! 角色: $($result.role)" -ForegroundColor Green

# 2. 导入仓库
Write-Host "`n导入仓库..." -ForegroundColor Yellow
$warehouses = @(
    @{name="主仓库"; address="公司一楼101室"},
    @{name="二楼仓库"; address="公司二楼202室"}
)
foreach($w in $warehouses) {
    $body = $w | ConvertTo-Json
    $r = Invoke-RestMethod -Uri "$baseUrl/warehouses" -Method Post -Headers $headers -Body $body
    Write-Host "  仓库: $($r.name) (ID=$($r.id))"
}

# 3. 导入商品
Write-Host "`n导入商品..." -ForegroundColor Yellow
$products = @(
    @{code="SP001";name="螺丝刀";spec="6mm";unit="把";barcode="6900000001";purchasePrice=5.5;salePrice=12;minStock=10;maxStock=200},
    @{code="SP002";name="电钻";spec="800W";unit="台";barcode="6900000002";purchasePrice=180;salePrice=350;minStock=3;maxStock=50},
    @{code="SP003";name="膨胀螺丝";spec="M8x80";unit="盒";barcode="6900000003";purchasePrice=8;salePrice=18;minStock=20;maxStock=500},
    @{code="SP004";name="电线";spec="2.5mm2/100m";unit="卷";barcode="6900000004";purchasePrice=85;salePrice=150;minStock=5;maxStock=100},
    @{code="SP005";name="钢锯";spec="12寸";unit="把";barcode="6900000005";purchasePrice=15;salePrice=30;minStock=5;maxStock=100}
)
foreach($p in $products) {
    $body = $p | ConvertTo-Json
    $r = Invoke-RestMethod -Uri "$baseUrl/products" -Method Post -Headers $headers -Body $body
    Write-Host "  商品: $($r.name) (ID=$($r.id))"
}

# 4. 导入客户
Write-Host "`n导入客户..." -ForegroundColor Yellow
$customers = @(
    @{type=0;code="KH001";name="张三五金店";taxNo="91310100123456789X";contact="张三";phone="13800138001";address="上海市浦东新区张江路100号";bankName="工商银行浦东支行";bankAccount="6222021001000001"},
    @{type=0;code="KH002";name="李明建材批发";taxNo="91310100987654321Y";contact="李明";phone="13900139002";address="上海市闵行区七宝镇8号";bankName="建设银行闵行支行";bankAccount="6227001002000002"}
)
foreach($c in $customers) {
    $body = $c | ConvertTo-Json
    $r = Invoke-RestMethod -Uri "$baseUrl/customers" -Method Post -Headers $headers -Body $body
    Write-Host "  客户: $($r.name) (ID=$($r.id))"
}

# 5. 导入供应商
Write-Host "`n导入供应商..." -ForegroundColor Yellow
$suppliers = @(
    @{type=1;code="GYS001";name="上海工具批发公司";taxNo="91310100765432109Z";contact="李四";phone="15900159001";address="上海市嘉定区安亭镇50号";bankName="农业银行嘉定支行";bankAccount="6228001003000003"},
    @{type=1;code="GYS002";name="江苏五金制造厂";taxNo="91320400123456780A";contact="王五";phone="15800158002";address="江苏省苏州市工业园区18号";bankName="中国银行苏州分行";bankAccount="6217001004000004"}
)
foreach($s in $suppliers) {
    $body = $s | ConvertTo-Json
    $r = Invoke-RestMethod -Uri "$baseUrl/customers" -Method Post -Headers $headers -Body $body
    Write-Host "  供应商: $($r.name) (ID=$($r.id))"
}

# 6. 导入合同模板
Write-Host "`n导入合同模板..." -ForegroundColor Yellow
$templates = @(
    @{
        name="销售合同模板"
        type=0
        isActive=$true
        content="销售合同`n`n合同编号: {{ContractCode}}`n`n甲方(卖方): 我方公司`n乙方(买方): {{CustomerName}}`n税号: {{CustomerTaxNo}}`n地址: {{CustomerAddress}}`n联系人: {{CustomerContact}}`n电话: {{CustomerPhone}}`n开户行: {{BankName}}`n账号: {{BankAccount}}`n`n商品清单:`n{{ProductTable}}`n`n合同总金额: ￥{{TotalAmount}}`n`n签订日期: {{SignDate}}`n合同期限: {{StartDate}} 至 {{EndDate}}"
    },
    @{
        name="采购合同模板"
        type=1
        isActive=$true
        content="采购合同`n`n合同编号: {{ContractCode}}`n`n甲方(买方): 我方公司`n乙方(卖方): {{CustomerName}}`n税号: {{CustomerTaxNo}}`n地址: {{CustomerAddress}}`n联系人: {{CustomerContact}}`n电话: {{CustomerPhone}}`n`n商品清单:`n{{ProductTable}}`n`n合同总金额: ￥{{TotalAmount}}`n`n签订日期: {{SignDate}}`n合同期限: {{StartDate}} 至 {{EndDate}}"
    }
)
foreach($t in $templates) {
    $body = $t | ConvertTo-Json
    $r = Invoke-RestMethod -Uri "$baseUrl/contract-templates" -Method Post -Headers $headers -Body $body
    Write-Host "  模板: $($r.name) (ID=$($r.id))"
}

Write-Host "`n=== 导入完成 ===" -ForegroundColor Green
Write-Host "共导入: 2个仓库, 5个商品, 2个客户, 2个供应商, 2个合同模板" -ForegroundColor Cyan
Write-Host "`n现在可以打开 WPF 客户端查看，或在 Swagger 测试 API。" -ForegroundColor Cyan

Read-Host "按回车键退出"
