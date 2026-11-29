# Local SQL Server for the fixtures

The fixtures read the `Hopper` connection string from [user secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets)
and require an existing database (the fixtures create their own schema and tables).

## 1. Start SQL Server

Choose a strong `sa` password; it is only used locally and is not stored in the repository.

### Option 1: docker compose

From this folder:

```bash
export MSSQL_SA_PASSWORD='<strong-password>'   # PowerShell: $env:MSSQL_SA_PASSWORD = '<strong-password>'
docker compose up -d
docker compose down     # stop and remove when done
```

### Option 2: individual container

```bash
docker run -d --name shuttle-hopper-sqlserver -p 1433:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<strong-password>' mcr.microsoft.com/mssql/server:2022-latest
```

## 2. Create the database

```bash
docker exec -it shuttle-hopper-sqlserver /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P '<strong-password>' -C -Q "IF DB_ID('Hopper') IS NULL CREATE DATABASE Hopper"
```

## 3. Configure the connection string

From the repository root:

```bash
dotnet user-secrets set "ConnectionStrings:Hopper" "Server=localhost,1433;Database=Hopper;User ID=sa;Password=<strong-password>;TrustServerCertificate=true" --project Shuttle.Hopper.SqlServer.Subscription.Tests
```

Clean up:

```bash
docker rm -f shuttle-hopper-sqlserver
```

> The SqlServer.Queue and SqlServer.Subscription fixtures share the same `shuttle-hopper-sqlserver` container and `Hopper` database.
