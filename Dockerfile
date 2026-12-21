# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/WineApi.csproj src/
RUN dotnet restore src/WineApi.csproj

COPY src/ src/
RUN dotnet publish src/WineApi.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:3000 \
    ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish ./
COPY openapi.yaml ./openapi.yaml
COPY data/wine-ratings.csv ./data/wine-ratings.csv

USER $APP_UID
EXPOSE 3000

HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
    CMD ["dotnet", "WineApi.dll", "healthcheck"]

ENTRYPOINT ["dotnet", "WineApi.dll"]
