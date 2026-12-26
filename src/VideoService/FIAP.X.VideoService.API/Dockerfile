# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj","VideoService/FIAP.X.VideoService.API/"]
COPY ["VideoService/FIAP.X.VideoService.Application/FIAP.X.VideoService.Application.csproj","VideoService/FIAP.X.VideoService.Application/"]
COPY ["Shared/FIAP.X.Shared.Messaging/FIAP.X.Shared.Messaging.csproj","Shared/FIAP.X.Shared.Messaging/"]
COPY Shared/FIAP.X.Shared.Observability/FIAP.X.Shared.Observability.csproj Shared/FIAP.X.Shared.Observability/
COPY ["Shared/FIAP.X.Shared.Results/FIAP.X.Shared.Results.csproj","Shared/FIAP.X.Shared.Results/"]
COPY ["VideoService/FIAP.X.VideoService.Domain/FIAP.X.VideoService.Domain.csproj","VideoService/FIAP.X.VideoService.Domain/"]
COPY ["VideoService/FIAP.X.VideoService.Infrastructure/FIAP.X.VideoService.Infrastructure.csproj","VideoService/FIAP.X.VideoService.Infrastructure/"]
RUN dotnet restore "./VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj"
COPY . .
WORKDIR "/src/VideoService/FIAP.X.VideoService.API"
RUN dotnet build "./FIAP.X.VideoService.API.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./FIAP.X.VideoService.API.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "FIAP.X.VideoService.API.dll"]
