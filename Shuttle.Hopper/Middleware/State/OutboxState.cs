using Shuttle.Contract;

namespace Shuttle.Hopper;

public class OutboxState(IOutboxConfiguration outboxConfiguration, ProcessorOptions outboxOptions)
    : MessageFailureState(Guard.AgainstNull(Guard.AgainstNull(outboxConfiguration).WorkTransport), outboxConfiguration.ErrorTransport, outboxOptions);
