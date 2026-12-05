using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.AzureStorageQueues.Tests;

public class AzureStorageQueueMiddlewareExceptionHandlingFixture : MiddlewareExceptionFixture
{
    [Test]
    public async Task Should_be_able_to_handle_exceptions_in_the_inbox_middleware_async()
    {
        await TestExceptionHandlingAsync(AzureStorageQueueConfiguration.GetServiceCollection(), "azuresq://azure/{0}");
    }
}