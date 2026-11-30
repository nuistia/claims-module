using ClaimsModule.Domain.Common.Results;
using MediatR;

namespace ClaimsModule.Application.Messaging;

/// <summary>
/// A request that changes state (CQRS write side). Handled by an <see cref="ICommandHandler{TCommand}"/>,
/// which loads aggregates through repositories and saves through the Unit of Work.
/// </summary>
public interface ICommand : IRequest<Result>;

/// <summary>A command that returns a value on success, for example the new claim's id and number.</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;
