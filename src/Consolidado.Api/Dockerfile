FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

COPY src/Consolidado.Api/Consolidado.Api.csproj src/Consolidado.Api/
COPY src/Caixa.Infrastructure/Caixa.Infrastructure.csproj src/Caixa.Infrastructure/
RUN dotnet restore src/Consolidado.Api/Consolidado.Api.csproj

COPY src/ src/
RUN dotnet publish src/Consolidado.Api/Consolidado.Api.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Consolidado.Api.dll"]