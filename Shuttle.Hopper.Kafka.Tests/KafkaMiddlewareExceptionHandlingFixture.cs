using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.Kafka.Tests;

public class KafkaMiddlewareExceptionHandlingFixture : MiddlewareExceptionFixture
{
    [Test]
    public async Task Should_be_able_to_handle_exceptions_in_the_inbox_middleware_async()
    {
        await TestExceptionHandlingAsync(KafkaConfiguration.GetServiceCollection(), "kafka://local/{0}");
    }
}