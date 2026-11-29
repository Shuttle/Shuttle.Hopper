using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shuttle.Pipelines;

namespace Shuttle.Hopper.SqlServer.Queue;

public class OutboxHostedService<TDbContext>(IOptions<PipelineOptions> pipelineOptions) : IHostedService where TDbContext : DbContext
{
    private readonly Type _dispatchTransportMessagePipelineType = typeof(DispatchTransportMessagePipeline);
    private readonly Type _outboxGetTransactionType = typeof(OutboxGetTransaction);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        pipelineOptions.Value.PipelineStarting += PipelineStarting;

        return Task.CompletedTask;
    }

    private Task PipelineStarting(PipelineEventArgs eventArgs, CancellationToken cancellationToken)
    {
        if (eventArgs.Pipeline.GetType() != _dispatchTransportMessagePipelineType)
        {
            return Task.CompletedTask;
        }

        var stage = eventArgs.Pipeline.GetStage("Send");

        // `PipelineStarting` is raised on every execution of a (reused) pipeline instance, so only register once.
        if (stage.Events.Contains(_outboxGetTransactionType))
        {
            return Task.CompletedTask;
        }

        stage.BeforeEvent<DispatchTransportMessage>().Add<OutboxGetTransaction>();
        eventArgs.Pipeline.AddObserver<OutboxObserver<TDbContext>>();

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        pipelineOptions.Value.PipelineStarting -= PipelineStarting;

        return Task.CompletedTask;
    }
}