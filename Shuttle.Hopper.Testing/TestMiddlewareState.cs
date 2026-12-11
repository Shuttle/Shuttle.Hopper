namespace Shuttle.Hopper.Testing;

/// <summary>
///     The state of a throwaway middleware context (see `ServiceProviderExtensions.CreateMiddlewareContext`), used when
///     calling `ITransport` methods directly in test code, outside of an actual middleware invocation.
/// </summary>
public class TestMiddlewareState : ITransportMessageState
{
    public TransportMessage? TransportMessage { get; set; }
}
