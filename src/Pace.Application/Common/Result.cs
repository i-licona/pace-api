namespace Pace.Application.Common;

public sealed class Result<T>
{
    private readonly T? value;
    public bool IsSuccess => Error is null;
    public ApplicationError? Error { get; }
    public T Value => IsSuccess ? value! : throw new InvalidOperationException("Result contains an error.");
    private Result(T value) { this.value = value; }
    private Result(ApplicationError error) { Error = error; }
    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(ApplicationError error) => new(error);
}
