# Service maintenance

Read README.md, ARCHITECTURE.md and deploy/README.md. Follow .editorconfig and nullable C# 14. Start with Service use cases and unit tests, keep controllers thin and policies explicit, and use EF directly in Service with internal Persistence entities. Propagate cancellation and use EF migrations only; never edit the legacy baseline or applied migrations. No generic repository, Common source references, local feed substitutes, authentication bypasses, production signing material or committed credentials.

Run bash eng/check-source.sh and bash eng/verify.sh. Bootstrap only for initial locks or intentional dependency changes. Review lock hashes and package origins, integration results and image build. Report blocked checks. Do not provision, push, publish or deploy without authorization.
