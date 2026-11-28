using System.Diagnostics.CodeAnalysis;

namespace StrataCore.Domain.Common;

/// <summary>
/// The outcome of an operation that can fail with one or more business <see cref="Error"/>s.
/// Business failures are values, not exceptions: exceptions are kept for programming and infrastructure errors.
/// </summary>
public class Result
{
    private static readonly Result s_success = new([]);

    protected Result(IReadOnlyList<Error> errors)
    {
        Errors = errors;
    }

    public IReadOnlyList<Error> Errors { get; }

    public bool Succeeded => Errors.Count == 0;

    public bool Failed => !Succeeded;

    /// <summary>
    /// Gets the first error, which decides the category of the failure.
    /// </summary>
    public Error FirstError => Failed
        ? Errors[0]
        : throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => s_success;

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return new Result([error]);
    }

    public static Result Failure(IEnumerable<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var list = errors.ToList();

        if (list.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }

        return new Result(list);
    }

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static implicit operator Result(Error error) => Failure(error);
}

/// <summary>
/// The outcome of an operation returning a <typeparamref name="T"/> when it succeeds.
/// </summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value)
        : base([])
    {
        _value = value;
    }

    private Result(IReadOnlyList<Error> errors)
        : base(errors)
    {
    }

    /// <summary>
    /// Gets the value of a successful result.
    /// </summary>
    /// <exception cref="InvalidOperationException">The result failed.</exception>
    public T Value => Succeeded
        ? _value!
        : throw new InvalidOperationException($"Cannot read the value of a failed result: {FirstError}.");

    public static Result<T> Success(T value) => new(value);

    public static new Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return new Result<T>([error]);
    }

    public static new Result<T> Failure(IEnumerable<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        var list = errors.ToList();

        if (list.Count == 0)
        {
            throw new ArgumentException("A failure needs at least one error.", nameof(errors));
        }

        return new Result<T>(list);
    }

    /// <summary>
    /// Converts the errors of a failed result to a result of another type.
    /// </summary>
    public static Result<T> From(Result failed)
    {
        ArgumentNullException.ThrowIfNull(failed);

        if (failed.Succeeded)
        {
            throw new ArgumentException("Only a failed result can be converted.", nameof(failed));
        }

        return new Result<T>(failed.Errors);
    }

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = _value;

        return Succeeded;
    }

    public static implicit operator Result<T>(T value) => Success(value);

    public static implicit operator Result<T>(Error error) => Failure(error);
}
