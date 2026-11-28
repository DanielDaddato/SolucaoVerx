FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

COPY src/ src/
RUN dotnet restore src/Caixa.Web/Caixa.Web.csproj
RUN dotnet publish src/Caixa.Web/Caixa.Web.csproj \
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
ENTRYPOINT ["dotnet", "Caixa.Web.dll"]
