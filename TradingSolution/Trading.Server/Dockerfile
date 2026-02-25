FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Trading.Common/Trading.Common.csproj", "Trading.Common/"]
COPY ["Trading.Server/Trading.Server.csproj", "Trading.Server/"]
RUN dotnet restore "Trading.Server/Trading.Server.csproj"
COPY . .
WORKDIR "/src/Trading.Server"
RUN dotnet build "Trading.Server.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Trading.Server.csproj" -c Release -o /app/publish 
      
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
COPY --from=publish /app/publish . 
COPY Trading.Server/FIX44.xml .
COPY Trading.Server/server.cfg .
ENTRYPOINT ["dotnet", "Trading.Server.dll"]