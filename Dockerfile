FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/BelgianOidcMock/BelgianOidcMock.csproj src/BelgianOidcMock/
RUN dotnet restore src/BelgianOidcMock/BelgianOidcMock.csproj
COPY src/ src/
RUN dotnet publish src/BelgianOidcMock/BelgianOidcMock.csproj -c Release -o /app --no-restore

# Chiseled: no shell or package manager, runs as a non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "BelgianOidcMock.dll"]
