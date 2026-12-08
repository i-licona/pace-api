using FluentValidation;
namespace Pace.Application.Tracking.CompleteTrackUpload;

public sealed class CompleteTrackUploadValidator : AbstractValidator<CompleteTrackUploadCommand>
{
    public CompleteTrackUploadValidator()
    {
        RuleFor(x => x.CompletionOperationId).Must(x => x.HasValue && x != Guid.Empty)
            .WithMessage("Provide a nonempty completion operation UUID.").WithErrorCode("required_completion_operation_id").OverridePropertyName("completionOperationId");
        RuleFor(x => x.ExpectedPointCount).Must(x => x is >= 0)
            .WithMessage("Provide a nonnegative expected point count.").WithErrorCode("invalid_expected_count").OverridePropertyName("expectedPointCount");
        RuleFor(x => x.LastSequenceNumber).Must(x => x is >= 0)
            .WithMessage("Provide a nonnegative last sequence.").WithErrorCode("invalid_last_sequence").OverridePropertyName("lastSequenceNumber");
        RuleFor(x => x).Must(x => x.ExpectedPointCount.HasValue && x.LastSequenceNumber.HasValue && x.ExpectedPointCount == x.LastSequenceNumber)
            .WithMessage("Expected count must equal the last sequence.").WithErrorCode("manifest_count_mismatch").OverridePropertyName("expectedPointCount");
    }
}
