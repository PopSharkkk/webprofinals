# build css
FROM node:24-alpine AS css
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --ignore-scripts
COPY src/TeamUp.Web/Styles ./src/TeamUp.Web/Styles
COPY src/TeamUp.Web/Views ./src/TeamUp.Web/Views
RUN npm run build:css

# build and publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY global.json Directory.Build.props TeamUp.slnx ./
COPY src/TeamUp.Web/TeamUp.Web.csproj ./src/TeamUp.Web/
RUN dotnet restore src/TeamUp.Web/TeamUp.Web.csproj
COPY src/TeamUp.Web ./src/TeamUp.Web
COPY --from=css /app/src/TeamUp.Web/wwwroot/css/app.css ./src/TeamUp.Web/wwwroot/css/app.css
RUN dotnet publish src/TeamUp.Web/TeamUp.Web.csproj -c Release -o /app/publish --no-restore

# runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /data \
    && chown -R app:app /data
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    DB_PATH=/data/teamup.db \
    TZ=Asia/Jakarta
USER app
VOLUME /data
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s CMD curl -fsS http://localhost:8080/up || exit 1
ENTRYPOINT ["dotnet", "TeamUp.Web.dll"]
