FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY api-gateway/api-gateway.csproj api-gateway/
RUN dotnet restore api-gateway/api-gateway.csproj

# JwtSettings.cs là mã nguồn dùng chung được liên kết trong project Gateway.
COPY backend/backend-dotnet/Security/JwtSettings.cs backend/backend-dotnet/Security/
COPY api-gateway/*.cs api-gateway/appsettings.json api-gateway/
COPY api-gateway/Security/*.cs api-gateway/Security/
RUN dotnet publish api-gateway/api-gateway.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=9000
EXPOSE 9000
USER $APP_UID
ENTRYPOINT ["dotnet", "api-gateway.dll"]
