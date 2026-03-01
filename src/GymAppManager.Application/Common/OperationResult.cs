namespace GymAppManager.Application.Common;

public class OperationResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }

    public static OperationResult Success() => new() { Succeeded = true };
    public static OperationResult Failure(string error) => new() { Succeeded = false, Error = error };
}

public sealed class OperationResult<T> : OperationResult
{
    public T? Data { get; init; }

    public static OperationResult<T> Success(T data) => new() { Succeeded = true, Data = data };
    public static new OperationResult<T> Failure(string error) => new() { Succeeded = false, Error = error };
}
