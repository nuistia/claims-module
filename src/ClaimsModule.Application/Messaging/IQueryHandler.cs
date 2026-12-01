using ClaimsModule.Domain.Common.Results;
using MediatR;

namespace ClaimsModule.Application.Messaging;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
