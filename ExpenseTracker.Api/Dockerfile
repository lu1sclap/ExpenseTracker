# Stage 1: 建置階段（使用 .NET 8 SDK）
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 先複製 .csproj 並還原套件（善用 Docker Layer Cache，沒改套件時建置超快）
COPY ["ExpenseTracker.Api.csproj", "./"]
RUN dotnet restore "ExpenseTracker.Api.csproj"

# 複製其餘程式碼並發行 Release 版本
COPY . .
RUN dotnet publish "ExpenseTracker.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: 執行階段（僅包含輕量的 ASP.NET Core Runtime）
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# .NET 8 官方容器預設監聽 8080 Port
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ExpenseTracker.Api.dll"]
