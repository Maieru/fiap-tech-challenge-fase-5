FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src

COPY Shared/FIAP.X.Shared.Messaging/FIAP.X.Shared.Messaging.csproj Shared/FIAP.X.Shared.Messaging/
COPY Shared/FIAP.X.Shared.Results/FIAP.X.Shared.Results.csproj Shared/FIAP.X.Shared.Results/
COPY VideoService/FIAP.X.VideoService.Domain/FIAP.X.VideoService.Domain.csproj VideoService/FIAP.X.VideoService.Domain/
COPY VideoService/FIAP.X.VideoService.Application/FIAP.X.VideoService.Application.csproj VideoService/FIAP.X.VideoService.Application/
COPY VideoService/FIAP.X.VideoService.Infrastructure/FIAP.X.VideoService.Infrastructure.csproj VideoService/FIAP.X.VideoService.Infrastructure/
COPY VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj VideoService/FIAP.X.VideoService.API/
RUN dotnet restore VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj

COPY Shared/ Shared/
COPY VideoService/ VideoService/
RUN dotnet publish VideoService/FIAP.X.VideoService.API/FIAP.X.VideoService.API.csproj \
    --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FIAP.X.VideoService.API.dll"]
