# Shuttle.Hopper.SqlServer.Queue

Sql Server implementation of the `ITransport` interface for use with Shuttle.Hopper.  Uses a table for each required queue.

> [!IMPORTANT]
> The implementation creates the required tables automatically (via `ICreateTransport.CreateAsync`). The database user for the endpoint will require permissions to create schemas and tables.

## Installation

```bash
dotnet add package Shuttle.Hopper.SqlServer.Queue
```

## Supported providers

Currently only the `Microsoft.Data.SqlClient` provider is supported but this can be extended.  You are welcome to create an issue and assistance will be provided where able; else a pull request would be most welcome.

## Configuration

The URI structure is `sqlserver://configuration-name/queue-name`.

```c#
services.AddHopper()
    .UseSqlServerQueue(builder =>
    {
        builder.Configure("shuttle", options =>
        {
            options.ConnectionString = "server=.;database=shuttle;user id=sa;password=Pass!000;TrustServerCertificate=true";
            options.Schema = "dbo";
        });
    });
```

### Outbox Support

To enable outbox support for transactional message processing, use the `UseOutboxDbContext<TDbContext>()` method:

```c#
services.AddHopper()
    .UseSqlServerQueue(builder =>
    {
        builder.Configure("shuttle", options => { /* ... */ })
            .UseOutboxDbContext<YourDbContext>();
    });
```

`UseOutboxDbContext<TDbContext>()` inserts an `OutboxTransactionMiddleware<TDbContext>` before the `ISendTransportMessageMiddleware` of the `DispatchTransportMessageMiddleware`. It places the current transaction of the scoped `TDbContext` in the middleware context's features (`OutboxTransactionFeature`), and a message that is sent to a `sqlserver://` outbox work transport is then inserted using that transaction, so it is committed, or rolled back, along with the `TDbContext`. When there is no current transaction, or the transport is not the outbox, the message is inserted in its own (suppressed) transaction.

The default JSON settings structure is as follows:

```json
{
  "Shuttle": {
    "Hopper": {
      "SqlServerQueue": {
        "shuttle": {
          "ConnectionString": "connection-string",
          "Schema": "dbo"
        }
      }
    }
  }
}
``` 

## Options

| Option | Default	| Description |
| --- | --- | --- | 
| `ConnectionString` | | The server connection string. |
| `Schema` | `dbo` | The database schema to use. |
