# Build React frontend
FROM node:22-alpine AS web-build
WORKDIR /app/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

# Build and publish .NET 10 API
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api-build
WORKDIR /app
COPY Partner.sln ./
COPY src/Partner.Domain/Partner.Domain.csproj src/Partner.Domain/
COPY src/Partner.Application/Partner.Application.csproj src/Partner.Application/
COPY src/Partner.Infrastructure/Partner.Infrastructure.csproj src/Partner.Infrastructure/
COPY src/Partner.Api/Partner.Api.csproj src/Partner.Api/
COPY tests/Partner.Domain.Tests/Partner.Domain.Tests.csproj tests/Partner.Domain.Tests/
COPY tests/Partner.Integration.Tests/Partner.Integration.Tests.csproj tests/Partner.Integration.Tests/
COPY scripts/CategoryReview/CategoryReview.csproj scripts/CategoryReview/
COPY scripts/ProductReport/ProductReport.csproj scripts/ProductReport/
RUN dotnet restore src/Partner.Api/Partner.Api.csproj

COPY src/ src/
RUN dotnet publish src/Partner.Api/Partner.Api.csproj -c Release -o /out --no-restore

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api-build /out ./
COPY --from=web-build /app/web/dist ./wwwroot

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Partner.Api.dll"]
