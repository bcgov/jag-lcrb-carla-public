FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG VERSION=1.0.0
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet publish src/Portal.Host/Portal.Host.csproj -c Release -o /app -p:Version=$VERSION

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# 8081 is the management port: internal endpoints only, never in a Service or route.
ENV MANAGEMENT_PORT=8081
ENV ASPNETCORE_HTTP_PORTS=8080;8081
EXPOSE 8080 8081
USER app
ENTRYPOINT ["dotnet", "Portal.Host.dll"]
