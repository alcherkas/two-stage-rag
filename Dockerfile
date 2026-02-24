FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution and project files first for layer caching
COPY TwoStageRag.sln ./
COPY src/TwoStageRag.Shared/TwoStageRag.Shared.csproj src/TwoStageRag.Shared/
COPY src/TwoStageRag.Ingestion/TwoStageRag.Ingestion.csproj src/TwoStageRag.Ingestion/
COPY src/TwoStageRag.Answering/TwoStageRag.Answering.csproj src/TwoStageRag.Answering/
COPY src/TwoStageRag.VectorStore.Postgres/TwoStageRag.VectorStore.Postgres.csproj src/TwoStageRag.VectorStore.Postgres/
COPY src/TwoStageRag.Host/TwoStageRag.Host.csproj src/TwoStageRag.Host/

RUN dotnet restore src/TwoStageRag.Host/TwoStageRag.Host.csproj

# Copy source code and publish
COPY src/ src/
RUN dotnet publish src/TwoStageRag.Host/TwoStageRag.Host.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y --no-install-recommends python3 python3-pip && \
    pip3 install --break-system-packages huggingface-hub && \
    apt-get remove -y python3-pip && apt-get autoremove -y && rm -rf /var/lib/apt/lists/*
WORKDIR /app

# Copy published app
COPY --from=build /app/publish .

# Download ONNX models
COPY setup-models.sh .
RUN ./setup-models.sh && rm setup-models.sh

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "TwoStageRag.Host.dll"]
