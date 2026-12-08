FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props Directory.Packages.props ./
COPY src/Pace.Domain/Pace.Domain.csproj src/Pace.Domain/
COPY src/Pace.Application/Pace.Application.csproj src/Pace.Application/
COPY src/Pace.Infrastructure/Pace.Infrastructure.csproj src/Pace.Infrastructure/
COPY src/Pace.Api/Pace.Api.csproj src/Pace.Api/
RUN dotnet restore src/Pace.Api/Pace.Api.csproj

COPY src/ src/
RUN dotnet publish src/Pace.Api/Pace.Api.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update \
    && apt-get install --yes --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys/pace-activities \
    && chown -R "$APP_UID" /home/app/.aspnet \
    && chmod 700 /home/app/.aspnet/DataProtection-Keys/pace-activities
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Pace.Api.dll"]
