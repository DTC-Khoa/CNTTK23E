FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/BackendWorker/BackendWorker.csproj src/BackendWorker/
COPY src/Shared/Shared.csproj src/Shared/
RUN dotnet restore src/BackendWorker/BackendWorker.csproj
COPY src/Shared/ src/Shared/
COPY src/BackendWorker/ src/BackendWorker/
RUN dotnet publish src/BackendWorker/BackendWorker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BackendWorker.dll"]
