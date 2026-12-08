namespace Pace.Domain.Identity;

public sealed class ExternalIdentity
{
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Issuer { get; private set; } = "";
    public string Subject { get; private set; } = "";
    public DateTimeOffset LinkedAtUtc { get; private set; }
    private ExternalIdentity() { }
    public static ExternalIdentity Link(Guid userId, string issuer, string subject)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(issuer) || issuer.Length > 512 || string.IsNullOrWhiteSpace(subject) || subject.Length > 255)
            throw new ArgumentException("Invalid external identity.");
        return new() { Id = Guid.NewGuid(), UserId = userId, Issuer = issuer, Subject = subject, LinkedAtUtc = DateTimeOffset.UtcNow };
    }
}
