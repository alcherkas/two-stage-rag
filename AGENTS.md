## Principles

- Pipeline-first design: organize code by execution stage, not by technical layer.
- Clear boundaries: keep API request/response contracts separate from internal pipeline handoff models.
- Orchestrators coordinate, stages decide: orchestration composes flow; stage classes own stage logic.
- Explicit dependencies: DI should make call flow readable from registrations alone.
- Model isolation: keep ONNX/model-specific code in dedicated modules so pipelines stay provider-agnostic.
- Test by seam: stages and orchestrators should be replaceable with fakes for fast smoke tests.
