using System.Linq.Expressions;
using SOS.DAL.Entities;

namespace SOS.DAL.Repositories.Models;

public static class RescueCoordinationRules
{
    public static Expression<Func<RescueRequest, bool>> Busy(DateTime now) => rescue =>
        (rescue.Status == "pending" || rescue.Status == "accepted" || rescue.Status == "en_route"
            || rescue.Status == "arrived" || rescue.Status == "reserved")
        && (rescue.SosRequest.Status == "pending" || rescue.SosRequest.Status == "active"
            || rescue.SosRequest.Status == "pending_confirmation")
        && (rescue.Status != "pending" || ((rescue.SosRequest.Status == "pending" || rescue.SosRequest.Status == "active")
            && (rescue.AdditionalRescueRequestId == null || (rescue.AdditionalRescueRequest!.Status == "active"
                && rescue.AdditionalRescueRequest.ExpiresAt > now
                && rescue.AdditionalRescueRequest.AcceptedSupporterCount < rescue.AdditionalRescueRequest.RequestedSupporterCount))));
}
