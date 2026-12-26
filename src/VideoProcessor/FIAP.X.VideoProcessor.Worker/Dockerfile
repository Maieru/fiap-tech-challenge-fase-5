FROM mcr.microsoft.com/dotnet/sdk:10.0-noble AS build
WORKDIR /src

COPY Shared/FIAP.X.Shared.Messaging/FIAP.X.Shared.Messaging.csproj Shared/FIAP.X.Shared.Messaging/
COPY Shared/FIAP.X.Shared.Observability/FIAP.X.Shared.Observability.csproj Shared/FIAP.X.Shared.Observability/
COPY Shared/FIAP.X.Shared.Results/FIAP.X.Shared.Results.csproj Shared/FIAP.X.Shared.Results/
COPY VideoProcessor/FIAP.X.VideoProcessor.Application/FIAP.X.VideoProcessor.Application.csproj VideoProcessor/FIAP.X.VideoProcessor.Application/
COPY VideoProcessor/FIAP.X.VideoProcessor.Infrastructure/FIAP.X.VideoProcessor.Infrastructure.csproj VideoProcessor/FIAP.X.VideoProcessor.Infrastructure/
COPY VideoProcessor/FIAP.X.VideoProcessor.Worker/FIAP.X.VideoProcessor.Worker.csproj VideoProcessor/FIAP.X.VideoProcessor.Worker/
RUN dotnet restore VideoProcessor/FIAP.X.VideoProcessor.Worker/FIAP.X.VideoProcessor.Worker.csproj

COPY Shared/ Shared/
COPY VideoProcessor/ VideoProcessor/
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish VideoProcessor/FIAP.X.VideoProcessor.Worker/FIAP.X.VideoProcessor.Worker.csproj \
    --configuration "$BUILD_CONFIGURATION" --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "FIAP.X.VideoProcessor.Worker.dll"]
