FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/ConexaoSolidaria.Shared/ConexaoSolidaria.Shared.csproj", "src/ConexaoSolidaria.Shared/"]
COPY ["src/ConexaoSolidaria.UsersAPI/ConexaoSolidaria.UsersAPI.csproj", "src/ConexaoSolidaria.UsersAPI/"]
RUN dotnet restore "src/ConexaoSolidaria.UsersAPI/ConexaoSolidaria.UsersAPI.csproj"

COPY src/ConexaoSolidaria.Shared/ src/ConexaoSolidaria.Shared/
COPY src/ConexaoSolidaria.UsersAPI/ src/ConexaoSolidaria.UsersAPI/
RUN dotnet publish "src/ConexaoSolidaria.UsersAPI/ConexaoSolidaria.UsersAPI.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ConexaoSolidaria.UsersAPI.dll"]
