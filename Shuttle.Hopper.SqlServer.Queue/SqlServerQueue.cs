using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shuttle.Contract;
using Shuttle.Streams;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Transactions;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Queue;

public class SqlServerQueue : ITransport, ICreateTransport, IDeleteTransport, IPurgeTransport
{
    private readonly SqlServerQueueDbContext _dbContext;
    private readonly Type _guidType = typeof(Guid);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<SqlServerQueue> _logger;
    private readonly HopperOptions _serviceBusOptions;
    private readonly SqlServerQueueOptions _sqlServerQueueOptions;
    private readonly byte[] _unacknowledgedHash = MD5.HashData(Encoding.ASCII.GetBytes($@"{Environment.MachineName}\\{AppDomain.CurrentDomain.BaseDirectory}"));
    private readonly bool _outbox;
    private bool _initialized;
    private readonly DbContextOptions<SqlServerQueueDbContext> _dbContextOptions;
    private readonly string _table;

    public SqlServerQueue(HopperOptions hopperOptions, SqlServerQueueOptions sqlServerQueueOptions, TransportUri uri, ILogger<SqlServerQueue>? logger = null)
    {
        _logger = logger ?? NullLogger<SqlServerQueue>.Instance;
        _serviceBusOptions = Guard.AgainstNull(hopperOptions);
        _sqlServerQueueOptions = Guard.AgainstNull(sqlServerQueueOptions);
        Uri = Guard.AgainstNull(uri);

        // Only values can be passed as parameters, since SQL Server does not accept parameters for identifiers; the
        // schema and transport names are therefore bracket-quoted wherever they are part of the SQL text.
        _table = $"{QuoteName(_sqlServerQueueOptions.Schema)}.{QuoteName(Uri.TransportName)}";

        _dbContextOptions = new DbContextOptionsBuilder<SqlServerQueueDbContext>()
            .UseSqlServer(sqlServerQueueOptions.ConnectionString)
            .Options;

        _outbox = hopperOptions.Outbox.WorkTransportUri is not null && hopperOptions.Outbox.WorkTransportUri.Equals(uri.Uri);
        _dbContext = new(_dbContextOptions);
    }

    public async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        var indexName = $"IX_{Uri.TransportName}_UnacknowledgedId";
        var sql = $@"
IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = @Schema)
BEGIN
    DECLARE @create_schema NVARCHAR(MAX) = N'CREATE SCHEMA ' + QUOTENAME(@Schema);
    EXEC sp_executesql @create_schema;
END

IF OBJECT_ID (@Table, 'U') IS NULL 
BEGIN
	CREATE TABLE {_table}
    (
		[SequenceId] [bigint] IDENTITY(1,1) NOT NULL,
		[MessageId] [UNIQUEIDENTIFIER] NOT NULL,
		[MessageBody] [VARBINARY](MAX) NOT NULL,
		[UnacknowledgedHash] BINARY(16) NULL,
		[UnacknowledgedDate] DATETIME NULL,
		[UnacknowledgedId] [UNIQUEIDENTIFIER] NULL,
	    CONSTRAINT {QuoteName($"PK_{Uri.TransportName}")} PRIMARY KEY CLUSTERED 
	    (
		    [SequenceId] ASC
	    ) 
        ON 
            [PRIMARY]
	) 
    ON 
        [PRIMARY] TEXTIMAGE_ON [PRIMARY]
END

IF INDEXPROPERTY(OBJECT_ID(@Table), @IndexName, 'IndexId') IS NULL
BEGIN
    CREATE NONCLUSTERED INDEX 
        {QuoteName(indexName)}
    ON 
        {_table}
        (
            UnacknowledgedId
        ) 
    WITH
        ( 
            STATISTICS_NORECOMPUTE = OFF, 
            IGNORE_DUP_KEY = OFF, 
            ALLOW_ROW_LOCKS = ON, 
            ALLOW_PAGE_LOCKS = ON
        ) 
    ON 
        [PRIMARY]
END
";

        await _dbContext.Database.ExecuteSqlRawAsync(sql,
        [
            new SqlParameter("@Schema", _sqlServerQueueOptions.Schema),
            new SqlParameter("@Table", _table),
            new SqlParameter("@IndexName", indexName)
        ], cancellationToken);
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        var sql = $@"
IF OBJECT_ID(@Table, 'U') IS NOT NULL
BEGIN
    DROP TABLE {_table}
