using ClaimsModule.Domain.Common.Results;
using MediatR;

namespace ClaimsModule.Application.Messaging;

/// <summary>
/// A request that only reads (CQRS read side). Its handler never uses repositories or the Unit of Work.
/// It returns a <see cref="Result{TValue}"/>, so "not found" is a value, not an exception.
/// </summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
