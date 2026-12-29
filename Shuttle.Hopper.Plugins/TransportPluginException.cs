namespace Shuttle.Hopper.Plugins;

public class TransportPluginException(string message, Exception? innerException = null) : Exception(message, innerException);
