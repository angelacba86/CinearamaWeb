# Etapa 1: Build (.NET 10 SDK)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["CineramaWebApp.csproj", "./"]
RUN dotnet restore "CineramaWebApp.csproj"

COPY . .
RUN dotnet publish "CineramaWebApp.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etapa 2: Runtime ligero (.NET 10 ASP.NET Core)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CineramaWebApp.dll"]
