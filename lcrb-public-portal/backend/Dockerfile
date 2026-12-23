# Build context: two folders up, so the build reaches the shared library and the file manager contract.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG VERSION=1.0.0
WORKDIR /src
# Same folder layout as the repository, because the project files use relative paths.
COPY cllc-interfaces/Dynamics-Dataverse/ cllc-interfaces/Dynamics-Dataverse/
COPY file-manager-service/Protos/ file-manager-service/Protos/
WORKDIR /src/lcrb-public-portal/backend
COPY lcrb-public-portal/backend/global.json lcrb-public-portal/backend/Directory.Build.props lcrb-public-portal/backend/Directory.Packages.props ./
COPY lcrb-public-portal/backend/src/ src/
# No XML comment files and no translated messages: nothing reads them at run time.
RUN dotnet publish src/Portal.Host/Portal.Host.csproj -c Release -o /app -p:Version=$VERSION \
    -p:PublishDocumentationFiles=false -p:SatelliteResourceLanguages=en

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# 8081 is the management port: internal endpoints only, never in a Service or route.
ENV MANAGEMENT_PORT=8081
ENV ASPNETCORE_HTTP_PORTS=8080;8081
EXPOSE 8080 8081
USER app
ENTRYPOINT ["dotnet", "Portal.Host.dll"]
