namespace WineApi.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", () => Results.Ok(new HealthResponse("ok")))
            .WithTags("System")
            .WithName("getHealth");

        endpoints.MapGet("/openapi.yaml", (IWebHostEnvironment environment) =>
            {
                var path = ResolveOpenApiSpecPath(environment.ContentRootPath);
                if (path is null)
                {
                    return Results.NotFound(
                        new ErrorResponse("not_found", "OpenAPI specification file was not found."));
                }

                return Results.File(path, contentType: "application/yaml");
            })
            .WithTags("System")
            .WithName("getOpenApiSpec");

        return endpoints;
    }

    private static string? ResolveOpenApiSpecPath(string contentRootPath)
    {
        string[] candidates =
        [
            Path.Combine(contentRootPath, "openapi.yaml"),
            Path.GetFullPath(Path.Combine(contentRootPath, "..", "openapi.yaml")),
            Path.Combine(AppContext.BaseDirectory, "openapi.yaml")
        ];

        return candidates.FirstOrDefault(File.Exists);
    }
}
