using FluentValidation;
using FluentValidation.Results;

namespace Pace.Application.Tracking.UploadTrackBatch;

public sealed class UploadTrackBatchValidator : AbstractValidator<UploadTrackBatchCommand>
{
    public UploadTrackBatchValidator()
    {
        RuleFor(x => x).Custom((request, context) =>
        {
            void Fail(string field, string code, string message) =>
                context.AddFailure(new ValidationFailure(field, message) { ErrorCode = code });
            var count = request.DeclaredPointCount ?? request.Points?.Count ?? 0;
            if (count > 100)
            {
                Fail("points", "track_batch_too_large", "A batch cannot exceed one hundred points.");
                return;
            }
            if (request.BatchId is null || request.BatchId == Guid.Empty)
                Fail("batchId", "invalid_track_batch", "Provide a nonempty batch UUID.");
            if (request.Points is null || request.Points.Count == 0)
            {
                Fail("points", "invalid_track_batch", "Provide at least one observation.");
                return;
            }
            var sequences = new HashSet<long>();
            for (var i = 0; i < request.Points.Count; i++)
            {
                var point = request.Points[i];
                if (point is null) { Fail($"points[{i}]", "invalid_track_batch", "Provide an observation object."); continue; }
                var prefix = $"points[{i}].";
                if (point.Latitude is not { } lat || !double.IsFinite(lat) || lat is < -90 or > 90)
                    Fail(prefix + "latitude", "invalid_gps_coordinates", "Provide a finite latitude between minus ninety and ninety.");
                if (point.Longitude is not { } lon || !double.IsFinite(lon) || lon is < -180 or > 180)
                    Fail(prefix + "longitude", "invalid_gps_coordinates", "Provide a finite longitude between minus one hundred eighty and one hundred eighty.");
                if (point.RecordedAtUtc is not { } at || at.UtcTicks % 10 != 0)
                    Fail(prefix + "recordedAtUtc", "invalid_gps_timestamp", "Provide an explicit offset timestamp representable in microseconds.");
                if (point.SequenceNumber is not > 0 || !sequences.Add(point.SequenceNumber.Value))
                    Fail(prefix + "sequenceNumber", "invalid_track_batch", "Provide a unique positive acquisition sequence.");
                if (!Finite(point.AltitudeMeters)) Fail(prefix + "altitudeMeters", "invalid_track_batch", "Altitude must be finite when supplied.");
                if (!Finite(point.AccuracyMeters) || point.AccuracyMeters < 0)
                    Fail(prefix + "accuracyMeters", "invalid_track_batch", "Accuracy must be finite and nonnegative when supplied.");
                if (!Finite(point.SpeedMetersPerSecond) || point.SpeedMetersPerSecond < 0)
                    Fail(prefix + "speedMetersPerSecond", "invalid_track_batch", "Speed must be finite and nonnegative when supplied.");
                if (!Finite(point.HeadingDegrees) || point.HeadingDegrees < 0 || point.HeadingDegrees >= 360)
                    Fail(prefix + "headingDegrees", "invalid_track_batch", "Heading must be finite from zero inclusive to three hundred sixty exclusive.");
            }
        });
    }
    private static bool Finite(double? value) => value is null || double.IsFinite(value.Value);
}
