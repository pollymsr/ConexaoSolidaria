FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/ConexaoSolidaria.Shared/ConexaoSolidaria.Shared.csproj", "src/ConexaoSolidaria.Shared/"]
COPY ["src/ConexaoSolidaria.DonationsWorker/ConexaoSolidaria.DonationsWorker.csproj", "src/ConexaoSolidaria.DonationsWorker/"]
RUN dotnet restore "src/ConexaoSolidaria.DonationsWorker/ConexaoSolidaria.DonationsWorker.csproj"

COPY src/ConexaoSolidaria.Shared/ src/ConexaoSolidaria.Shared/
COPY src/ConexaoSolidaria.DonationsWorker/ src/ConexaoSolidaria.DonationsWorker/
RUN dotnet publish "src/ConexaoSolidaria.DonationsWorker/ConexaoSolidaria.DonationsWorker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ConexaoSolidaria.DonationsWorker.dll"]