END
";

        await _dbContext.Database.ExecuteSqlRawAsync(sql, [new SqlParameter("@Table", _table)], cancellationToken);
    }

    public async Task PurgeAsync(CancellationToken cancellationToken = default)
    {
        var sql = $"TRUNCATE TABLE {_table}";

        await _dbContext.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }

    public async ValueTask<bool> HasPendingAsync(CancellationToken cancellationToken = default)
    {
        LogMessage.Operation(_logger, Uri.Uri.Scheme, Uri.TransportName, "[has-pending/starting]");

        await _serviceBusOptions.TransportOperation.InvokeAsync(new(this, "[has-pending/starting]"), cancellationToken);

        bool result;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_initialized)
            {
                await InitializeAsync(cancellationToken);
            }

            var sql = $"SELECT COUNT(*) [Value] FROM {_table}";

            var count = await _dbContext.Database
                .SqlQueryRaw<int>(sql)
                .SingleOrDefaultAsync(cancellationToken);

            result = count > 0;
        }
        finally
        {
            _lock.Release();
        }

        LogMessage.Operation(_logger, Uri.Uri.Scheme, Uri.TransportName, "[has-pending]");

        await _serviceBusOptions.TransportOperation.InvokeAsync(new(this, "[has-pending]", result), cancellationToken);

        return result;
    }

    public async Task AcknowledgeAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        if (Guard.AgainstNull(acknowledgementToken).GetType() != _guidType)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            using var scope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

            if (!_initialized)
            {
                await InitializeAsync(cancellationToken);
            }

            var sql = $"DELETE FROM {_table} WHERE UnacknowledgedId = @UnacknowledgedId";

            await _dbContext.Database.ExecuteSqlRawAsync(sql, [new SqlParameter("@UnacknowledgedId", acknowledgementToken)], cancellationToken);
            scope.Complete();
        }
        finally
        {
            _lock.Release();
        }

        LogMessage.MessageAcknowledged(_logger, Uri.Uri.Scheme, Uri.TransportName);

        await _serviceBusOptions.MessageAcknowledged.InvokeAsync(new(this, acknowledgementToken, context), cancellationToken);
    }

    public async Task<ReceivedMessage?> ReceiveAsync(IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        ReceivedMessage? receivedMessage;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            using var scope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

            if (!_initialized)
            {
                await InitializeAsync(cancellationToken);
            }

            var closeConnection = false;
            var connection = _dbContext.Database.GetDbConnection();

            Message message;

            try
            {
                if (connection.State != ConnectionState.Open)
                {
                    await connection.OpenAsync(cancellationToken);
                    closeConnection = true;
                }

                await using var command = connection.CreateCommand();

                command.CommandText = $@"
SET XACT_ABORT ON;

DECLARE @HandleTransaction bit = 0;

IF (@@TRANCOUNT = 0)
BEGIN
    SET @HandleTransaction = 1;
    BEGIN TRAN;
END;

UPDATE {_table}
SET
    UnacknowledgedHash = @UnacknowledgedHash,
    UnacknowledgedDate = SYSUTCDATETIME(),
    UnacknowledgedId = @UnacknowledgedId
WHERE
    SequenceId = (
        SELECT TOP (1) SequenceId
        FROM {_table}
        WHERE UnacknowledgedHash IS NULL
        ORDER BY SequenceId
    );

SELECT
    SequenceId,
    MessageId,
    MessageBody,
    UnacknowledgedHash,
    UnacknowledgedDate,
    UnacknowledgedId
FROM {_table}
WHERE UnacknowledgedId = @UnacknowledgedId;

IF (@HandleTransaction = 1)
BEGIN
    COMMIT TRAN;
END;
";

                command.Parameters.Add(new SqlParameter("@UnacknowledgedHash", _unacknowledgedHash));
                command.Parameters.Add(new SqlParameter("@UnacknowledgedId", Guid.NewGuid()));

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);

                if (!await reader.ReadAsync(cancellationToken))
                {
                    return null;
                }

                message = new()
                {
                    SequenceId = reader.GetInt64(0),
                    MessageId = reader.GetGuid(1),
                    MessageBody = (byte[])reader[2],
                    UnacknowledgedHash = reader.IsDBNull(3) ? null : (byte[])reader[3],
                    UnacknowledgedDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4),
                    UnacknowledgedId = reader.IsDBNull(5) ? null : reader.GetGuid(5)
                };
            }
            finally
            {
                if (closeConnection)
                {
                    await connection.CloseAsync();
                }
            }

            scope.Complete();

            if (message == null)
            {
                return null;
            }

            var result = new MemoryStream(message.MessageBody);

            receivedMessage = new(result, message.UnacknowledgedId!.Value);
        }
        finally
        {
            _lock.Release();
        }

        if (receivedMessage != null)
        {
            LogMessage.MessageReceived(_logger, Uri.Uri.Scheme, Uri.TransportName);

            await _serviceBusOptions.MessageReceived.InvokeAsync(new(this, receivedMessage, context), cancellationToken);
        }

        return receivedMessage;
    }

    public async Task ReleaseAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        if (Guard.AgainstNull(acknowledgementToken).GetType() != _guidType)
        {
            return;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            IDbContextTransaction? transaction = null;

            try
            {
                using var scope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

                if (!_initialized)
                {
                    await InitializeAsync(cancellationToken);
                }

                transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

                var selectSql = $@"
SELECT 
    SequenceId, 
    MessageId, 
    MessageBody, 
    UnacknowledgedHash, 
    UnacknowledgedDate, 
    UnacknowledgedId 
FROM 
    {_table} 
WHERE 
    UnacknowledgedId = @UnacknowledgedId
";

                var message = await _dbContext.Database
                    .SqlQueryRaw<Message>(selectSql, new SqlParameter("@UnacknowledgedId", acknowledgementToken)).SingleOrDefaultAsync(cancellationToken);

                if (message == null)
                {
                    return;
                }

                var deleteSql = $"DELETE FROM {_table} WHERE UnacknowledgedId = @UnacknowledgedId";
                var insertSql = $"INSERT INTO {_table} (MessageId, MessageBody) values (@MessageId, @MessageBody)";

                await _dbContext.Database.ExecuteSqlRawAsync(deleteSql, [new SqlParameter("@UnacknowledgedId", acknowledgementToken)], cancellationToken);

                await _dbContext.Database.ExecuteSqlRawAsync(insertSql,
                    [
                        new SqlParameter("@MessageId", message.MessageId),
                        new SqlParameter("@MessageBody", message.MessageBody)
                    ],
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                scope.Complete();
            }
            catch (Exception)
            {
                if (transaction != null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                }

                throw;
            }
            finally
            {
                transaction?.Dispose();
            }
        }
        finally
        {
            _lock.Release();
        }

        LogMessage.MessageReleased(_logger, Uri.Uri.Scheme, Uri.TransportName);

        await _serviceBusOptions.MessageReleased.InvokeAsync(new(this, acknowledgementToken, context), cancellationToken);
    }

    public async Task SendAsync(Stream stream, IMiddlewareContext context, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(stream);

        var transportMessage = Guard.AgainstNull(Guard.AgainstNull(context).GetTransportMessage());
        var dbContextTransaction = context.Features.Get<OutboxTransactionFeature>()?.Transaction;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (!_outbox || dbContextTransaction == null)
            {
                using var scope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
                await InsertMessage(_dbContext);
                scope.Complete();
            }
            else
            {
                var dbContext = new SqlServerQueueDbContext(new DbContextOptionsBuilder<SqlServerQueueDbContext>()
                    .UseSqlServer(dbContextTransaction.GetDbTransaction().Connection!)
                    .Options);

                await dbContext.Database.UseTransactionAsync(dbContextTransaction.GetDbTransaction(), cancellationToken: cancellationToken);

                await InsertMessage(dbContext);
            }
        }
        finally
        {
            _lock.Release();
        }

        LogMessage.MessageEnqueued(_logger, Uri.Uri.Scheme, Uri.TransportName, transportMessage.MessageType, transportMessage.MessageId);

        await _serviceBusOptions.MessageSent.InvokeAsync(new(this, stream, context), cancellationToken);
        return;

        async Task InsertMessage(SqlServerQueueDbContext dbContext)
        {
            var sql = $"INSERT INTO {_table} (MessageId, MessageBody) values (@MessageId, @MessageBody)";

            await dbContext.Database.ExecuteSqlRawAsync(sql,
                [new SqlParameter("@MessageId", transportMessage.MessageId), new SqlParameter("@MessageBody", await stream.ToBytesAsync())], cancellationToken);
        }
    }

    public TransportType Type => TransportType.Queue;
    public TransportUri Uri { get; }

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        LogMessage.Operation(_logger, Uri.Uri.Scheme, Uri.TransportName, "[initialize/starting]");

        await _serviceBusOptions.TransportOperation.InvokeAsync(new(this, "[initialize/starting]"), cancellationToken);

        var sql = $@"
IF (OBJECT_ID(@Table, 'U') IS NULL)
    RETURN;

UPDATE
	{_table} 
SET
	UnacknowledgedHash = null,
	UnacknowledgedDate = null,
	UnacknowledgedId = null
WHERE 
	UnacknowledgedHash = @UnacknowledgedHash
";

        await _dbContext.Database.ExecuteSqlRawAsync(sql, [new SqlParameter("@Table", _table), new SqlParameter("@UnacknowledgedHash", _unacknowledgedHash)], cancellationToken);

        _initialized = true;

        LogMessage.Operation(_logger, Uri.Uri.Scheme, Uri.TransportName, "[initialize/completed]");

        await _serviceBusOptions.TransportOperation.InvokeAsync(new(this, "[initialize/completed]"), cancellationToken);
    }

    private static string QuoteName(string identifier)
    {
        return $"[{identifier.Replace("]", "]]")}]";
    }
}