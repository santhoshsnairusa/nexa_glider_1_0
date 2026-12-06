# NexaService API Agent Rules

- Execute one approved phase/task at a time.
- Use .NET 10, ASP.NET Core, EF Core, PostgreSQL, and xUnit.
- Follow Clean Architecture: Api -> Application -> Domain; Infrastructure implements Application/Domain contracts.
- Keep Auth and Apps modules independent; never access another module's DbContext.
- Keep controllers thin; place rules in Application/Domain and persistence in Infrastructure.
- Preserve existing API contracts, IDs, bcrypt passwords, refresh-token records, and database records.
- Do not change production schemas or data without explicit approval.
- Do not delete Next.js APIs until migration verification and approval.
- Update AI-STATUS.md after each completed task.
- For every new or changed project, module, workflow, permission, validation rule, or public API, update the corresponding help documentation and registry metadata in the same delivery. Reuse existing topics, verify contextual links, and record documentation status in AI-STATUS.md.
- Exclude node_modules, generated files, build outputs, logs, and unrelated files.
