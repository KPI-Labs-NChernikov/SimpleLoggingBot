FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY SimpleLoggingBot.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
# The aspnet image sets ASPNETCORE_HTTP_PORTS=8080, so Kestrel listens here.
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "SimpleLoggingBot.dll"]
