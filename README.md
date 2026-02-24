# Two-Stage RAG with Microsoft Agent Framework (.NET 10)

This service implements a local two-stage retrieval pipeline using ONNX models:

1. Dense retrieval over ONNX embedding vectors (stage 1)
2. ONNX cross-encoder reranking (stage 2)
3. ONNX GenAI answer generation via `AIAgent`

## Solution structure

```
src/
  TwoStageRag.Shared/                  ← Cross-pipeline models, ONNX helpers, text utilities
  TwoStageRag.Ingestion/               ← Extract → Chunk → Embed → Index pipeline
  TwoStageRag.Answering/               ← Retrieve → Rerank → Context → Generate pipeline
  TwoStageRag.VectorStore.Postgres/    ← PostgreSQL + pgvector IVectorStore implementation
  TwoStageRag.Host/                    ← Composition root: HTTP endpoints, DI wiring

test/
  TwoStageRag.Tests/                   ← Tests across all projects
```

## Stack

- `.NET 10`
- `Microsoft.Agents.AI.Hosting` `1.0.0-preview.251125.1`
- `Microsoft.Extensions.AI` `10.0.1`
- `Microsoft.ML.OnnxRuntime` `1.24.1`
- `Microsoft.ML.Tokenizers` `2.0.0`
- `Microsoft.ML.OnnxRuntimeGenAI` `0.12.0`

## Model files

Models are gitignored (~2.7 GB). Run the setup script to download them from HuggingFace:

```bash
pip install huggingface-hub
./setup-models.sh
```

This downloads:
- **Embeddings**: `sentence-transformers/all-MiniLM-L6-v2` (384-dim, 86 MB)
- **Reranker**: `cross-encoder/ms-marco-MiniLM-L-6-v2` (87 MB)
- **Generation**: `microsoft/Phi-3.5-mini-instruct-onnx` INT4 quantized (2.5 GB)

Paths are configured in `src/TwoStageRag.Host/appsettings.json` under `Onnx`.

## Endpoints

- `POST /rag/ingest` to index documents
- `POST /rag/ingest/pdf` to upload and index text-based PDFs
- `POST /rag/answer` to answer a query with citations
- `GET /healthz`

`/rag/ingest/pdf` accepts `multipart/form-data` with:
- `file` (required, PDF)
- `source` (optional)
- `docId` (optional)
- `tags` (optional, repeated or comma-separated)

Note: v1 supports text-based PDFs only. Scanned/image-only PDFs require OCR and return `422` in this version.

## Vector store

The vector store provider is configurable via `VectorStore:Provider` in `appsettings.json`.

### InMemory (default)

No setup required. Data is lost on restart.

```json
{
  "VectorStore": {
    "Provider": "InMemory"
  }
}
```

### PostgreSQL + pgvector

Requires an Azure Database for PostgreSQL Flexible Server (or any PostgreSQL 15+ with the `vector` extension).

```json
{
  "VectorStore": {
    "Provider": "Postgres",
    "Postgres": {
      "ConnectionString": "Host=myserver.postgres.database.azure.com;Database=rag;Username=app;Password=secret;SSL Mode=Require",
      "EmbeddingDimension": 384,
      "AutoMigrate": true
    }
  }
}
```

When `AutoMigrate` is `true`, the table and indexes are created automatically on first use.

## Run

```bash
dotnet restore TwoStageRag.sln
dotnet run --project src/TwoStageRag.Host/TwoStageRag.Host.csproj
```

## Tests

```bash
dotnet test TwoStageRag.sln
```

## Deploy to Azure

### Prerequisites

- [Azure CLI](https://learn.microsoft.com/en-us/cli/azure/install-azure-cli) installed and logged in
- An Azure subscription

### 1. Provision infrastructure with Bicep

```bash
az group create --name two-stage-rag-rg --location eastus

az deployment group create \
  --resource-group two-stage-rag-rg \
  --template-file infra/main.bicep \
  --parameters postgresAdminPassword='<your-strong-password>'
```

This creates:
- **Azure Container Registry** (Basic) — stores Docker images
- **Azure Database for PostgreSQL Flexible Server** — pgvector-enabled, Burstable B1ms
- **Azure Container Apps** — 4 vCPU / 8 GB RAM, scale-to-zero

### 2. Build and push Docker image

```bash
ACR_NAME=$(az deployment group show -g two-stage-rag-rg -n main --query properties.outputs.acrLoginServer.value -o tsv)

az acr login --name ${ACR_NAME%%.*}

docker build -t $ACR_NAME/two-stage-rag:latest .
docker push $ACR_NAME/two-stage-rag:latest
```

### 3. Deploy the container

```bash
az containerapp update \
  --name two-stage-rag \
  --resource-group two-stage-rag-rg \
  --image $ACR_NAME/two-stage-rag:latest
```

### CI/CD

The repository includes a GitHub Actions workflow (`.github/workflows/deploy.yml`) that builds, tests, and deploys on push to `main`. Configure these repository secrets:

| Secret | Description |
|--------|-------------|
| `AZURE_CLIENT_ID` | Service principal / federated credential client ID |
| `AZURE_TENANT_ID` | Azure AD tenant ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |

Uses OIDC federated credentials — no passwords stored in GitHub.
