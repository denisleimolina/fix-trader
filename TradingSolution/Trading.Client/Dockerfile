FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Trading.Common/Trading.Common.csproj", "Trading.Common/"]
COPY ["Trading.Client/Trading.Client.csproj", "Trading.Client/"]
RUN dotnet restore "Trading.Client/Trading.Client.csproj"
COPY . .
WORKDIR "/src/Trading.Client"
RUN dotnet build "Trading.Client.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Trading.Client.csproj" -c Release -o /app/publish 
          
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=publish /app/publish . 
COPY Trading.Client/FIX44.xml .
COPY Trading.Client/client.cfg .
ENTRYPOINT ["dotnet", "Trading.Client.dll"]


