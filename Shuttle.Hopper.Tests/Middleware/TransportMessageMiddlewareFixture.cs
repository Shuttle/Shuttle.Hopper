using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class TransportMessageMiddlewareFixture
{
    [Test]
    public async Task Should_be_able_execute_transport_message_middleware_with_optimal_performance_async()
    {
        var services = new ServiceCollection();

        services.AddHopper();

        var serviceProvider = services.BuildServiceProvider();

        var bus = serviceProvider.GetRequiredService<IBusControl>();

        var sw = new Stopwatch();
        var count = 0;

        await using (await bus.StartAsync())
        {
            var middleware = serviceProvider.GetRequiredService<ITransportMessageMiddleware>();

            sw.Start();

            while (sw.ElapsedMilliseconds < 1000)
            {
                await middleware.InvokeAsync(new(new())).ConfigureAwait(false);

                count++;
            }

            sw.Stop();
        }

        Console.WriteLine($@"[transport-message-assembly] : count = {count} / ms = {sw.ElapsedMilliseconds}");

        Assert.That(count, Is.GreaterThan(500));
    }
}
