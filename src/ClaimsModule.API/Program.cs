using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using ClaimsModule.API.Auth;
using ClaimsModule.API.Correlation;
using ClaimsModule.API.Errors;
using ClaimsModule.API.Idempotency;
using ClaimsModule.Application;
using ClaimsModule.Infrastructure;
using ClaimsModule.Infrastructure.Storage;
using ClaimsModule.Persistence;
using Hangfire;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddSimpleConsole(options => options.IncludeScopes = true);

// The composition root (ARCHITECTURE.md, section 1): each layer registers its own services.
builder.Services
    .AddApplication(builder.Configuration["AutoMapper:LicenseKey"])
    .AddInfrastructure(builder.Configuration)
    .AddPersistence(builder.Configuration);

builder.Services.AddClaimsAuthentication();

builder.Services.AddControllers(options =>
        // Write requests with an Idempotency-Key header are safe to repeat (decisions.md B26).
        options.Filters.Add<IdempotencyFilter>())
    // Enums travel as names ("Open", "Claimant"), so the API and the Angular client read the same values.
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context =>
            new BadRequestObjectResult(ApiProblems.FromModelState(context.ModelState, context.HttpContext))
            {
                ContentTypes = { "application/problem+json" },
            });

// Error bodies for responses that have none, such as 401 and 403 from the auth middleware.
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = ApiProblems.TraceId(context.HttpContext));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "ClaimsModule API", Version = "v1" });
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, "ClaimsModule.API.xml"));
    options.OperationFilter<IdempotencyKeyOperationFilter>();

    var bearer = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Get a token from POST /api/auth/token (handler, supervisor or manager), then paste it here.",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    options.AddSecurityDefinition("Bearer", bearer);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = [] });
});

var app = builder.Build();

// Correlation first, so every log line below, including unhandled exceptions, carries the id.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

// Swagger stays on in every environment: reviewers use it against the deployed API (decisions.md A19).
app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Download links of the local storage provider (development and tests only; decisions.md B25).
app.MapLocalFileDownloads();

// The Hangfire dashboard, Managers only (decisions.md B23); the endpoint policy replaces Hangfire's local-only check.
app.MapHangfireDashboard(HangfireDashboard.Path, new DashboardOptions
{
    Authorization = [],
    AsyncAuthorization = [],
    DashboardTitle = HangfireDashboard.Title,
    AppPath = null,
}).RequireAuthorization(AuthorizationPolicies.CanViewBackgroundJobs);

await app.RunAsync();

/// <summary>Public so the integration tests can start the API through <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
[SuppressMessage("Maintainability", "CA1515:Consider making public types internal", Justification = "WebApplicationFactory<Program> needs a public entry point type.")]
public partial class Program;
