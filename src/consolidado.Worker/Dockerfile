FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

COPY src/consolidado.Worker/consolidado.Worker.csproj src/consolidado.Worker/
COPY src/Caixa.Core/Caixa.Core.csproj src/Caixa.Core/
COPY src/Caixa.Infrastructure/Caixa.Infrastructure.csproj src/Caixa.Infrastructure/
RUN dotnet restore src/consolidado.Worker/consolidado.Worker.csproj

COPY src/ src/
RUN dotnet publish src/consolidado.Worker/consolidado.Worker.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "consolidado.Worker.dll"]