using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.AmazonSqs.Tests;

public class AmazonSqsQueueMiddlewareExceptionHandlingFixture : MiddlewareExceptionFixture
{
    [Test]
    public async Task Should_be_able_to_handle_exceptions_in_the_inbox_middleware_async()
    {
        await TestExceptionHandlingAsync(AmazonSqsConfiguration.GetServiceCollection(), "amazonsqs://local/{0}");
    }
}