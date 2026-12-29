using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Shuttle.Contract;
using Shuttle.Middleware;

namespace Shuttle.Hopper.Testing;

/// <summary>
///     Raises an exception when each of the first middleware of the inbox starts, once per middleware, and asserts that
///     the message is still available on the work transport once the failed invocation has been aborted.
/// </summary>
public class ReceiveMiddlewareExceptionFeature : IDisposable
{
    private static readonly SemaphoreSlim Lock = new(1, 1);

    private readonly List<ExceptionAssertion> _assertions = [];
    private readonly IBusConfiguration _busConfiguration;
    private readonly ILogger<ReceiveMiddlewareExceptionFeature> _logger;
    private readonly MiddlewareOptions _middlewareOptions;
    private string _assertionName = string.Empty;
    private volatile bool _failed;

    public ReceiveMiddlewareExceptionFeature(IOptions<MiddlewareOptions> middlewareOptions, IBusConfiguration busConfiguration, ILogger<ReceiveMiddlewareExceptionFeature>? logger = null)
    {
        _middlewareOptions = Guard.AgainstNull(Guard.AgainstNull(middlewareOptions).Value);
        _busConfiguration = Guard.AgainstNull(busConfiguration);
        _logger = logger ?? NullLogger<ReceiveMiddlewareExceptionFeature>.Instance;

        _middlewareOptions.MiddlewareAborted += MiddlewareAborted;
        _middlewareOptions.MiddlewareStarting += MiddlewareStarting;

        AddAssertion(nameof(IReceiveWorkMessageMiddleware));
        AddAssertion(nameof(IDeserializeTransportMessageMiddleware));
        AddAssertion(nameof(IDeferTransportMessageMiddleware));
        AddAssertion(nameof(IDeserializeMessageMiddleware));
    }

    public void Dispose()
    {
        _middlewareOptions.MiddlewareAborted -= MiddlewareAborted;
        _middlewareOptions.MiddlewareStarting -= MiddlewareStarting;
    }

    private async Task MiddlewareAborted(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Context.MiddlewareType != typeof(InboxMessageMiddleware) || string.IsNullOrEmpty(_assertionName))
        {
            return;
        }

        await Lock.WaitAsync(cancellationToken);

        try
        {
            var assertion = Guard.AgainstNull(GetAssertion(_assertionName));

            if (assertion.HasRun)
            {
                return;
            }

            _logger.LogInformation($"[ReceiveMiddlewareExceptionFeature:Invoking] : assertion = '{assertion.Name}'.");

            try
            {
                var receivedMessage = await _busConfiguration.Inbox!.WorkTransport!.ReceiveAsync(eventArgs.Context, cancellationToken);

                Assert.That(receivedMessage, Is.Not.Null);

                await _busConfiguration.Inbox.WorkTransport.ReleaseAsync(receivedMessage!.AcknowledgementToken, eventArgs.Context, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogInformation(ex, "[ReceiveMiddlewareExceptionFeature:Failed]");

                _failed = true;
            }

            assertion.MarkAsRun();

            _logger.LogInformation("[ReceiveMiddlewareExceptionFeature:Invoked] : assertion = '{AssertionName}'.", assertion.Name);
        }
        finally
        {
            Lock.Release();
        }
    }

    private Task MiddlewareStarting(MiddlewareEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Context.MiddlewareType == typeof(InboxMessageMiddleware) && GetAssertion(eventArgs.MiddlewareType.Name) != null)
        {
            ThrowException(eventArgs.MiddlewareType.Name);
        }

        return Task.CompletedTask;
    }

    private void AddAssertion(string name)
    {
        Lock.Wait();

        try
        {
            _assertions.Add(new(name));

            _logger.LogInformation($"[ReceiveMiddlewareExceptionFeature:Added] : assertion = '{name}'.");
        }
        finally
        {
            Lock.Release();
        }
    }

    private ExceptionAssertion? GetAssertion(string name)
    {
        return _assertions.Find(item => item.Name.Equals(name, StringComparison.InvariantCultureIgnoreCase));
    }

    public bool ShouldWait()
    {
        Lock.Wait();

        try
        {
            return !_failed && _assertions.Find(item => !item.HasRun) != null;
        }
        finally
        {
            Lock.Release();
        }
    }

    private void ThrowException(string name)
    {
        Lock.Wait();

        try
        {
            _assertionName = name;

            var assertion = Guard.AgainstNull(GetAssertion(_assertionName));

            if (assertion.HasRun)
            {
                return;
            }

            throw new AssertionException($"Testing assertion for '{name}'.");
        }
        finally
        {
            Lock.Release();
        }
    }
}
