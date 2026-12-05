using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class DispatchTransportMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_to_execute_dispatch_transport_message_middleware_with_optimal_performance_async()
    {
        var recipientInboxWorkTransportUri = new Uri("transport://null/null");

        var transportService = new Mock<ITransportService>();

        transportService.Setup(m => m.GetAsync(recipientInboxWorkTransportUri, It.IsAny<CancellationToken>())).ReturnsAsync(new Mock<ITransport>().Object);

        var services = new ServiceCollection();

        services.AddSingleton(transportService.Object);

        services.AddHopper();

        var serviceProvider = services.BuildServiceProvider();

        var bus = serviceProvider.GetRequiredService<IBusControl>();

        var transportMessage = new TransportMessage
        {
            Message = [],
            RecipientInboxWorkTransportUri = recipientInboxWorkTransportUri.ToString()
        };

        var sw = new Stopwatch();
        var count = 0;

        await using (await bus.StartAsync())
        {
            var middleware = serviceProvider.GetRequiredService<IDispatchTransportMessageMiddleware>();

            sw.Start();

            while (sw.ElapsedMilliseconds < 1000)
            {
                await middleware.InvokeAsync(new(transportMessage)).ConfigureAwait(false);

                count++;
            }

            sw.Stop();
        }

        Console.WriteLine($@"[message-dispatch] : count = {count} / ms = {sw.ElapsedMilliseconds}");

        Assert.That(count, Is.GreaterThan(250));
    }
}
