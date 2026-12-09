FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY StorePos.slnx ./
COPY StorePos.Api/StorePos.Api.csproj StorePos.Api/
COPY StorePos.Application/StorePos.Application.csproj StorePos.Application/
COPY StorePos.Domain/StorePos.Domain.csproj StorePos.Domain/
COPY StorePos.Infrastructure/StorePos.Infrastructure.csproj StorePos.Infrastructure/

RUN dotnet restore StorePos.Api/StorePos.Api.csproj

COPY . .
RUN dotnet publish StorePos.Api/StorePos.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "StorePos.Api.dll"]
