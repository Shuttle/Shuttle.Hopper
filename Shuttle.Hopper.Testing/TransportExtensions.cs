namespace Shuttle.Hopper.Testing;

internal static class TransportExtensions
{
    extension(ITransport transport)
    {
        internal async Task TryDisposeAsync()
        {
            if (transport is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            }
            else
            {
                (transport as IDisposable)?.Dispose();
            }
        }
    }
}
