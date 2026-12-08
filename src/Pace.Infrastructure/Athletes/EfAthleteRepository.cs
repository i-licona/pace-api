using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pace.Application.Athletes;
using Pace.Application.Common;
using Pace.Domain.Athletes;
using Pace.Infrastructure.Persistence;
namespace Pace.Infrastructure.Athletes;

public sealed class EfAthleteRepository(IDbContextFactory<PaceDbContext> factory) : IAthleteRepository
{
    private static bool IsUnavailable(Exception e) => e is NpgsqlException { IsTransient: true }
        or InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } }
        or DbUpdateException { InnerException: NpgsqlException { IsTransient: true } }
        or DbUpdateException { InnerException: InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } } };
    public async Task<Result<Athlete?>> FindByOwnerAsync(Guid owner, CancellationToken ct)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            return Result<Athlete?>.Success(await db.Athletes.AsNoTracking().SingleOrDefaultAsync(x => x.IdentityId == owner, ct));
        }
        catch (Exception e) when (IsUnavailable(e)) { return Result<Athlete?>.Failure(AthleteErrors.Unavailable); }
    }
    public async Task<Result<bool>> IsUsernameTakenAsync(string canonicalUsername, Guid? excludingId, CancellationToken ct)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var username = new Username(canonicalUsername);
            return Result<bool>.Success(await db.Athletes.AsNoTracking().AnyAsync(x => x.Username == username && (!excludingId.HasValue || x.Id != excludingId.Value), ct));
        }
        catch (Exception e) when (IsUnavailable(e)) { return Result<bool>.Failure(AthleteErrors.Unavailable); }
    }
    public async Task<Result<Athlete>> CreateAsync(Athlete athlete, CancellationToken ct)
    {
        try
        {
            try
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                db.Athletes.Add(athlete); await db.SaveChangesAsync(ct);
                return Result<Athlete>.Success(athlete);
            }
            catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_athletes_identity_id" or "ux_athletes_username" } pg)
            {
                // Failed context has been disposed; uniqueness losers observe committed winner in a fresh context.
                await using var clean = await factory.CreateDbContextAsync(ct);
                var ownerExists = await clean.Athletes.AsNoTracking().AnyAsync(x => x.IdentityId == athlete.IdentityId, ct);
                return Result<Athlete>.Failure(ownerExists || pg.ConstraintName == "ux_athletes_identity_id" ? AthleteErrors.AlreadyExists : AthleteErrors.UsernameTaken);
            }
        }
        catch (Exception e) when (IsUnavailable(e)) { return Result<Athlete>.Failure(AthleteErrors.Unavailable); }
    }
    public async Task<Result<Athlete>> SaveChangesAsync(Athlete candidate, Guid originalVersion, bool changed, CancellationToken ct)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            if (!changed)
            {
                await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
                var matches = await db.Athletes.FromSqlInterpolated($"SELECT * FROM athletes.athletes WHERE identity_id = {candidate.IdentityId} AND version = {originalVersion} FOR UPDATE")
                    .AsNoTracking().ToListAsync(ct);
                if (matches.Count == 0) return Result<Athlete>.Failure(AthleteErrors.ConcurrencyConflict);
                await transaction.CommitAsync(ct);
                return Result<Athlete>.Success(matches[0]);
            }
            var entry = db.Attach(candidate);
            entry.Property(x => x.Version).OriginalValue = originalVersion;
            foreach (var property in new[] { nameof(Athlete.Username), nameof(Athlete.DisplayName), nameof(Athlete.HeightCm), nameof(Athlete.WeightKg), nameof(Athlete.PreferredDistanceUnit), nameof(Athlete.UpdatedAtUtc), nameof(Athlete.Version) })
                entry.Property(property).IsModified = true;
            await db.SaveChangesAsync(ct);
            return Result<Athlete>.Success(candidate);
        }
        catch (DbUpdateConcurrencyException) { return Result<Athlete>.Failure(AthleteErrors.ConcurrencyConflict); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505", ConstraintName: "ux_athletes_username" })
        { return Result<Athlete>.Failure(AthleteErrors.UsernameTaken); }
        catch (Exception e) when (IsUnavailable(e)) { return Result<Athlete>.Failure(AthleteErrors.Unavailable); }
    }

}
