# ExpenseTracker.Api

ASP.NET Core 實戰學習紀錄

本專案是為了突破過去在 ASP.NET Framework 高度依賴公司封裝 `.dll` 的開發限制，從零開始親手建構的現代 **ASP.NET Core (.NET 8) Web API** 專案。
透過「個人記帳與預算管理 API」實踐分層架構、依賴注入（DI）、Middleware 管線、JWT 身份驗證與多租戶資料隔離，並進一步演進整合 **Redis 分散式快取**、**非同步背景任務佇列（`Channel<T>`）**、**Serilog 結構化日誌**、**Health Checks**、**GitHub Actions CI** 與 **Docker Compose 三容器編排**，向準生產級（Production-Ready）系統架構靠攏。

## 專案需求
* 建立「分類 (Category)」與「消費紀錄 (Transaction)」的 CRUD API（例如：餐飲、交通；金額、日期、備註）。
* 實作查詢過濾：支援依「月份」、「分類」篩選消費紀錄，並做分頁（Pagination）。
* 實作年度消費統計報表（快取加速）與非同步 CSV 報表匯出下載。

---

## 🎯 學習目標與核心技術

* **脫離黑盒子框架**：不依賴前人封裝，親手從空白專案建立 HTTP 管線、自訂 Middleware 與 DI 註冊。
* **分層架構與 SOLID 實踐**：將職責拆分為 `Controller` → `Service (Interface + 實作)` → `AppDbContext` → `Database`，並使用 `DTO` 隔離對外資料與資料庫 `Entity`。
* **橫切關注點（Cross-Cutting Concerns）**：透過 `RequestLoggingMiddleware`、`IExceptionHandler`（RFC 7807 `ProblemDetails`）與 `DataAnnotations` 將紀錄、錯誤處理與驗證從商業邏輯中解耦。
* **身份驗證與多租戶資料隔離**：結合 `JWT`、`BCrypt` 與 EF Core `Global Query Filters`，確保不同使用者之間的資料彼此隔離，並妥善處理 SQL Server 多重 Cascade Delete 限制（`DeleteBehavior.Restrict`）。
* **分散式快取策略（Redis）**：將單機 `IMemoryCache` 升級為 `IDistributedCache`（Redis 7），解決多實例擴展時的快取不一致問題；於年度統計報表實作 Cache-Aside（絕對過期 10 分鐘 / 滑動過期 2 分鐘），並在資料異動時主動失效快取。
* **非同步背景任務（`Channel<T>` + `BackgroundService`）**：採用生產者 / 消費者模式處理年度 CSV 報表匯出，API 收到請求後立即回傳 `202 Accepted` 與 `jobId`，避免長耗時 I/O 阻塞 Web Server 執行緒池；並透過 `IServiceScopeFactory` 解決 Singleton 與 Scoped 生命週期問題，將任務狀態託管於 Redis 供輪詢與下載。
* **可觀測性（Observability）**：整合 **Serilog** 結構化日誌（壓制 EF Core 預設 SQL 洗版）與 **`/health`** 健康檢查端點，即時監控 SQL Server 與 Redis 連線狀態（異常時回傳 `503 Service Unavailable` 與 JSON 診斷明細）。
* **自動化測試與 CI/CD**：建立 `xUnit` 測試專案（搭配 `Moq`、`EF Core InMemory` 與 `MemoryDistributedCache`），並透過 **GitHub Actions** 於每次 Push / PR 自動執行 `dotnet test` 與 `docker build`。
* **Docker 容器化部署**：使用多階段建置 `Dockerfile` 與 `docker-compose.yml` 一鍵啟動 **SQL Server 2022 + Redis 7 + Web API** 三容器服務（啟動時自動套用 EF Core Migrations）。

---

## 📂 專案資料夾結構

```text
ExpenseTracker/
├── .github/
│   └── workflows/
│       └── dotnet.yml                  # GitHub Actions CI（自動跑 dotnet test + Docker Build）
├── ExpenseTracker.Api/
│   ├── BackgroundJobs/                 # 非同步報表匯出背景任務模組
│   │   ├── ReportExportBackgroundService.cs # BackgroundService 消費者（產生 UTF-8 BOM CSV）
│   │   ├── ReportExportModels.cs       # 任務與狀態模型定義
│   │   └── ReportExportQueue.cs        # BoundedChannel<T> 任務佇列
│   ├── Controllers/
│   │   ├── AuthController.cs           # 註冊與登入 API（簽發 JWT Token）
│   │   ├── CategoryController.cs       # 分類 CRUD（掛載 [Authorize]）
│   │   ├── ReportsController.cs        # 非同步匯出 CSV、查狀態、下載檔案（掛載 [Authorize]）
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
│   │   └── TransactionService.cs       # 含月結預算計算與 Redis (IDistributedCache) 年度報表邏輯
│   ├── appsettings.json                # 資料庫、Redis 連線字串、JWT 與 Serilog 組態
│   ├── Dockerfile                      # .NET 8 多階段建置 Dockerfile
│   ├── .dockerignore
│   ├── docker-compose.yml              # 一鍵編排 API、SQL Server 2022 與 Redis 7 容器
│   └── Program.cs                      # DI 容器註冊、Serilog、Health Checks、自動 Migration 與管線設定
└── ExpenseTracker.Tests/
    ├── ExpenseTracker.Tests.csproj     # xUnit 測試專案（參考 ExpenseTracker.Api）
    └── TransactionServiceTests.cs      # 預算警告邊界值與多租戶資料隔離單元測試
```

