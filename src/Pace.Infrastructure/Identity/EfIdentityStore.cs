using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Common;
using Pace.Application.Identity;
using Pace.Domain.Identity;
using Pace.Infrastructure.Persistence;
namespace Pace.Infrastructure.Identity;

public sealed class EfIdentityStore(IDbContextFactory<PaceDbContext> factory) : IIdentityStore
{
    private static bool IsUnavailable(Exception exception) => exception is NpgsqlException { IsTransient: true }
        or InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } }
        or DbUpdateException { InnerException: NpgsqlException { IsTransient: true } };

    private static Result<IdentityDto> Unavailable() => Result<IdentityDto>.Failure(new(ErrorKind.Unavailable, "service_unavailable"));
    private static async Task<Result<IdentityDto>?> Lookup(PaceDbContext db, string issuer, string subject, CancellationToken ct)
    {
        var user = await (from identity in db.ExternalIdentities.AsNoTracking()
                          join u in db.Users.AsNoTracking() on identity.UserId equals u.Id
                          where identity.Issuer == issuer && identity.Subject == subject
                          select u).SingleOrDefaultAsync(ct);
        return user is null ? null : !user.IsActive
            ? Result<IdentityDto>.Failure(new(ErrorKind.Forbidden, "identity_disabled"))
            : Result<IdentityDto>.Success(new(user.Id, user.DisplayName, user.CreatedAtUtc));
    }
    public async Task<Result<IdentityDto>> FindAsync(string issuer, string subject, CancellationToken cancellationToken)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            return await Lookup(db, issuer, subject, cancellationToken) ?? Result<IdentityDto>.Failure(new(ErrorKind.Conflict, "identity_registration_required"));
        }
        catch (Exception e) when (IsUnavailable(e)) { return Unavailable(); }
    }
    public async Task<Result<IdentityDto>> RegisterOrGetAsync(string issuer, string subject, string displayName, CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                await using var db = await factory.CreateDbContextAsync(cancellationToken);
                var existing = await Lookup(db, issuer, subject, cancellationToken);
                if (existing is not null) return existing;
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
                var user = User.Create(displayName);
                db.Users.Add(user); db.ExternalIdentities.Add(ExternalIdentity.Link(user.Id, issuer, subject));
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Result<IdentityDto>.Success(new(user.Id, user.DisplayName, user.CreatedAtUtc));
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_external_identities_issuer_subject" })
            {
                // Disposing the failed operation context rolls back both inserts before recovery.
                await using var clean = await factory.CreateDbContextAsync(cancellationToken);
                return await Lookup(clean, issuer, subject, cancellationToken) ?? Unavailable();
            }
        }
        catch (Exception e) when (IsUnavailable(e)) { return Unavailable(); }
    }
}
