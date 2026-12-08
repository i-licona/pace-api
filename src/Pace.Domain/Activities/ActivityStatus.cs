namespace Pace.Domain.Activities;
public enum ActivityStatus { InProgress, Paused, Processing, Completed, Discarded }
public enum ActivityOperationType { Start, Pause, Resume, Finish, Discard }
