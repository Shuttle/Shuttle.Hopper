using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.AzureEventHubs.Tests;

public class EventHubMiddlewareExceptionHandlingFixture : MiddlewareExceptionFixture
{
    [Test]
    public async Task Should_be_able_to_handle_exceptions_in_the_inbox_middleware_async()
    {
        await TestExceptionHandlingAsync(AzureEventHubsConfiguration.GetServiceCollection(), "azureeh://azure/{0}");
    }
}