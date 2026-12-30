FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/WebApi/WebApi.csproj src/WebApi/
COPY src/Shared/Shared.csproj src/Shared/
RUN dotnet restore src/WebApi/WebApi.csproj
COPY src/Shared/ src/Shared/
COPY src/WebApi/ src/WebApi/
RUN dotnet publish src/WebApi/WebApi.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://0.0.0.0:5100
EXPOSE 5100
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "WebApi.dll"]
