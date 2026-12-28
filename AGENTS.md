# Template maintainers

Read ARCHITECTURE.md and templates/microservice/README.md. Edit generated content only in templates/microservice. Preserve ChowkBeram.Template across paths, references, Docker, docs and locks. Follow .editorconfig, C# 14, nullable and warnings-as-errors.

Begin with a Service use case and xUnit tests; define only necessary persistence operations. Service owns EF queries; Persistence owns the EF model and migrations. Pass cancellation through controllers, Service and Persistence. Require explicit endpoint policies. No Common source references, copied infrastructure, local feeds, secrets, production test auth, issuers or signing material.

Use centrally pinned published packages. Run bash scripts/verify-template.sh (or scripts/verify-template.ps1); verify clean-cache origins, generated names, tests and images. Bootstrap locks only for initial creation or deliberate dependency changes. Report blocked checks. Never provision, publish, tag, push or deploy without authorization.
