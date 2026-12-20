using Microsoft.EntityFrameworkCore;
using WineApi.Auth;
using WineApi.Data;

namespace WineApi.Endpoints;

public static class ReferenceEndpoints
{
    public static IEndpointRouteBuilder MapReferenceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/regions", async (
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                var items = await dbContext.Wines
                    .AsNoTracking()
                    .Where(w => w.Region != "")
                    .Select(w => w.Region)
                    .Distinct()
                    .OrderBy(r => r)
                    .ToListAsync(cancellationToken);

                return Results.Ok(new StringListResponse(items, items.Count));
            })
            .WithTags("Reference")
            .WithName("listRegions")
            .RequireApiKey();

        endpoints.MapGet("/varieties", async (
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                var items = await dbContext.Wines
                    .AsNoTracking()
                    .Where(w => w.Variety != "")
                    .Select(w => w.Variety)
                    .Distinct()
                    .OrderBy(v => v)
                    .ToListAsync(cancellationToken);

                return Results.Ok(new StringListResponse(items, items.Count));
            })
            .WithTags("Reference")
            .WithName("listVarieties")
            .RequireApiKey();

        return endpoints;
    }
}
