using Pace.Application.Tracking;
namespace Pace.Infrastructure.Persistence;

internal enum TrackingOperationMode { Read, Write }

/// <summary>One explicitly bound operation, never an ambient or independently owned context.</summary>
internal sealed class TrackingOperationContext
{
    private readonly object sync = new();
    private PaceDbContext? context;
    private Guid owner;
    private Guid activity;
    private TrackingOperationMode mode;
    private TrackOperationIdentity? identity;
    private CanonicalTrackRequest? evidence;

    public IDisposable Bind(PaceDbContext db, Guid athleteId, Guid activityId, TrackingOperationMode operationMode, TrackOperationIdentity? operationIdentity = null)
    {
        lock (sync)
        {
            if (context is not null) throw new InvalidOperationException("A tracking operation is already bound.");
            if (athleteId == Guid.Empty || activityId == Guid.Empty || db.Database.CurrentTransaction is null)
                throw new InvalidOperationException("A tracking operation requires owned transactional access.");
            context = db; owner = athleteId; activity = activityId; mode = operationMode; identity = operationIdentity;
            return new Binding(this);
        }
    }

    public PaceDbContext Require(Guid athleteId, Guid activityId, bool write = false)
    {
        lock (sync)
        {
            if (context is null || owner != athleteId || activity != activityId ||
                (write && mode != TrackingOperationMode.Write) || context.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Tracking transaction scope does not match the operation.");
            return context;
        }
    }

    public (PaceDbContext Db, Guid AthleteId, Guid ActivityId) Current(bool write = false)
    {
        lock (sync) return (Require(owner, activity, write), owner, activity);
    }

    public void RecordEvidence(CanonicalTrackRequest request)
    {
        lock (sync)
        {
            _ = Require(owner, activity, true);
            if (identity is null || identity.Id != request.OperationId ||
                (identity.Kind == TrackOperationKind.Batch) != (request is CanonicalTrackBatch))
                throw new InvalidOperationException("The canonical tracking request does not match the operation.");
            if (evidence is not null) throw new InvalidOperationException("Canonical tracking evidence is already registered.");
            evidence = request switch
            {
                CanonicalTrackBatch batch => new CanonicalTrackBatch(batch.BatchId,
                    Array.AsReadOnly(batch.Points.Select(p => p with { }).ToArray())),
                CanonicalTrackCompletion completion => completion with { },
                _ => throw new InvalidOperationException("Unknown canonical tracking request.")
            };
        }
    }

    public CanonicalTrackRequest? RecoveryEvidence { get { lock (sync) return evidence; } }

    private sealed class Binding(TrackingOperationContext parent) : IDisposable
    {
        private bool disposed;
        public void Dispose()
        {
            lock (parent.sync)
            {
                if (disposed) return;
                disposed = true;
                parent.context = null; parent.owner = Guid.Empty; parent.activity = Guid.Empty;
                parent.evidence = null; parent.identity = null;
            }
        }
    }
}
