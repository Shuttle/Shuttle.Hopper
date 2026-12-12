using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Hopper.Testing;

namespace Shuttle.Hopper.OpenTelemetry.Tests;

[TestFixture]
[NonParallelizable]
public class TracingFixture
{
    private const string FixtureActivitySourceName = "Shuttle.Hopper.OpenTelemetry.Tests";

    private static readonly ActivitySource FixtureActivitySource = new(FixtureActivitySourceName);

    private readonly ConcurrentBag<Activity> _activities = [];
    private readonly HashSet<string> _unsampled = [];
    private ActivityListener? _listener;
    private ServiceProvider? _serviceProvider;

    [SetUp]
    public void SetUp()
    {
        _activities.Clear();
        _unsampled.Clear();

        _listener = new()
        {
            ShouldListenTo = source => source.Name == HopperTelemetry.ActivitySourceName || source.Name == FixtureActivitySourceName,
            Sample = (ref options) => _unsampled.Contains(options.Name) ? ActivitySamplingResult.None : ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => _activities.Add(activity)
        };

        ActivitySource.AddActivityListener(_listener);
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        if (_serviceProvider != null)
        {
            await _serviceProvider.StopHostedServicesAsync();
            await _serviceProvider.DisposeAsync();

            _serviceProvider = null;
        }

        _listener?.Dispose();
    }

    [Test]
    public async Task Should_parent_each_hop_to_the_span_of_the_composite_middleware_that_created_the_message_async()
    {
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var serviceProvider = await CreateServiceProviderAsync("tracing-hops", builder => builder
            .AddMessageHandler(async (IHandlerContext<FirstMessage> context) =>
            {
                await context.SendAsync(new SecondMessage(), messageBuilder => messageBuilder.ToSelf());
            })
            .AddMessageHandler((IHandlerContext<SecondMessage> _) =>
            {
                completed.TrySetResult();

                return Task.CompletedTask;
            }));

        var bus = serviceProvider.GetRequiredService<IBus>();

        ActivityTraceId traceId;

        using (var root = FixtureActivitySource.StartActivity("root"))
        {
            Assert.That(root, Is.Not.Null);

            traceId = root!.TraceId;

            await bus.SendAsync(new FirstMessage(), builder => builder.ToSelf());
        }

        await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // the second message's activity ends once its handler has returned
        var activities = await WaitForAsync(traceId, activity => activity.OperationName == typeof(SecondMessage).FullName);

        var rootActivity = Single(activities, "root");

        var firstCreate = Single(activities, nameof(TransportMessageMiddleware), rootActivity);
        var firstDispatch = Single(activities, nameof(DispatchTransportMessageMiddleware), firstCreate);
        var firstHandle = Single(activities, typeof(FirstMessage).FullName!, firstCreate);

        var secondCreate = Single(activities, nameof(TransportMessageMiddleware), firstHandle);
        var secondDispatch = Single(activities, nameof(DispatchTransportMessageMiddleware), secondCreate);
        var secondHandle = Single(activities, typeof(SecondMessage).FullName!, secondCreate);

        Assert.Multiple(() =>
        {
            Assert.That(firstCreate.Kind, Is.EqualTo(ActivityKind.Producer));
            Assert.That(firstDispatch.Kind, Is.EqualTo(ActivityKind.Producer));
            Assert.That(firstHandle.Kind, Is.EqualTo(ActivityKind.Consumer));
            Assert.That(secondHandle.Kind, Is.EqualTo(ActivityKind.Consumer));

            Assert.That(firstCreate.GetTagItem("hopper.message.type"), Is.EqualTo(typeof(FirstMessage).FullName));
            Assert.That(firstDispatch.GetTagItem("hopper.message.id"), Is.EqualTo(firstCreate.GetTagItem("hopper.message.id")));
            Assert.That(secondDispatch.GetTagItem("hopper.message.recipient"), Is.Not.Null);
        });
    }

