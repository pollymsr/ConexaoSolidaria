FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/ConexaoSolidaria.Shared/ConexaoSolidaria.Shared.csproj", "src/ConexaoSolidaria.Shared/"]
COPY ["src/ConexaoSolidaria.Gateway/ConexaoSolidaria.Gateway.csproj", "src/ConexaoSolidaria.Gateway/"]
RUN dotnet restore "src/ConexaoSolidaria.Gateway/ConexaoSolidaria.Gateway.csproj"

COPY src/ConexaoSolidaria.Shared/ src/ConexaoSolidaria.Shared/
COPY src/ConexaoSolidaria.Gateway/ src/ConexaoSolidaria.Gateway/
RUN dotnet publish "src/ConexaoSolidaria.Gateway/ConexaoSolidaria.Gateway.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ConexaoSolidaria.Gateway.dll"]
