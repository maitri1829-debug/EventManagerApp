# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json EventManagement.sln ./
COPY src/EventManagement.Domain/*.csproj src/EventManagement.Domain/
COPY src/EventManagement.Application/*.csproj src/EventManagement.Application/
COPY src/EventManagement.Infrastructure/*.csproj src/EventManagement.Infrastructure/
COPY src/EventManagement.Api/*.csproj src/EventManagement.Api/
COPY tests/EventManagement.Tests/*.csproj tests/EventManagement.Tests/
RUN dotnet restore
COPY . .
RUN dotnet publish src/EventManagement.Api -c Release -o /app/publish --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "EventManagement.Api.dll"]
