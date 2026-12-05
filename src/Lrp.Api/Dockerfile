FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Lrp.Domain/Lrp.Domain.csproj Lrp.Domain/
COPY src/Lrp.Application/Lrp.Application.csproj Lrp.Application/
COPY src/Lrp.Infrastructure/Lrp.Infrastructure.csproj Lrp.Infrastructure/
COPY src/Lrp.Api/Lrp.Api.csproj Lrp.Api/
RUN dotnet restore Lrp.Api/Lrp.Api.csproj
COPY src/ ./
RUN dotnet publish Lrp.Api/Lrp.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV ASPNETCORE_ENVIRONMENT=Production
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Lrp.Api.dll"]
