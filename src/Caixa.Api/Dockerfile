FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

COPY src/Caixa.Api/Caixa.Api.csproj src/Caixa.Api/
COPY src/Caixa.Core/Caixa.Core.csproj src/Caixa.Core/
COPY src/Caixa.Infrastructure/Caixa.Infrastructure.csproj src/Caixa.Infrastructure/
RUN dotnet restore src/Caixa.Api/Caixa.Api.csproj

COPY src/ src/
RUN dotnet publish src/Caixa.Api/Caixa.Api.csproj \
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
ENTRYPOINT ["dotnet", "Caixa.Api.dll"]