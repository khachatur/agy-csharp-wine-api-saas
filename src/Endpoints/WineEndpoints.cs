using Microsoft.EntityFrameworkCore;
using WineApi.Auth;
using WineApi.Data;

namespace WineApi.Endpoints;

public static class WineEndpoints
{
    public static IEndpointRouteBuilder MapWineEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/wines")
            .WithTags("Wines")
            .RequireApiKey();

        group.MapGet("/", async (
                HttpRequest request,
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                if (!QueryParameters.TryParsePagination(request.Query, out var limit, out var offset, out var paginationError))
                {
                    return Results.BadRequest(new ErrorResponse("bad_request", paginationError!));
                }

                if (!QueryParameters.TryParseRating(request.Query, "min_rating", out var minRating, out var minRatingError))
                {
                    return Results.BadRequest(new ErrorResponse("bad_request", minRatingError!));
                }

                if (!QueryParameters.TryParseRating(request.Query, "max_rating", out var maxRating, out var maxRatingError))
                {
                    return Results.BadRequest(new ErrorResponse("bad_request", maxRatingError!));
                }

                if (minRating.HasValue && maxRating.HasValue && minRating.Value > maxRating.Value)
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "Query parameter 'min_rating' cannot exceed 'max_rating'."));
                }

                var query = dbContext.Wines.AsNoTracking();

                var region = request.Query["region"].ToString().Trim();
                if (!string.IsNullOrEmpty(region))
                {
                    var normalizedRegion = region.ToLowerInvariant();
                    query = query.Where(w => w.Region.ToLower() == normalizedRegion);
                }

                var variety = request.Query["variety"].ToString().Trim();
                if (!string.IsNullOrEmpty(variety))
                {
                    var normalizedVariety = variety.ToLowerInvariant();
                    query = query.Where(w => w.Variety.ToLower() == normalizedVariety);
                }

                if (minRating.HasValue)
                {
                    var min = minRating.Value;
                    query = query.Where(w => w.Rating >= min);
                }

                if (maxRating.HasValue)
                {
                    var max = maxRating.Value;
                    query = query.Where(w => w.Rating <= max);
                }

                var total = await query.CountAsync(cancellationToken);
                var items = await ProjectPageAsync(query, limit, offset, cancellationToken);

                return Results.Ok(new WineListResponse(items, total, limit, offset));
            })
            .WithName("listWines");

        group.MapGet("/search", async (
                HttpRequest request,
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                var rawQuery = request.Query["q"].ToString().Trim();
                if (string.IsNullOrEmpty(rawQuery))
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "Query parameter 'q' is required and cannot be empty."));
                }

                if (!QueryParameters.TryParsePagination(request.Query, out var limit, out var offset, out var paginationError))
                {
                    return Results.BadRequest(new ErrorResponse("bad_request", paginationError!));
                }

                var searchTerm = rawQuery.ToLowerInvariant();
                var query = dbContext.Wines
                    .AsNoTracking()
                    .Where(w =>
                        w.Name.ToLower().Contains(searchTerm) ||
                        (w.Grape != null && w.Grape.ToLower().Contains(searchTerm)) ||
                        w.Region.ToLower().Contains(searchTerm) ||
                        w.Variety.ToLower().Contains(searchTerm) ||
                        (w.Notes != null && w.Notes.ToLower().Contains(searchTerm)));

                var total = await query.CountAsync(cancellationToken);
                var items = await ProjectPageAsync(query, limit, offset, cancellationToken);

                return Results.Ok(new WineListResponse(items, total, limit, offset));
            })
            .WithName("searchWines");

        group.MapGet("/region/{region}", async (
                string region,
                HttpRequest request,
                WineDbContext dbContext,
                CancellationToken cancellationToken) =>
            {
                var trimmedRegion = region.Trim();
                if (string.IsNullOrEmpty(trimmedRegion))
                {
                    return Results.BadRequest(
                        new ErrorResponse("bad_request", "Route parameter 'region' is required."));
                }

                if (!QueryParameters.TryParsePagination(request.Query, out var limit, out var offset, out var paginationError))
                {
                    return Results.BadRequest(new ErrorResponse("bad_request", paginationError!));
                }

                var normalizedRegion = trimmedRegion.ToLowerInvariant();
                var query = dbContext.Wines
                    .AsNoTracking()
                    .Where(w => w.Region.ToLower() == normalizedRegion);

                var total = await query.CountAsync(cancellationToken);
                var items = await ProjectPageAsync(query, limit, offset, cancellationToken);

                return Results.Ok(new WineListResponse(items, total, limit, offset));
            })
            .WithName("getWinesByRegion");

        return endpoints;
    }

    private static Task<List<WineDto>> ProjectPageAsync(
        IQueryable<Wine> query,
        int limit,
        int offset,
        CancellationToken cancellationToken)
    {
        return query
            .OrderBy(w => w.Id)
            .Skip(offset)
            .Take(limit)
            .Select(w => new WineDto(
                w.Id,
                w.Name,
                w.Grape,
                w.Region,
                w.Variety,
                w.Rating,
                w.Notes))
            .ToListAsync(cancellationToken);
    }
}
