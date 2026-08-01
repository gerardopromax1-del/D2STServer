using D2ST.Core.GameCoordinator;
using Microsoft.Extensions.Logging;

namespace D2ST.GameCoordinator;

/// <summary>
/// Dispatches an inbound GC message to its registered handler. Unhandled message
/// types are logged (this is the signal used to discover what a new/old build
/// expects) and produce no response.
/// </summary>
public sealed class GcRouter
{
    private readonly IReadOnlyDictionary<uint, IGcMessageHandler> _handlers;
    private readonly ILogger<GcRouter> _logger;

    public GcRouter(IEnumerable<IGcMessageHandler> handlers, ILogger<GcRouter> logger)
    {
        _handlers = handlers.ToDictionary(handler => handler.MessageType);
        _logger = logger;
    }

    public bool CanHandle(uint messageType) => _handlers.ContainsKey(messageType);

    public IReadOnlyList<GcMessage> Dispatch(GcContext context, GcMessage request)
    {
        if (_handlers.TryGetValue(request.MessageType, out var handler))
        {
            return handler.Handle(context, request);
        }

        _logger.LogWarning(
            "Unhandled GC message {MessageType} from account {AccountId} (build {ClientVersion})",
            request.MessageType,
            context.AccountId,
            context.ClientVersion);
        return Array.Empty<GcMessage>();
    }
}
