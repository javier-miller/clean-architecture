namespace Kensho.CleanArchitecture.Application.Messaging;

/// <summary>
/// Handles a query and returns a result.
/// </summary>
/// <typeparam name="TQuery">The type of the query.</typeparam>
/// <typeparam name="TResult">The type of the result.</typeparam>
public interface IQueryHandler<in TQuery, TResult>
{
    /// <summary>
    /// Handles the specified query asynchronously.
    /// </summary>
    /// <param name="query">The query to handle.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes with the query result.</returns>
    Task<TResult> Handle(TQuery query, CancellationToken cancellationToken);
}
