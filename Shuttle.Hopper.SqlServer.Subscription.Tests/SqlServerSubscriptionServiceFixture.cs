using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using Shuttle.Middleware;

namespace Shuttle.Hopper.SqlServer.Subscription.Tests;

[TestFixture]
public class SqlServerSubscriptionServiceFixture
{
    private readonly Uri _workTransportUri = new("queue://./work");

    [Test]
    public async Task Should_be_able_perform_standard_subscriptions_async()
    {
        var subscriptionService = await ExerciseSubscriptionServiceAsync(SubscriptionMode.Standard, [typeof(MessageTypeOne).FullName!]);

        var uris = (await subscriptionService.GetSubscribedUrisAsync(new MessageTypeOne())).ToList();

        Assert.That(uris.Count, Is.EqualTo(1));
        Assert.That(uris.ElementAt(0), Is.EqualTo(_workTransportUri));
    }

    [Test]
    public async Task Should_be_able_to_ignore_subscribe_async()
    {
        var subscriptionService = await ExerciseSubscriptionServiceAsync(SubscriptionMode.Disabled, [typeof(MessageTypeOne).FullName!]);

        List<string> uris = [];

        try
        {
            uris = (await subscriptionService.GetSubscribedUrisAsync(new MessageTypeOne())).ToList();
        }
        catch
        {
            // ignore
        }

        Assert.That(uris.Count, Is.EqualTo(0));
    }

    [Test]
    public void Should_be_able_to_ensure_subscribe()
    {
        Assert.ThrowsAsync<ApplicationException>(async () => await ExerciseSubscriptionServiceAsync(SubscriptionMode.FailWhenMissing, [typeof(MessageTypeOne).FullName!]));
    }

    [Test]
    public async Task Should_be_able_to_find_subscribers_without_an_inbox_async()
    {
        await ExerciseSubscriptionServiceAsync(SubscriptionMode.Standard, [typeof(MessageTypeOne).FullName!]);

        var subscriptionService = await ExerciseSubscriptionServiceAsync(SubscriptionMode.Standard, [], true);

        var uris = (await subscriptionService.GetSubscribedUrisAsync(new MessageTypeOne())).ToList();

        Assert.That(uris.Count, Is.EqualTo(1));
        Assert.That(uris.ElementAt(0), Is.EqualTo(_workTransportUri));
    }

    private async Task<ISubscriptionService> ExerciseSubscriptionServiceAsync(SubscriptionMode subscriptionMode, List<string> messageTypes, bool publishOnly = false)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<SqlServerSubscriptionServiceFixture>()
            .Build();

        var services = new ServiceCollection()
            .AddHopper(options =>
            {
                options.Inbox.WorkTransportUri = publishOnly ? null : _workTransportUri;
                options.Subscription.Mode = subscriptionMode;
                options.Subscription.MessageTypes = messageTypes;
            })
            .UseSqlServerSubscription(options =>
            {
                options.ConnectionString = configuration.GetConnectionString("Hopper") ?? throw new ApplicationException("A 'ConnectionString' with name 'Hopper' is required which points to a Sql Server database where the subscription table will be stored.");
                options.Schema = "subscription_fixture";
            })
            .Services;
        
        var serviceProvider = services.BuildServiceProvider();

        try
        {
            await using var dbContext = await serviceProvider.GetRequiredService<IDbContextFactory<SqlServerSubscriptionDbContext>>().CreateDbContextAsync();

            if (!publishOnly)
            {
                await dbContext.Database.ExecuteSqlRawAsync("DELETE FROM subscription_fixture.SubscriberMessageType");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }

        var subscriptionService = serviceProvider.GetRequiredService<ISubscriptionService>();

        await serviceProvider.GetRequiredService<ISubscriptionMiddleware>().InvokeAsync(new MiddlewareContext<object>(typeof(object), new(), new Mock<IServiceProvider>().Object), _ => Task.CompletedTask);

        return subscriptionService;
    }
}