    [Test]
    public async Task Should_make_the_inbox_span_current_for_the_rest_of_the_chain_async()
    {
        // without a `TransportMessageMiddleware` activity there is no trace context to write to the message headers, so
        // the message activity is parented to whatever is ambient: the inbox activity, but only when it is current
        _unsampled.Add(nameof(TransportMessageMiddleware));

        var completed = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var serviceProvider = await CreateServiceProviderAsync("tracing-current", builder => builder
            .AddMessageHandler((IHandlerContext<FirstMessage> _) =>
            {
                completed.TrySetResult(Activity.Current?.Parent?.OperationName);

                return Task.CompletedTask;
            }));

        await serviceProvider.GetRequiredService<IBus>().SendAsync(new FirstMessage(), builder => builder.ToSelf());

        Assert.That(await completed.Task.WaitAsync(TimeSpan.FromSeconds(10)), Is.EqualTo(nameof(InboxMessageMiddleware)));
    }

    [Test]
    public async Task Should_record_a_handler_failure_against_the_message_and_inbox_spans_async()
    {
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var serviceProvider = await CreateServiceProviderAsync("tracing-failure", builder => builder
            .AddMessageHandler(async (IHandlerContext<FailingMessage> _) =>
            {
                await Task.Yield();

                failed.TrySetResult();

                throw new InvalidOperationException("handler failure");
            }));

        ActivityTraceId traceId;

        using (var root = FixtureActivitySource.StartActivity("root"))
        {
            traceId = root!.TraceId;

            await serviceProvider.GetRequiredService<IBus>().SendAsync(new FailingMessage(), builder => builder.ToSelf());
        }

        await failed.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var activities = await WaitForAsync(traceId, activity => activity.OperationName == typeof(FailingMessage).FullName);
        var handle = activities.Single(activity => activity.OperationName == typeof(FailingMessage).FullName);

        Assert.That(handle.Status, Is.EqualTo(ActivityStatusCode.Error));

        // the inbox activity belongs to its own trace; the failure is handled by the receive failure middleware
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline && !_activities.Any(activity => activity.OperationName == nameof(InboxMessageMiddleware) && activity.Status == ActivityStatusCode.Error))
        {
            await Task.Delay(25);
        }

        var inbox = _activities.FirstOrDefault(activity => activity.OperationName == nameof(InboxMessageMiddleware) && activity.Status == ActivityStatusCode.Error);

        Assert.That(inbox, Is.Not.Null);
        Assert.That(inbox!.Events.Any(item => item.Name == "exception"), Is.True);
    }

    private static Activity Single(IReadOnlyCollection<Activity> activities, string operationName, Activity? parent = null)
    {
        var matches = activities.Where(activity => activity.OperationName == operationName && (parent == null || activity.ParentSpanId == parent.SpanId)).ToList();

        Assert.That(matches, Has.Count.EqualTo(1), $"Expected a single '{operationName}' activity{(parent == null ? string.Empty : $" with parent '{parent.OperationName}'")}; found: {string.Join(", ", activities.Select(activity => $"{activity.OperationName} ({activity.SpanId} <- {activity.ParentSpanId})"))}");

        return matches[0];
    }

    private async Task<IReadOnlyCollection<Activity>> WaitForAsync(ActivityTraceId traceId, Func<Activity, bool> predicate)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline && !_activities.Any(activity => activity.TraceId == traceId && predicate(activity)))
        {
            await Task.Delay(25);
        }

        return _activities.Where(activity => activity.TraceId == traceId).ToList();
    }

    private async Task<ServiceProvider> CreateServiceProviderAsync(string queueName, Action<HopperBuilder> configure)
    {
        var services = new ServiceCollection();

        services
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddTransientQueues();

        var hopperBuilder = services
            .AddHopper(options =>
            {
                options.Inbox = new()
                {
                    WorkTransportUri = new($"transient-queue://./{queueName}-work"),
                    ErrorTransportUri = new($"transient-queue://./{queueName}-error"),
                    IdleDurations = [TimeSpan.FromMilliseconds(25)],
                    MaximumFailureCount = 0
                };
            })
            .AddOpenTelemetry();

        configure(hopperBuilder);

        _serviceProvider = services.BuildServiceProvider();

        await _serviceProvider.StartHostedServicesAsync();

        return _serviceProvider;
    }
}
