using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Domain.Rules;

public static class ParcelStatusRules
{
    private static readonly Dictionary<ParcelStatus, HashSet<ParcelStatus>> AllowedTransitions = new()
    {
        [ParcelStatus.LabelCreated]   = new() { ParcelStatus.PickedUp, ParcelStatus.Exception },
        [ParcelStatus.PickedUp]       = new() { ParcelStatus.InTransit, ParcelStatus.Exception },
        [ParcelStatus.InTransit]      = new() { ParcelStatus.OutForDelivery, ParcelStatus.Exception },
        [ParcelStatus.OutForDelivery] = new() { ParcelStatus.Exception },
        [ParcelStatus.Exception]      = new() { ParcelStatus.Returned },
        [ParcelStatus.Delivered]      = new(),
        [ParcelStatus.Returned]       = new(),
    };

    public static readonly HashSet<ParcelStatus> TerminalStates = new()
    {
        ParcelStatus.Delivered,
        ParcelStatus.Returned
    };

    public static bool IsTerminal(ParcelStatus status) => TerminalStates.Contains(status);

    public static bool CanTransition(ParcelStatus from, ParcelStatus to) =>
        AllowedTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to);

    public static IReadOnlySet<ParcelStatus> GetAllowedTransitions(ParcelStatus from) =>
        AllowedTransitions.TryGetValue(from, out var allowed)
            ? allowed
            : new HashSet<ParcelStatus>();
}