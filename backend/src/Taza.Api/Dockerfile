FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Taza.sln ./
COPY src/Taza.Domain/Taza.Domain.csproj src/Taza.Domain/
COPY src/Taza.Application/Taza.Application.csproj src/Taza.Application/
COPY src/Taza.Infrastructure/Taza.Infrastructure.csproj src/Taza.Infrastructure/
COPY src/Taza.Api/Taza.Api.csproj src/Taza.Api/
RUN dotnet restore src/Taza.Api/Taza.Api.csproj
COPY . .
RUN dotnet publish src/Taza.Api/Taza.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ENV TZ=Africa/Addis_Ababa \
    ASPNETCORE_URLS=http://+:5000
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       tzdata fontconfig fonts-dejavu-core fonts-noto-core curl \
    && ln -snf "/usr/share/zoneinfo/$TZ" /etc/localtime \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 5000
ENTRYPOINT ["dotnet", "Taza.Api.dll"]
