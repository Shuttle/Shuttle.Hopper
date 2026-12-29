using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shuttle.Contract;
using Microsoft.Data.SqlClient;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Subscription;

public interface ISubscriptionMiddleware : IMiddleware<object>;

/// <summary>
///     Ensures that the inbox is subscribed to the message types in `HopperOptions.Subscription`; appended to the
///     `StartupMiddleware`.
/// </summary>
public class SubscriptionMiddleware(IOptions<HopperOptions> hopperOptions, IOptions<SqlServerSubscriptionOptions> sqlSubscriptionOptions, IDbContextFactory<SqlServerSubscriptionDbContext> dbContextFactory)
    : ISubscriptionMiddleware
{
    private readonly IDbContextFactory<SqlServerSubscriptionDbContext> _dbContextFactory = Guard.AgainstNull(dbContextFactory);
    private readonly HopperOptions _hopperOptions = Guard.AgainstNull(Guard.AgainstNull(hopperOptions).Value);
    private readonly SqlServerSubscriptionOptions _sqlServerSubscriptionOptions = Guard.AgainstNull(Guard.AgainstNull(sqlSubscriptionOptions).Value);

    public async Task InvokeAsync(IMiddlewareContext<object> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        List<string> messageTypes = _hopperOptions.Subscription.Mode == SubscriptionMode.Disabled ? [] : [.. _hopperOptions.Subscription.MessageTypes];

        // An application that only publishes messages has nothing to subscribe to, and does not require an inbox.
        if (messageTypes.Count > 0 && _hopperOptions.Inbox.WorkTransportUri == null)
        {
            throw new InvalidOperationException(Hopper.Resources.SubscribeWithNoInboxException);
        }

        await using var dbContext = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

        // Only values are passed as parameters, since SQL Server does not accept parameters for identifiers; the schema
        // is restricted to a plain identifier by `SqlServerSubscriptionOptionsValidator` and is bracket-quoted here.
        var table = $"{QuoteName(_sqlServerSubscriptionOptions.Schema)}.[SubscriberMessageType]";

        if (_sqlServerSubscriptionOptions.ConfigureDatabase)
        {
            var sql = $@"
DECLARE @lock_result INT;
EXEC @lock_result = sp_getapplock @Resource = @LockResource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 15000;

BEGIN TRY
    IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = @Schema)
    BEGIN
        DECLARE @create_schema NVARCHAR(MAX) = N'CREATE SCHEMA ' + QUOTENAME(@Schema);
        EXEC sp_executesql @create_schema;
    END

    IF OBJECT_ID (QUOTENAME(@Schema) + '.[SubscriberMessageType]', 'U') IS NULL 
    BEGIN
        CREATE TABLE {table}
        (
            [MessageType] [varchar](250) NOT NULL,
            [InboxWorkQueueUri] [varchar](250) NOT NULL,
            CONSTRAINT [PK_SubscriberMessageType] PRIMARY KEY CLUSTERED ([MessageType] ASC, [InboxWorkQueueUri] ASC)
        )
    END
END TRY
BEGIN CATCH
    EXEC sp_releaseapplock @Resource = @LockResource, @LockOwner = 'Session';
    THROW;
END CATCH

EXEC sp_releaseapplock @Resource = @LockResource, @LockOwner = 'Session';
";

            await dbContext.Database.ExecuteSqlRawAsync(sql,
            [
                new SqlParameter("@LockResource", typeof(SubscriptionMiddleware).FullName),
                new SqlParameter("@Schema", _sqlServerSubscriptionOptions.Schema)
            ], cancellationToken);
        }

        var inboxWorkQueueUri = _hopperOptions.Inbox.WorkTransportUri?.ToString() ?? string.Empty;
        var missingMessageTypes = new List<string>();

        var countSql = $@"
SELECT 
    COUNT(1) AS [Value] 
FROM 
    {table} 
WHERE 
    MessageType = @MessageType AND InboxWorkQueueUri = @InboxWorkQueueUri";

        var insertSql = $@"
INSERT INTO {table}
(
    MessageType, 
    InboxWorkQueueUri
)
VALUES 
(
    @MessageType, 
    @InboxWorkQueueUri
)";

        foreach (var messageType in messageTypes)
        {
            var isSubscribed = await dbContext.Database
                .SqlQueryRaw<int>(countSql, new SqlParameter("@MessageType", messageType), new SqlParameter("@InboxWorkQueueUri", inboxWorkQueueUri))
                .SingleOrDefaultAsync(cancellationToken) > 0;

            if (isSubscribed)
            {
                continue;
            }

            switch (_hopperOptions.Subscription.Mode)
            {
                case SubscriptionMode.Standard:
                {
                    await dbContext.Database.ExecuteSqlRawAsync(insertSql, [new SqlParameter("@MessageType", messageType), new SqlParameter("@InboxWorkQueueUri", inboxWorkQueueUri)], cancellationToken);
                    break;
                }
                case SubscriptionMode.FailWhenMissing:
                {
                    missingMessageTypes.Add(messageType);
                    break;
                }
            }
        }

        if (missingMessageTypes.Any())
        {
            throw new ApplicationException(string.Format(Resources.MissingSubscriptionException, string.Join(",", missingMessageTypes)));
        }

        await Guard.AgainstNull(next)(cancellationToken).ConfigureAwait(false);
    }

    private static string QuoteName(string identifier)
    {
        return $"[{identifier.Replace("]", "]]")}]";
    }
}