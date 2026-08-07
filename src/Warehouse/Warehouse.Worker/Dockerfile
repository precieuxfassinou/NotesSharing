# --- Étage build : compile avec le SDK .NET 10 ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish "src/Warehouse/Warehouse.Worker/Warehouse.Worker.csproj" -c Release -o /app/publish

# --- Étage runtime : image runtime (pas de serveur web) ---
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Warehouse.Worker.dll"]
