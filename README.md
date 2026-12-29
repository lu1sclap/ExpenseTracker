# ExpenseTracker.Api 

ASP.NET Core 實戰學習紀錄

本專案是為了突破過去在 ASP.NET Framework 高度依賴公司封裝 `.dll` 的開發限制，從零開始親手建構的現代 **ASP.NET Core Web API** 練習專案。
透過「個人記帳與預算管理 API」實踐分層架構、依賴注入（DI）、Middleware 管線、JWT 身份驗證、多租戶資料隔離（Multi-Tenancy）與 Docker 容器化資料庫。

## 專案需求
建立「分類 (Category)」與「消費紀錄 (Transaction)」的 CRUD API（例如：餐飲、交通；金額、日期、備註）。
實作查詢過濾：支援依「月份」、「分類」篩選消費紀錄，並做分頁（Pagination）。

---

## 🎯 學習目標與核心技術

* **脫離黑盒子框架**：不依賴前人封裝，親手從空白專案建立 HTTP 管線、自訂 Middleware 與 DI 註冊。
* **分層架構與 SOLID 實踐**：將職責拆分為 `Controller` → `Service (Interface + 實作)` → `AppDbContext` → `Database`，並使用 `DTO` 隔離對外資料與資料庫 `Entity`。
* **橫切關注點（Cross-Cutting Concerns）**：透過 `RequestLoggingMiddleware`、`IExceptionHandler` 與 `DataAnnotations` 將紀錄、錯誤處理與驗證從商業邏輯中解耦。
* **身份驗證與多租戶資料隔離**：結合 `JWT`、`BCrypt` 與 EF Core `Global Query Filters`，確保不同使用者之間的資料彼此隔離。
* **效能優化與快取策略**：透過 `IMemoryCache` 快取年度統計報表，並於資料異動時主動執行快取失效（Cache Invalidation）。
* **自動化單元測試**：建立 `xUnit` 測試專案，搭配 `Moq` 與 `EF Core InMemory` 驗證核心商業邏輯與多租戶資料隔離。
* **Docker 容器化部署**：使用多階段建置 `Dockerfile` 與 `docker-compose.yml` 一鍵啟動 API 與 SQL Server 2022 服務。

---

## 📂 專案資料夾結構

```text
ExpenseTracker/
├── ExpenseTracker.Api/
│   ├── Controllers/
│   │   ├── AuthController.cs           # 註冊與登入 API（簽發 JWT Token）
│   │   ├── CategoryController.cs       # 分類 CRUD（掛載 [Authorize]）
│   │   └── TransactionsController.cs   # 交易 CRUD、月結統計、預算設定與年度報表（掛載 [Authorize]）
│   ├── DTOs/                           # 對外傳輸資料物件與 DataAnnotations 驗證規則
│   │   ├── AuthDtos.cs
│   │   ├── BudgetDtos.cs
│   │   ├── CategoryDtos.cs
│   │   ├── ReportDtos.cs               # 年度消費統計報表 DTO
│   │   └── TransactionDtos.cs
│   ├── Data/
│   │   └── AppDbContext.cs             # 資料庫上下文、關聯設定與 Global Query Filters
│   ├── Entities/                       # 對應資料表的實體類別
│   │   ├── Category.cs
│   │   ├── Transaction.cs
│   │   └── User.cs
│   ├── Infrastructure/                 # 系統基礎設施層
│   │   ├── GlobalExceptionHandler.cs   # 全域例外處理 (IExceptionHandler + ProblemDetails)
│   │   └── RequestLoggingMiddleware.cs # 紀錄每支 API 路徑、狀態碼與執行耗時 (ms)
│   ├── Migrations/                     # EF Core 自動產生的資料庫遷移腳本
│   ├── Services/                       # 核心商業邏輯層 (Interface + 實作)
│   │   ├── AuthService.cs
│   │   ├── CategoryService.cs
│   │   ├── CurrentUserService.cs       # 從 HttpContext.User (JWT Claims) 解析 UserId
│   │   └── TransactionService.cs       # 含月結預算計算與 IMemoryCache 年度報表邏輯
│   ├── appsettings.json                # 資料庫連線字串與 JWT 組態
│   ├── Dockerfile                      # .NET 8 多階段建置 Dockerfile
│   ├── .dockerignore
│   ├── docker-compose.yml              # 一鍵編排 API 與 SQL Server 2022 容器
│   └── Program.cs                      # DI 容器註冊、JWT 驗證與 Middleware 管線順序
└── ExpenseTracker.Tests/
    ├── ExpenseTracker.Tests.csproj     # xUnit 測試專案（參考 ExpenseTracker.Api）
    └── TransactionServiceTests.cs      # 預算警告邊界值與多租戶資料隔離單元測試
```

---

### 1. 建立 Web API 專案與 Visual Studio 方案檔

```powershell
# 建立使用傳統 Controller 架構的 Web API 專案
dotnet new webapi -n ExpenseTracker.Api --use-controllers -f net8.0
cd ExpenseTracker.Api

# 建立 Visual Studio 方案檔 (.sln) 並加入專案
dotnet new sln -n ExpenseTracker
dotnet sln add ExpenseTracker.Api.csproj
```

### 2. 安裝 EF Core 與 Swagger 套件（對齊 .NET 8 LTS 版本）

```powershell
# EF Core SQL Server 與設計工具套件
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.*
dotnet add package Microsoft.EntityFrameworkCore.Design --version 8.0.*

# Swagger API 文件與測試介面
dotnet add package Swashbuckle.AspNetCore --version 6.6.2

# JWT 身份驗證與密碼雜湊套件
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 8.0.11
dotnet add package BCrypt.Net-Next

dotnet restore
dotnet build
```

### 3. 使用 Docker 在本機啟動 SQL Server 2022 容器

```powershell
# 背景啟動 SQL Server 2022 容器，並將容器 1433 Port 映射至本機 1433
docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=YourStrong@Password123" -p 1433:1433 --name sql-dev -d mcr.microsoft.com/mssql/server:2022-latest

# 確認容器運行狀態
docker ps
```

### 4. 設定 `appsettings.json` 連線字串

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=ExpenseTrackerDb;User Id=sa;Password=YourStrong@Password123;TrustServerCertificate=True;"
  },
  "Jwt": {
    "Key": "YourSuperSecretKeyAtLeast32CharactersLong!",
    "Issuer": "ExpenseTracker.Api",
    "Audience": "ExpenseTracker.Client",
    "ExpireMinutes": 60
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

### 5. 執行 EF Core Code-First 資料庫遷移

```powershell
# 安裝全域 EF CLI 工具（若尚未安裝）
dotnet tool install --global dotnet-ef --version 8.*


# 產生初始資料表與種子資料的遷移腳本
dotnet ef migrations add InitialCreate

# 正式在 Docker SQL Server 中建立 ExpenseTrackerDb 資料庫與資料表
dotnet ef database update

# 資料庫刪掉
dotnet ef database drop --force
刪完再手動刪 bin、Migrations、obj 資料夾
```

### 6. 啟動專案與 Swagger 測試

```powershell
dotnet run
```

啟動後前往 `https://localhost:7008/swagger` 即可透過網頁介面測試各支 API 端點。

### 7. 建置並背景啟動 SQL Server 2022 與 Web API
docker compose up -d --build
