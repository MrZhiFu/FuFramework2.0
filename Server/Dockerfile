FROM mcr.microsoft.com/dotnet/sdk:8.0 AS publish
ARG BUILD_CONFIGURATION=Release
ARG EnableGameAnalytics=false
ARG EnableOpenTelemetry=false
WORKDIR /src
COPY . .
RUN dotnet publish FuFramework.Hotfix/FuFramework.Hotfix.csproj -c "$BUILD_CONFIGURATION" -o /publish -p:UseAppHost=false \
    -p:EnableGameAnalytics="$EnableGameAnalytics" -p:EnableOpenTelemetry="$EnableOpenTelemetry" \
    && mv /publish/hotfix /publish/image-hotfix \
    && mkdir /publish/hotfix /publish/logs \
    && sed 's/\r$//' docker-entrypoint.sh > /publish/docker-entrypoint.sh

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=publish --chown=$APP_UID:$APP_UID /publish/ ./
USER $APP_UID
ENTRYPOINT ["sh", "docker-entrypoint.sh"]
