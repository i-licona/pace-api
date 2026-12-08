using Pace.Application.Athletes;
using Pace.Application.Common;
namespace Pace.Application.Tracking;
public interface ITrackCursorCodec
{
    string Encode(CurrentAthleteIdentity owner, Guid activityId, long lastSequence);
    Result<long> Decode(string cursor, CurrentAthleteIdentity owner, Guid activityId);
}
