using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi;

namespace Portal.Host.OpenApi;

// The contract is a file in the repository. The running service does not serve it.
internal static class OpenApiSetup
{
    public const string Version = "v1";

    public static IServiceCollection AddPortalOpenApi(this IServiceCollection services) =>
        services.AddOpenApi(Version, options =>
            options
                .AddDocumentTransformer(
                    (document, _, _) =>
                    {
                        document.Info = new() { Title = "LCRB Portal API", Version = Version };
                        // The address depends on the environment.
                        document.Servers?.Clear();
                        return Task.CompletedTask;
                    }
                )
                .AddSchemaTransformer(AddCorrelationId)
                .AddOperationTransformer(AddPermissionAndErrors)
        );

    private static Task AddCorrelationId(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.JsonTypeInfo.Type.IsAssignableTo(typeof(ProblemDetails)))
        {
            schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
            schema.Properties["correlationId"] = new OpenApiSchema { Type = JsonSchemaType.String };
        }

        return Task.CompletedTask;
    }

    private static async Task AddPermissionAndErrors(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var isAnonymous = metadata.OfType<IAllowAnonymous>().Any();
        var permission = isAnonymous
            ? "anonymous"
            : string.Join(", ", metadata.OfType<IAuthorizeData>().Select(rule => rule.Policy));
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions["x-permission"] = new JsonNodeExtension(JsonValue.Create(permission));

        var document = context.Document!;
        document.AddComponent(
            nameof(ProblemDetails),
            await context.GetOrCreateSchemaAsync(typeof(ProblemDetails), null, cancellationToken)
        );
        int[] errors = isAnonymous ? [500] : [401, 403, 500];
        operation.Responses ??= [];
        foreach (var status in errors)
        {
            operation.Responses.TryAdd(
                status.ToString(),
                new OpenApiResponse
                {
                    Description = ReasonPhrases.GetReasonPhrase(status),
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/problem+json"] = new()
                        {
                            Schema = new OpenApiSchemaReference(nameof(ProblemDetails), document),
                        },
                    },
                }
            );
        }
    }
}
