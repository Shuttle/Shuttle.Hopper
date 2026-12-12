# OpenTelemetry

Adds OpenTelemetry-compatible metrics and distributed tracing to Shuttle.Hopper by observing the events already exposed on `HopperOptions` and `MiddlewareOptions`, and by inserting two middleware into Hopper's composite middleware — no changes are required to your handlers or `ITransport` implementations.

## Installation

```bash
dotnet add package Shuttle.Hopper.OpenTelemetry
```

## Registration

```csharp
services.AddHopper()
    .AddOpenTelemetry();
```

This wires two things onto the shared `HopperOptions` / `MiddlewareOptions` and the middleware definitions:

- **Metrics** – every `ITransport`-facing event on `HopperOptions` (message sent / received / acknowledged / released, not-handled, handler and deserialization exceptions, transport created / disposed, transport operations, deferred-message events) is recorded against a `Meter` named `Shuttle.Hopper`.
- **Tracing** – every composite middleware invocation (inbox, outbox, send, dispatch, deferred, startup, shutdown) is wrapped in an `Activity` from an `ActivitySource` named `Shuttle.Hopper`, and each inbound message gets its own child span covering its handler invocation. The span that creates an outgoing message is the parent of the span that handles it, so a trace continues across queues and processes.

The instrumentation is built on `System.Diagnostics.ActivitySource` / `System.Diagnostics.Metrics.Meter` directly, so this package has no dependency on the `OpenTelemetry` SDK — it only becomes "live" once something subscribes to those names, for example:

```csharp
services.AddOpenTelemetry()
    .WithTracing(builder => builder.AddSource("Shuttle.Hopper"))
    .WithMetrics(builder => builder.AddMeter("Shuttle.Hopper"));
```

## Metrics

| Name | Instrument | Unit | Description |
| --- | --- | --- | --- |
| `hopper.messages.sent` | Counter | `{message}` | Number of messages sent to a transport. |
| `hopper.messages.received` | Counter | `{message}` | Number of messages received from a transport. |
| `hopper.messages.acknowledged` | Counter | `{message}` | Number of messages acknowledged on a transport. |
| `hopper.messages.released` | Counter | `{message}` | Number of messages released back to a transport. |
| `hopper.messages.not_handled` | Counter | `{message}` | Number of messages for which no handler was registered. |
| `hopper.handler.exceptions` | Counter | `{exception}` | Number of exceptions raised by message handlers. |
| `hopper.deserialization.exceptions` | Counter | `{exception}` | Number of message or transport-message deserialization exceptions (tagged `hopper.stage`). |
| `hopper.transports.active` | UpDownCounter | `{transport}` | Number of transports currently created and not yet disposed. |
| `hopper.transport.operation.duration` | Histogram | `ms` | Duration of a create / delete / purge / has-pending transport operation. |
| `hopper.deferred_messages.returned` | Counter | `{message}` | Number of deferred messages returned to the inbox work queue. |
| `hopper.deferred_message_processing.adjusted` | Counter | `{event}` | Number of times deferred message processing was rescheduled. |
| `hopper.deferred_message_processing.halted` | Counter | `{event}` | Number of times deferred message processing was halted. |
| `hopper.transport_messages.deferred` | Counter | `{message}` | Number of transport messages deferred. |

Transport-scoped counters carry `hopper.transport.scheme` and `hopper.transport.name` tags.

## Tracing

- Every composite middleware invocation (`InboxMessageMiddleware`, `OutboxMiddleware`, `TransportMessageMiddleware`, `DispatchTransportMessageMiddleware`, `DeferredMessageMiddleware`, `StartupMiddleware`, `ShutdownMiddleware`) produces an `Activity` named after the composite middleware type. The activity is started by a `CompositeActivityMiddleware` that is inserted before the first middleware of the composite's definition, so it is `Activity.Current` for every middleware in the chain (and for anything that they call, such as a transport's client library). It is parented to whatever `Activity.Current` is ambient when the composite middleware is invoked: a caller's own span, an incoming ASP.NET Core request span, the span of the message being handled, or none.
- **Create** – the `TransportMessageMiddleware` activity (`ActivityKind.Producer`) covers assembling and serializing an outgoing message. The `TraceContextMiddleware`, inserted after the `IAssembleMessageMiddleware`, writes the current trace context (`traceparent` / `tracestate`), which is that of the `TransportMessageMiddleware` activity, and any baggage to `TransportMessage.Headers`. It uses the same header names as the W3C Trace Context and Baggage specifications for HTTP, so the same context propagates correctly whether the next hop is HTTP or a queue.
- **Dispatch** – the `DispatchTransportMessageMiddleware` activity (`ActivityKind.Producer`) is parented to the trace context in the headers of the message that it sends. Dispatching happens after the message has been created, once per subscriber when publishing, and possibly much later from the outbox, so every dispatch shows up in the trace of the message, nested under the activity that created it. When the ambient activity belongs to another trace (such as the outbox's), it is added as a link.
- **Receive** – the `MessageActivityMiddleware`, inserted before the `IHandleMessageMiddleware`, extracts those headers and uses them as the parent for a new `Activity` (`ActivityKind.Consumer`) named after the message type, so the span that handles a message is a child of the span that created it. Without a trace context in the headers, it is a child of the `InboxMessageMiddleware` activity. The activity wraps the handler invocation and the acknowledgement, and is `Activity.Current` within the message handler, so messages sent by the handler continue the trace. It is tagged with `hopper.message.id`, `hopper.message.type` and, where present, `hopper.message.correlation_id`.
- The composite middleware activities that have a transport message in their state are tagged with `hopper.message.id`, `hopper.message.type`, `hopper.message.correlation_id` and `hopper.message.recipient`, where present.
- A failure marks the message-level `Activity` (when handling had started) and the composite-level `Activity` with `ActivityStatusCode.Error` and records the exception via `Activity.AddException`, also when a failure middleware then handles the exception (reported through `MiddlewareOptions.MiddlewareFailed`).

A trace across two endpoints therefore looks like this:

```
POST /orders                              (ASP.NET Core)
  TransportMessageMiddleware              (create)
    DispatchTransportMessageMiddleware    (dispatch to the recipient's queue)
    Orders.Messages.ValidateOrder         (receive, in the other endpoint)
      TransportMessageMiddleware          (create, from the message handler)
        DispatchTransportMessageMiddleware
        ...
```

Each poll of an inbox is an `InboxMessageMiddleware` activity without a parent, so with a sampler that records every root span, every poll (including the ones that find no message) is a trace of its own. The handling of a message that carries a trace context is part of the sender's trace regardless, so such root spans may be dropped by a custom sampler (e.g. a `ParentBasedSampler` whose root sampler drops spans named `InboxMessageMiddleware`).

## Extension points

- `HopperTelemetry.ActivitySource` / `HopperTelemetry.Meter` – the shared instances used throughout; exposed so you can add your own spans or measurements under the same names.
- `TraceContext.Inject` / `TraceContext.ExtractContext` / `TraceContext.ExtractBaggage` – the W3C header propagation helpers, exposed for use outside the standard middleware (for example, in a custom `ITransport` or an HTTP integration layer).
