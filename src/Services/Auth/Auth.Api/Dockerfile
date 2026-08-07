# --- Étage build : compile avec le SDK .NET 10 ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "src/Services/Auth/Auth.Api/Auth.Api.csproj" -c Release -o /app/publish

# --- Étage runtime : image ASP.NET légère ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auth.Api.dll"]
