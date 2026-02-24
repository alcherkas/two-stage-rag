#!/usr/bin/env bash
set -euo pipefail

# Downloads ONNX models required by the Two-Stage RAG service.
# Prerequisites: pip install huggingface-hub

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
MODELS_DIR="${SCRIPT_DIR}/models"

echo "==> Downloading models to ${MODELS_DIR}"

# ── Embedding model: all-MiniLM-L6-v2 (384-dim) ─────────────────────────────
EMBED_DIR="${MODELS_DIR}/embeddings"
if [ -f "${EMBED_DIR}/model.onnx" ] && [ -f "${EMBED_DIR}/vocab.txt" ]; then
    echo "[embeddings] Already present, skipping."
else
    echo "[embeddings] Downloading sentence-transformers/all-MiniLM-L6-v2 ..."
    mkdir -p "${EMBED_DIR}"
    huggingface-cli download sentence-transformers/all-MiniLM-L6-v2 \
        onnx/model.onnx vocab.txt \
        --local-dir "${EMBED_DIR}"
    # Flatten: move onnx/model.onnx up if needed
    if [ -f "${EMBED_DIR}/onnx/model.onnx" ]; then
        mv "${EMBED_DIR}/onnx/model.onnx" "${EMBED_DIR}/model.onnx"
        rm -rf "${EMBED_DIR}/onnx"
    fi
    echo "[embeddings] Done."
fi

# ── Reranker model: ms-marco-MiniLM-L-6-v2 ──────────────────────────────────
RERANK_DIR="${MODELS_DIR}/reranker"
if [ -f "${RERANK_DIR}/model.onnx" ] && [ -f "${RERANK_DIR}/vocab.txt" ]; then
    echo "[reranker] Already present, skipping."
else
    echo "[reranker] Downloading cross-encoder/ms-marco-MiniLM-L-6-v2 ..."
    mkdir -p "${RERANK_DIR}"
    huggingface-cli download cross-encoder/ms-marco-MiniLM-L-6-v2 \
        onnx/model.onnx vocab.txt \
        --local-dir "${RERANK_DIR}"
    if [ -f "${RERANK_DIR}/onnx/model.onnx" ]; then
        mv "${RERANK_DIR}/onnx/model.onnx" "${RERANK_DIR}/model.onnx"
        rm -rf "${RERANK_DIR}/onnx"
    fi
    echo "[reranker] Done."
fi

# ── Generation model: Phi-3.5-mini-instruct ONNX (INT4 quantized) ───────────
GEN_DIR="${MODELS_DIR}/generation"
GEN_MODEL_DIR="${GEN_DIR}/cpu_and_mobile/cpu-int4-awq-block-128-acc-level-4"
if [ -f "${GEN_MODEL_DIR}/genai_config.json" ]; then
    echo "[generation] Already present, skipping."
else
    echo "[generation] Downloading microsoft/Phi-3.5-mini-instruct-onnx (~2.5 GB) ..."
    mkdir -p "${GEN_DIR}"
    huggingface-cli download microsoft/Phi-3.5-mini-instruct-onnx \
        --include "cpu_and_mobile/cpu-int4-awq-block-128-acc-level-4/*" \
        --local-dir "${GEN_DIR}"
    echo "[generation] Done."
fi

echo ""
echo "==> All models downloaded. Sizes:"
du -sh "${EMBED_DIR}" "${RERANK_DIR}" "${GEN_DIR}" 2>/dev/null
echo ""
echo "Ready to run: dotnet run --project src/TwoStageRag.Host/TwoStageRag.Host.csproj"
