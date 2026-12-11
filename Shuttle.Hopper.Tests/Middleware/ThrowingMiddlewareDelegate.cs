using Shuttle.Middleware;

namespace Shuttle.Hopper.Tests;

public static class ThrowingMiddlewareDelegate
{
    /// <summary>
    ///     A `next` delegate that fails with an exception that wraps an `UnrecoverableHandlerException`.
    /// </summary>
    public static readonly MiddlewareDelegate Unrecoverable = _ => throw new Exception(string.Empty, new UnrecoverableHandlerException());
}
