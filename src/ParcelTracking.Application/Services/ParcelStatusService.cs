using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Results;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Rules;
using ParcelTracking.Application.Abstractions;

namespace ParcelTracking.Application.Services;

public class ParcelStatusService : IParcelStatusService
{
    private readonly IParcelTrackingDbContext _context;

    public ParcelStatusService(IParcelTrackingDbContext context)
    {
        _context = context;
    }

    public async Task<StatusTransitionResult> TransitionStatusAsync(int parcelId, ParcelStatus newStatus)
    {
        var parcel = await _context.Parcels.FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
            return StatusTransitionResult.NotFound(parcelId);

        if (ParcelStatusRules.IsTerminal(parcel.Status))
            return StatusTransitionResult.TerminalState(parcel.Status);

        if (!ParcelStatusRules.CanTransition(parcel.Status, newStatus))
        {
            return StatusTransitionResult.InvalidTransition(
                parcel.Status,
                newStatus,
                ParcelStatusRules.GetAllowedTransitions(parcel.Status));
        }

        parcel.Status = newStatus;

        await _context.SaveChangesAsync();
        return StatusTransitionResult.Success(parcel);
    }
}