# Darts-IQ API – Build-Kontext: sources/
# docker build -f Web.Api/Dockerfile -t darts-iq-api .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Erst nur Projektdateien kopieren → Restore wird gecacht, solange sich keine Pakete ändern.
COPY Darts-IQ.slnx ./
COPY Data.Database/Data.Database.csproj Data.Database/
COPY Logic.Administration/Logic.Administration.csproj Logic.Administration/
COPY Logic.Authentication/Logic.Authentication.csproj Logic.Authentication/
COPY Logic.Bots/Logic.Bots.csproj Logic.Bots/
COPY Logic.Devices/Logic.Devices.csproj Logic.Devices/
COPY Logic.Game/Logic.Game.csproj Logic.Game/
COPY Logic.Online/Logic.Online.csproj Logic.Online/
COPY Logic.Shared/Logic.Shared.csproj Logic.Shared/
COPY Logic.Statistics/Logic.Statistics.csproj Logic.Statistics/
COPY Service.Api/Service.Api.csproj Service.Api/
COPY Shared.Enums/Shared.Enums.csproj Shared.Enums/
COPY Shared.Interfaces/Shared.Interfaces.csproj Shared.Interfaces/
COPY Shared.Models/Shared.Models.csproj Shared.Models/
COPY Web.Api/Web.Api.csproj Web.Api/
RUN dotnet restore Web.Api/Web.Api.csproj

COPY . .
RUN dotnet publish Web.Api/Web.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app ./
# Als Nicht-Root-Benutzer ausführen (im offiziellen Image vorhanden).
USER $APP_UID
ENTRYPOINT ["dotnet", "Web.Api.dll"]
