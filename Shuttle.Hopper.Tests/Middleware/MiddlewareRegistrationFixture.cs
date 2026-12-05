using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Shuttle.Hopper.Tests;

[TestFixture]
public class MiddlewareRegistrationFixture
{
    [Test]
    public async Task Should_be_able_to_call_AddHopper_more_than_once_async()
    {
        var services = new ServiceCollection();

        services.AddHopper();
        services.AddHopper(options => options.AutoStart = false);

        await using var serviceProvider = services.BuildServiceProvider();

        await using (await serviceProvider.GetRequiredService<IBusControl>().StartAsync())
        {
            await serviceProvider.GetRequiredService<ITransportMessageMiddleware>().InvokeAsync(new(new()));
        }
    }
}
