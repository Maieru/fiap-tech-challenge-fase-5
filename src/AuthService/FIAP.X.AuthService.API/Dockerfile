# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["AuthService/FIAP.X.AuthService.API/FIAP.X.AuthService.API.csproj","AuthService/FIAP.X.AuthService.API/"]
COPY ["AuthService/FIAP.X.AuthService.Application/FIAP.X.AuthService.Application.csproj","AuthService/FIAP.X.AuthService.Application/"]
COPY Shared/FIAP.X.Shared.Observability/FIAP.X.Shared.Observability.csproj Shared/FIAP.X.Shared.Observability/
COPY ["Shared/FIAP.X.Shared.Results/FIAP.X.Shared.Results.csproj","Shared/FIAP.X.Shared.Results/"]
COPY ["AuthService/FIAP.X.AuthService.Domain/FIAP.X.AuthService.Domain.csproj","AuthService/FIAP.X.AuthService.Domain/"]
COPY ["AuthService/FIAP.X.AuthService.Infrastructure/FIAP.X.AuthService.Infrastructure.csproj","AuthService/FIAP.X.AuthService.Infrastructure/"]
RUN dotnet restore "./AuthService/FIAP.X.AuthService.API/FIAP.X.AuthService.API.csproj"
COPY . .
WORKDIR "/src/AuthService/FIAP.X.AuthService.API"
RUN dotnet build "./FIAP.X.AuthService.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./FIAP.X.AuthService.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "FIAP.X.AuthService.API.dll"]
