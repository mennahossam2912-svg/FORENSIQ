FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY src/ForensIQ.Core/ForensIQ.Core.csproj src/ForensIQ.Core/
COPY src/ForensIQ.Infrastructure/ForensIQ.Infrastructure.csproj src/ForensIQ.Infrastructure/
COPY src/ForensIQ.Api/ForensIQ.Api.csproj src/ForensIQ.Api/

RUN dotnet restore src/ForensIQ.Api/ForensIQ.Api.csproj

COPY src/ src/

RUN dotnet build src/ForensIQ.Api/ForensIQ.Api.csproj -c Release --no-restore /p:UseAppHost=false
RUN dotnet publish src/ForensIQ.Api/ForensIQ.Api.csproj -c Release --no-build -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=true

EXPOSE 8080

RUN mkdir -p /app/App_Data/evidence \
    && chown -R $APP_UID:$APP_UID /app/App_Data

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "ForensIQ.Api.dll"]
