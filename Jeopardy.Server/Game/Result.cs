namespace Jeopardy.Server.Game;

/// <summary>Result-or-error wrapper type (C# only has non-discriminated unions).</summary>
public readonly struct Result<TValue, TError>
{
    private readonly TValue value;
    private readonly TError error;

    private Result(TValue value, TError error, bool isSuccess)
    {
        this.value = value;
        this.error = error;
        IsSuccess = isSuccess;
    }

    public bool IsSuccess { get; }

    public static implicit operator Result<TValue, TError>(TValue value) => new(value, default!, true);

    public static implicit operator Result<TValue, TError>(TError error) => new(default!, error, false);

    public bool TryGetValue(out TValue value, out TError error)
    {
        value = this.value;
        error = this.error;
        return IsSuccess;
    }
}
