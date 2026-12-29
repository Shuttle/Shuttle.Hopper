# Shuttle.Hopper

Shuttle.Hopper is a comprehensive message bus implementation that facilitates message-driven communication between different components of an application. It provides a robust and flexible architecture for building distributed systems.

## Packages

All of the following packages are developed in the [Shuttle.Hopper](https://github.com/Shuttle/Shuttle.Hopper) repository and released together using the same (lock-step) version:

| Package | Description |
| --- | --- |
| `Shuttle.Hopper` | The core message bus. |
| `Shuttle.Hopper.Testing` | Fixture base classes used to test transport and subscription implementations. |
| `Shuttle.Hopper.OpenTelemetry` | OpenTelemetry instrumentation. |
| `Shuttle.Hopper.Plugins` | Loads transports at runtime from plugin folders. |
| `Shuttle.Hopper.AmazonSqs` | Amazon SQS transport. |
| `Shuttle.Hopper.AzureEventHubs` | Azure Event Hubs transport. |
| `Shuttle.Hopper.AzureStorageQueues` | Azure Storage Queues transport. |
| `Shuttle.Hopper.Kafka` | Kafka transport. |
| `Shuttle.Hopper.RabbitMQ` | RabbitMQ transport. |
| `Shuttle.Hopper.SqlServer.Queue` | Sql Server table-based transport. |
| `Shuttle.Hopper.SqlServer.Subscription` | Sql Server subscription storage. |

Each transport's test project contains a `DOCKER.md` describing how to run the infrastructure its fixtures require.

## Installation

```bash
dotnet add package Shuttle.Hopper
```

## Registration

To use Shuttle.Hopper, you need to register it with your service collection:

```csharp
services.AddHopper(options =>
{
    // Configure Hopper options here
});
```

*Note: While configuring options via code is supported as shown above, binding from `IConfiguration` (e.g., using `appsettings.json`) is preferable in most cases.*

The `AddHopper` method returns a `HopperBuilder` that can be used to further configure the bus, such as adding message handlers and subscriptions.

## Messaging Operations

The core interface for sending and publishing messages is `IBus`.

### `IBus`

You can use `IBus` to send commands or publish events:

```csharp
// Sending a command
await bus.SendAsync(new MyCommand { Value = "Hello" });

// Publishing an event
await bus.PublishAsync(new MyEvent { OccurredAt = DateTime.Now });
```

## Message Handlers

Shuttle.Hopper supports two types of message handlers:

### `IContextMessageHandler<T>`

This handler receives an `IHandlerContext<T>` providing access to the message, the middleware context of the inbox invocation that is handling the message (`MiddlewareContext`), and the ability to send or publish messages within the handler context.

```csharp
public class MyContextHandler : IContextMessageHandler<MyMessage>
{
    public async Task HandleAsync(IHandlerContext<MyMessage> context, CancellationToken cancellationToken = default)
    {
        // Handle the message
        var message = context.Message;

        // Access the transport message that is being handled
        var transportMessage = context.MiddlewareContext.State.TransportMessage;
        
        // Use the context to send another message
        await context.SendAsync(new AnotherMessage());
    }
}
```

### `IMessageHandler<T>`

This handler receives the message directly, which is useful for simpler handling scenarios.

```csharp
public class MySimpleHandler : IMessageHandler<MyMessage>
{
    public async Task HandleAsync(MyMessage message, CancellationToken cancellationToken = default)
    {
        // Handle the message
        Console.WriteLine(message.Value);
    }
}
```

### Delegate Handlers

You can also register delegates (such as lambda expressions) directly to handle messages without implementing an interface. A delegate can optionally accept an `IHandlerContext<T>` or just the message type, and must return a `Task` or `ValueTask`. An optional `CancellationToken` may also be passed into the delegate if required.

```csharp
services.AddHopper(options => { ... })
    .AddMessageHandler(async (IHandlerContext<MyMessage> context, CancellationToken cancellationToken) =>
    {
        // Handle the message using the context
        await context.SendAsync(new AnotherMessage(), builder: null, cancellationToken: cancellationToken);
    })
    .AddMessageHandler(async (MyMessage message) => 
    {
        // Handle the message directly
        Console.WriteLine(message.Value);
    });
```

### Registering Message Handlers

Interface-based message handlers can be registered using the `HopperBuilder`:

```csharp
services.AddHopper(options => { ... })
    .AddMessageHandler<MyContextHandler>()
    .AddMessageHandler<MySimpleHandler>()
    .AddMessageHandlersFrom(typeof(MyContextHandler).Assembly);
```

## Subscriptions

You can add subscriptions to the bus using the `HopperBuilder`:

```csharp
services.AddHopper(options => { ... })
    .AddSubscription<MyEvent>();
```

## Transports

Shuttle.Hopper abstracts over physical transport implementations via the `ITransport` and `ITransportFactory` interfaces. To perform actual message passing, you'll need to install an implementation package suited for your infrastructure (e.g., `Shuttle.Hopper.RabbitMQ`, `Shuttle.Hopper.AzureStorageQueues` or `Shuttle.Hopper.Kafka`; see [Packages](#packages)) and ensure its transport factory is registered. Depending on the transport, you may also define `UriMappingOptions` to map your application's abstract logical URIs to physical queue locations.

When the transport is not known beforehand, `Shuttle.Hopper.Plugins` may be used to load it at runtime, which means that the application does not need to reference any transport package. All the transports in this repository can be loaded in this way (see the [Shuttle.Hopper.Plugins README](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.Plugins/README.md)).

### Implementing a transport

To allow a transport to be loaded by `Shuttle.Hopper.Plugins`, implement `ITransportPlugin` and identify the implementation using the `TransportPlugin` assembly attribute (see [Creating a plugin](https://github.com/Shuttle/Shuttle.Hopper/blob/master/Shuttle.Hopper.Plugins/README.md#creating-a-plugin)).

An `ITransport` implementation receives the `IMiddlewareContext` of the middleware invocation in which each operation is performed:

```csharp
public interface ITransport
{
    TransportType Type { get; }
    TransportUri Uri { get; }
    ValueTask<bool> HasPendingAsync(CancellationToken cancellationToken = default);
    Task AcknowledgeAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task<ReceivedMessage?> ReceiveAsync(IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task ReleaseAsync(object acknowledgementToken, IMiddlewareContext context, CancellationToken cancellationToken = default);
    Task SendAsync(Stream stream, IMiddlewareContext context, CancellationToken cancellationToken = default);
}
```

The `TransportMessage` of the invocation, when there is one, is available using `context.GetTransportMessage()`, and data added by other middleware is available from `context.Features`.

## Middleware

All message processing is performed by composite middleware from [Shuttle.Middleware](https://github.com/Shuttle/Shuttle.Middleware), which replaced `Shuttle.Pipelines` (and its pipelines, observers and `IState`) in version `23.0.0`. Each composite middleware invokes an ordered chain of middleware, and each middleware type is a named anchor, so functionality can be inserted before or after, can replace, or can remove any part of the processing without changing Hopper itself.

| Composite middleware | Purpose | Middleware (in order) |
| --- | --- | --- |
| `StartupMiddleware` | Starts the bus. | `IConfigureBusMiddleware`, `ICreatePhysicalTransportsMiddleware`, `IConfigureThreadPoolsMiddleware`, `IStartThreadPoolsMiddleware` |
| `ShutdownMiddleware` | Stops the bus. | `IDisposeTransportsMiddleware` |
| `InboxMessageMiddleware` | Receives, and handles, the next message on an inbox. | `IReceiveFailureMiddleware`, `IReceiveWorkMessageMiddleware`, `IDeserializeTransportMessageMiddleware`, `IDeferTransportMessageMiddleware`, `IDeserializeMessageMiddleware`, `IHandleMessageMiddleware`, `IAcknowledgeMessageMiddleware` |
| `DeferredMessageMiddleware` | Returns the next deferred message, when it is due, to its work transport. | `IDeferredMessageFailureMiddleware`, `IReceiveDeferredMessageMiddleware`, `IDeserializeTransportMessageMiddleware`, `IProcessDeferredMessageMiddleware` |
| `OutboxMiddleware` | Sends the next message on the outbox to its recipient. | `IOutboxFailureMiddleware`, `IReceiveWorkMessageMiddleware`, `IDeserializeTransportMessageMiddleware`, `ISendOutboxMessageMiddleware`, `IAcknowledgeMessageMiddleware` |
| `TransportMessageMiddleware` | Creates the `TransportMessage` for a message that is sent or published. | `IAssembleMessageMiddleware`, `ISerializeMessageMiddleware` |
| `DispatchTransportMessageMiddleware` | Sends a `TransportMessage` to its recipient. | `IFindMessageRouteMiddleware`, `ISerializeTransportMessageMiddleware`, `ISendTransportMessageMiddleware` |

Every invocation receives a new state instance (e.g. `InboxMessageState`). Middleware depend on read-only capability interfaces of the state, such as `ITransportMessageState`, `IReceivedMessageState`, `IMessageState`, `IMessageFailureState` and `IInboxMessageState`, so a middleware written against an interface may be used in any composite middleware whose state implements it.

### Adding middleware

The following middleware runs around the message handler of every inbox message:

```csharp
public interface IAuditMiddleware : IMiddleware<IInboxMessageState>;

public class AuditMiddleware(ILogger<AuditMiddleware> logger) : IAuditMiddleware
{
    public async Task InvokeAsync(IMiddlewareContext<IInboxMessageState> context, MiddlewareDelegate next, CancellationToken cancellationToken = default)
    {
        await next(cancellationToken);

        if (context.State.MessageHandlerInvoked)
        {
            logger.LogInformation("Handled message '{MessageType}'.", context.State.TransportMessage?.MessageType);
        }
    }
}

services.AddHopper(options => { ... });

services.AddMiddleware()
    .AddMiddleware<IAuditMiddleware, AuditMiddleware>()
    .ConfigureMiddleware<InboxMessageMiddleware>(definition => definition.InsertBefore<IHandleMessageMiddleware, IAuditMiddleware>());
```

A middleware either calls `next` or calls `context.Abort()`. Exceptions propagate up the chain to the failure middleware (`IReceiveFailureMiddleware`, `IOutboxFailureMiddleware`, `IDeferredMessageFailureMiddleware`) at the start of the receiving composite middleware, which applies the `IBusPolicy`.

The middleware context of an inbox invocation is available to a message handler using `IHandlerContext.MiddlewareContext`, and all event arguments that are raised within a middleware invocation (e.g. `MessageReceivedEventArgs`, `HandlerExceptionEventArgs`) derive from `MiddlewareContextEventArgs`, which exposes its `Context`.

## Processing Concepts

Shuttle.Hopper provides advanced architectural features such as inbox processing, outbox atomic messaging, and deferred dispatch. 

### Inbox and Outbox Processing

The `InboxProcessor` and `OutboxProcessor` can be configured via `HopperOptions`. 
*   **Inbox processing** defines where work messages arrive and where failure messages go.
*   **Outbox processing** acts as a staging queue, ensuring atomic dispatch in distributed transaction boundaries.

```json
{
  "Shuttle": {
    "Hopper": {
      "Inbox": {
        "WorkTransportUri": "queue://inbox-work",
        "ErrorTransportUri": "queue://inbox-error",
        "ThreadCount": 5
      },
      "Outbox": {
        "WorkTransportUri": "queue://outbox-work",
        "ErrorTransportUri": "queue://outbox-error"
      }
    }
  }
}
```

### Additional Inboxes

An endpoint may process one or more additional inbox work queues next to its primary `Inbox`, without an extra deployment. Each additional inbox is registered by name using `AddInbox` and gets its own dedicated processor threads and idle back-off, so a busy queue does not starve another. There is no precedence between the queues.

```csharp
services
    .AddHopper(options =>
    {
        configuration.GetSection(HopperOptions.SectionName).Bind(options);
    })
    .AddInbox("priority");
```

```json
{
  "Shuttle": {
    "Hopper": {
      "Inbox": {
        "WorkTransportUri": "azuresq://azure/my-server-work",
        "DeferredTransportUri": "azuresq://azure/my-server-deferred",
        "ErrorTransportUri": "azuresq://azure/shuttle-error"
      },
      "AdditionalInboxes": {
        "priority": {
          "WorkTransportUri": "azuresq://azure/my-server-work-priority",
          "ThreadCount": 2
        }
      }
    }
  }
}
```

The options may also be set in code, with or without a configuration entry:

```csharp
.AddInbox("priority", options => options.WorkTransportUri = new("azuresq://azure/my-server-work-priority"));
```

The following rules apply to an additional inbox:

*   The primary `Inbox.WorkTransportUri` is required whenever additional inboxes exist.
*   `WorkTransportUri` is required, and neither it nor `DeferredTransportUri` may be any other transport uri used by the endpoint (the primary inbox's work, deferred and error transports, the outbox's transports, or another additional inbox's work, deferred or error transport).
*   `ErrorTransportUri` is optional; when it is not set the primary inbox's error transport is used.
*   `DeferredTransportUri` is optional:
    *   when it is not set, deferred messages are parked on the primary inbox's deferred transport, and `DeferredMessageProcessorResetInterval` and `DeferredMessageProcessorIdleDuration` are ignored;
    *   when it is set, the additional inbox gets its own deferred message processor thread that uses its own `DeferredMessageProcessorResetInterval` and `DeferredMessageProcessorIdleDuration`, and an error transport (its own or that of the primary inbox) is required. The primary inbox does not need a deferred transport in this case.
*   `ThreadCount`, `MaximumFailureCount`, `IdleDurations` and `IgnoreOnFailureDurations` behave as they do for the primary inbox.
*   Inbox names are case-insensitive, and an `AdditionalInboxes` entry that has not been registered using `AddInbox` causes the bus to fail on start.
*   Registering the same name more than once using `AddInbox` throws an `InvalidOperationException`.

A message may be sent to an additional inbox of the sending endpoint by name:

```csharp
await bus.SendAsync(new ProcessOrder(), builder => builder.ToInbox("priority"));
```

When the additional inbox is optional, a message may be sent to self using the name of an additional inbox instead:

```csharp
await bus.SendAsync(new ProcessOrder(), builder => builder.ToSelf("priority"));
```

The following semantics apply:

*   `ToInbox` sets the message's `RecipientInboxWorkTransportUri` to the additional inbox's work transport uri. It may not be combined with `ToSelf`, `AsReply` or `WithRecipient`, and sending to a name that has not been configured throws an `InvalidOperationException`.
*   `ToSelf(name)` sends the message to the additional inbox with the given name. Unlike `ToInbox`, a name that has not been configured does not throw: a warning (event id `1005`) is logged by `AssembleMessageMiddleware` and the message is sent to the primary inbox, as with `ToSelf()`. This allows an endpoint to target an optional additional inbox that may not be configured in every deployment. It may not be combined with `ToInbox`, `AsReply` or `WithRecipient`.
*   `SenderInboxWorkTransportUri` and `ToSelf()` use the primary inbox, which remains the endpoint's identity. Replies to messages taken from an additional inbox therefore arrive on the primary inbox, and a handler that sends a message using `ToSelf()` sends it to the primary inbox.
*   Subscriptions and published events target the primary inbox only. Additional inboxes are intended for direct sends using `ToInbox`, `WithRecipient` or message routes.
*   A deferred message (including a failed message that is retried after an ignore duration) that is parked on the primary inbox's deferred transport is returned to the additional inbox whose work transport uri matches the message's `RecipientInboxWorkTransportUri`; any other message is returned to the primary inbox. The match is on the work transport's `Uri`, which a transport may normalise (for instance by replacing a `.` host with the machine name), so a recipient written in another form (or, for a `resolver://` inbox, using the resolved uri) does not match, and the path is case-sensitive. `ToInbox` always produces a matching recipient. A message placed on an additional inbox queue with a different or empty recipient moves to the primary inbox after its first deferral. An additional inbox with its own deferred transport always receives its deferred messages back.
*   Additional inbox thread pools use the service key `InboxProcessor:{name}`, and an additional inbox's own deferred message processor uses `DeferredMessageProcessor:{name}`, with the name lower-cased; these are visible in the `ThreadingOptions` events.

### Deferred Messages

If an application requires messages to be deferred and processed at a later time, you can configure the `DeferredTransportUri` in your `InboxOptions`. Shuttle.Hopper will actively monitor this endpoint using a `DeferredMessageProcessor` to pick up the deferred messages when appropriate. An additional inbox either shares the primary inbox's deferred transport or has its own `DeferredMessageProcessor` (see [Additional Inboxes](#additional-inboxes)).

## Message Routing

For outbound commands (`SendAsync`), the bus determines the correct destination through an `IMessageRouteProvider`. You can route messages by configuring `MessageRouteOptions` with matching specifications (e.g., regex matching, starts-with matching, specific assemblies, or explicit type lists):

```json
{
  "Shuttle": {
    "Hopper": {
      "MessageRoutes": [
        {
          "Uri": "queue://external-service",
          "Specifications": [
            {
              "Name": "StartsWith",
              "Value": "MyCompany.Messages"
            },
            {
              "Name": "Assembly",
              "Value": "MyCompany.Messages.Assembly"
            }
          ]
        }
      ]
    }
  }
}
```

## Bus Control

The `IBusControl` interface is used to start and stop the bus dynamically.

### `IBusControl`

```csharp
public interface IBusControl : IDisposable, IAsyncDisposable
{
    bool Started { get; }
    Task<IBusControl> StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
}
```

### .NET Generic Host Support

Shuttle.Hopper integrates elegantly into the standard .NET `IHostedService` lifecycle. If the `AutoStart` option is set to `true` (which is the default), a registered `BusHostedService` automatically handles starting and stopping the bus alongside your application host.