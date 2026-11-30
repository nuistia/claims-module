using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace ClaimsModule.API.Idempotency;

/// <summary>Shows the optional <c>Idempotency-Key</c> header on every write endpoint in Swagger (decisions.md B26).</summary>
internal sealed class IdempotencyKeyOperationFilter : IOperationFilter
{
    private static readonly HashSet<string> WriteMethods =
        new([HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete], StringComparer.OrdinalIgnoreCase);

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        bool skipped = context.ApiDescription.ActionDescriptor.FilterDescriptors
            .Any(f => f.Filter is SkipIdempotencyAttribute);
        if (!WriteMethods.Contains(context.ApiDescription.HttpMethod ?? string.Empty) || skipped)
        {
            return;
        }

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = IdempotencyKey.HeaderName,
            In = ParameterLocation.Header,
            Required = false,
            Description = $"Optional. A new key (for example a UUID) per action; a repeat with the same key returns the first response. 1 to {IdempotencyKey.MaxLength} printable ASCII characters.",
            Schema = new OpenApiSchema { Type = "string", MaxLength = IdempotencyKey.MaxLength },
        });
    }
}
