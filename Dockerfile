FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/HeyUni.Domain/*.csproj src/HeyUni.Domain/
COPY src/HeyUni.Application/*.csproj src/HeyUni.Application/
COPY src/HeyUni.Infrastructure/*.csproj src/HeyUni.Infrastructure/
COPY src/HeyUni.Api/*.csproj src/HeyUni.Api/
RUN dotnet restore src/HeyUni.Api
COPY src src
RUN dotnet publish src/HeyUni.Api --no-restore -o /app

# Imagen reducida: sin consola ni gestor de paquetes, y con un usuario sin privilegios.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "HeyUni.Api.dll"]
