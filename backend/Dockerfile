# Build context is the repo root: the build needs Directory.Build.props and Directory.Packages.props.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props .editorconfig ./
COPY backend/Backend.csproj backend/
RUN dotnet restore backend/Backend.csproj
COPY backend/ backend/
RUN dotnet publish backend/Backend.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Backend.dll"]
