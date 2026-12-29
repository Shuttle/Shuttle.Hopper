using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Subscription.Tests;

[TestFixture]
public class SubscriptionMiddlewareFixture
{
    [TestCase(SubscriptionMode.Standard)]
    [TestCase(SubscriptionMode.FailWhenMissing)]
    public void Should_fail_when_subscribing_without_an_inbox(SubscriptionMode subscriptionMode)
    {
        Assert.ThrowsAsync<InvalidOperationException>(async () => await InvokeAsync(subscriptionMode, [typeof(MessageTypeOne).FullName!]));
    }

    [Test]
    public async Task Should_not_require_an_inbox_when_there_are_no_message_types_async()
    {
        Assert.That(await InvokeAsync(SubscriptionMode.Standard, []), Is.True);
    }

    [Test]
    public async Task Should_not_require_an_inbox_when_subscriptions_are_disabled_async()
    {
        Assert.That(await InvokeAsync(SubscriptionMode.Disabled, [typeof(MessageTypeOne).FullName!]), Is.True);
    }

    private static async Task<bool> InvokeAsync(SubscriptionMode subscriptionMode, List<string> messageTypes)
    {
        // The database is not accessed, since it is not configured and there is nothing to subscribe to.
        var serviceProvider = new ServiceCollection()
            .AddHopper(options =>
            {
                options.Subscription.Mode = subscriptionMode;
                options.Subscription.MessageTypes = messageTypes;
            })
            .UseSqlServerSubscription(options =>
            {
                options.ConnectionString = "Server=.;Database=not-accessed";
                options.ConfigureDatabase = false;
            })
            .Services
            .BuildServiceProvider();

        var nextInvoked = false;

        await serviceProvider.GetRequiredService<ISubscriptionMiddleware>().InvokeAsync(new MiddlewareContext<object>(typeof(object), new(), new Mock<IServiceProvider>().Object), _ =>
        {
            nextInvoked = true;

            return Task.CompletedTask;
        });

        return nextInvoked;
    }
}
