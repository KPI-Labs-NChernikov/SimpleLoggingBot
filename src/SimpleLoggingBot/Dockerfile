FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY SimpleLoggingBot.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:11.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "SimpleLoggingBot.dll"]
