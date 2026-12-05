using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.RabbitMQ.Tests;

public class RabbitMQMiddlewareExceptionHandlingFixture : MiddlewareExceptionFixture
{
    [Test]
    public async Task Should_be_able_to_handle_exceptions_in_the_inbox_middleware_async()
    {
        await TestExceptionHandlingAsync(RabbitMQConfiguration.GetServiceCollection(), "rabbitmq://local/{0}");
    }
}