---

## 🛠 開發與建置步驟

### 1. 建立 Web API 專案與 Visual Studio 方案檔

```powershell
# 建立使用傳統 Controller 架構的 Web API 專案
dotnet new webapi -n ExpenseTracker.Api --use-controllers -f net8.0
cd ExpenseTracker.Api

# 建立 Visual Studio 方案檔 (.sln) 並加入專案
dotnet new sln -n ExpenseTracker
dotnet sln add ExpenseTracker.Api.csproj
```

### 2. 安裝 NuGet 套件（對齊 .NET 8 LTS 版本）

```powershell
# EF Core SQL Server 與設計工具套件
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.*
dotnet add package Microsoft.EntityFrameworkCore.Design --version 8.0.*

# Swagger API 文件與測試介面
dotnet add package Swashbuckle.AspNetCore --version 6.6.2

# JWT 身份驗證與密碼雜湊套件
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 8.0.11
dotnet add package BCrypt.Net-Next

# Redis 分散式快取套件
dotnet add package Microsoft.Extensions.Caching.StackExchangeRedis --version 8.0.*

# Serilog 結構化日誌套件
dotnet add package Serilog.AspNetCore --version 8.0.*
dotnet add package Serilog.Sinks.Console --version 6.0.*

# Health Checks 監控套件（SQL Server 與 Redis）
dotnet add package AspNetCore.HealthChecks.SqlServer --version 8.0.*
dotnet add package AspNetCore.HealthChecks.Redis --version 8.0.*

dotnet restore
dotnet build
```

### 3. 設定 `appsettings.json`

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=ExpenseTrackerDb;User Id=sa;Password=YourStrong@Password123;TrustServerCertificate=True;",
    "Redis": "localhost:6379"
  },
  "Jwt": {
    "Key": "YourSuperSecretKeyAtLeast32CharactersLong!",
    "Issuer": "ExpenseTracker.Api",
    "Audience": "ExpenseTracker.Client",
    "ExpireMinutes": 60
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.Hosting.Lifetime": "Information",
        "Microsoft.EntityFrameworkCore.Database.Command": "Warning"
      }
    },
    "WriteTo": [
      {
        "Name": "Console",
        "Args": {
          "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
        }
      }
    ],
    "Enrich": [ "FromLogContext" ]
  },
  "AllowedHosts": "*"
}
```

### 4. EF Core Code-First 資料庫遷移（常用指令）

> 註：`Program.cs` 已設定啟動時自動執行 `dbContext.Database.Migrate()`，使用 Docker Compose 首次啟動時會自動建庫建表。若需手動新增或重置 Migration，可使用以下指令：

```powershell
# 安裝全域 EF CLI 工具（若尚未安裝）
dotnet tool install --global dotnet-ef --version 8.*

# 產生遷移腳本
dotnet ef migrations add InitialCreate

# 手動更新資料庫
dotnet ef database update

# 刪除資料庫（重置開發環境用）
dotnet ef database drop --force
```

---

## 🚀 一鍵啟動與驗證 (Docker Compose)

1. 確認已啟動 Docker Desktop，並切至 `ExpenseTracker.Api` 目錄：
   ```powershell
   cd ExpenseTracker.Api
   docker compose up -d --build
   ```

2. 啟動完成後即可透過以下網址驗證：
   * **Swagger UI**：`http://localhost:8080/swagger`
   * **Health Check**：`http://localhost:8080/health`（同時監控 SQL Server 與 Redis 連線狀態）

3. **檢視 Redis 快取與容器日誌（選用）**
   ```powershell
   # 查看 Redis 中所有的快取 Key
   docker exec -it expensetracker-redis redis-cli KEYS "*"

   # 查看特定年度報表快取內容與過期時間
   docker exec -it expensetracker-redis redis-cli HGETALL "ExpenseTracker_annual_report_1_2026"

   # 即時查看 Serilog 結構化日誌
   docker logs -f expensetracker-api
   ```

4. **執行單元測試**
   ```powershell
   dotnet test ExpenseTracker.Tests/ExpenseTracker.Tests.csproj
   ```
