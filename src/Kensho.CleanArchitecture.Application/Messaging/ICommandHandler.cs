namespace Kensho.CleanArchitecture.Application.Messaging;

/// <summary>
/// Handles a command and returns a result.
/// </summary>
/// <typeparam name="TCommand">The type of the command.</typeparam>
/// <typeparam name="TResult">The type of the result.</typeparam>
public interface ICommandHandler<in TCommand, TResult>
{
    /// <summary>
    /// Handles the specified command asynchronously.
    /// </summary>
    /// <param name="command">The command to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes with the command result.</returns>
    Task<TResult> Handle(TCommand command, CancellationToken cancellationToken);
}
