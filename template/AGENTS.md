# Service maintenance

Read README.md and the architecture guide. Keep HTTP and composition in API, decisions and contracts in BL, persistence in DL. Do not add domain rules to Common. Use the published Common packages. Keep identity provider responsibilities external and anonymous access explicit. Never log tokens or secrets.

Change an endpoint with corresponding unit and integration tests. Apply schema changes as separate release operations. Verify with bash eng/verify.sh against disposable PostgreSQL as documented. Do not push, publish or deploy without explicit approval.
