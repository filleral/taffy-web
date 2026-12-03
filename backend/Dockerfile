# ---------- Compilación ----------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet restore src/Taffy.Api/Taffy.Api.csproj
RUN dotnet publish src/Taffy.Api/Taffy.Api.csproj -c Release --no-restore -o /app

# ---------- Ejecución (imagen mínima, usuario sin privilegios) ----------
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Taffy.Api.dll"]
