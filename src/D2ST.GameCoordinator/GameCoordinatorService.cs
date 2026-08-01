using System.Collections.Concurrent;
using D2ST.Core.GameCoordinator;

namespace D2ST.GameCoordinator;

/// <summary>
/// Coordinates the request/response exchange with a client. A client posts a GC
/// message (exchange); the router produces the immediate responses, which are
/// returned inline and also buffered per account so a subsequent poll can drain
/// anything the server pushed out of band.
/// </summary>
public sealed class GameCoordinatorService
{
    private readonly GcRouter _router;
    private readonly ConcurrentDictionary<uint, ConcurrentQueue<GcMessage>> _pending = new();

    public GameCoordinatorService(GcRouter router)
    {
        _router = router;
    }

    public IReadOnlyList<GcMessage> Exchange(GcContext context, GcMessage request)
    {
        return _router.Dispatch(context, request);
    }

    /// <summary>Whether a handler is registered for a message type.</summary>
    public bool CanHandle(uint messageType) => _router.CanHandle(messageType);

    /// <summary>Queues a message to be delivered to an account on its next poll.</summary>
    public void Enqueue(uint accountId, GcMessage message)
    {
        var queue = _pending.GetOrAdd(accountId, static _ => new ConcurrentQueue<GcMessage>());
        queue.Enqueue(message);
    }

    public IReadOnlyList<GcMessage> Poll(uint accountId)
    {
        if (!_pending.TryGetValue(accountId, out var queue))
        {
            return Array.Empty<GcMessage>();
        }

        var drained = new List<GcMessage>();
        while (queue.TryDequeue(out var message))
        {
            drained.Add(message);
        }

        return drained;
    }
}
