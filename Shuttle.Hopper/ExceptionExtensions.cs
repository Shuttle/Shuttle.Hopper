using Shuttle.Contract;

namespace Shuttle.Hopper;

internal static class ExceptionExtensions
{
    extension(Exception ex)
    {
        internal string AllMessages()
        {
            return string.Join(" / ", Guard.AgainstNull(ex).Chain().Select(item => item.Message));
        }

        private IEnumerable<Exception> Chain()
        {
            for (var exception = ex; exception != null; exception = exception.InnerException)
            {
                yield return exception;
            }
        }

        internal bool Contains<T>() where T : Exception
        {
            return Guard.AgainstNull(ex).Chain().OfType<T>().Any();
        }

        internal Exception TrimLeading<T>() where T : Exception
        {
            return Guard.AgainstNull(ex).Chain().FirstOrDefault(item => item.GetType() != typeof(T))
                   ?? throw new InvalidOperationException($"The entire exception chain consists of '{typeof(T).FullName}' exceptions.");
        }
    }
}
