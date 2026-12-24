# Code Formatting

- Follow the repository's .editorconfig.
- Preserve existing C# naming and formatting conventions.
- Run dotnet format after modifying C# code.
- Avoid unrelated formatting changes.
- Keep method signatures on a single line whenever practical.
- Keep method parameters on the same line as the method name.
- Split parameters only when the signature becomes excessively long.

# Use Cases

Before adding or changing a use case, read [Como criar um caso de uso](docs/como-criar-um-caso-de-uso.md). Use the Video Service's `UploadVideo` and `GetVideo` as examples of write and read operations. Follow the [layer dependency rules](docs/estrutura-do-projeto.md) for the service you are editing.

- Keep business rules in `Domain/Entities` and repository contracts in `Domain/Interfaces`. Reuse one repository per business entity. Use `Create` for new entities and `Rehydrate` to restore persisted state.
- Keep EF Core entities, mappers and repositories in `Infrastructure/Persistence/{Entities,Mappers,Repositories}`. Map both directions with `ToEntity` and `ToDomain`. Add a migration when the database schema changes.
- Create one folder per operation in `Application/UseCases/<Entities>/<Operation>/`. Put `<Operation>Command`, `<Operation>Response`, `I<Operation>UseCase` and `<Operation>UseCase` in separate files.
- Return `Task<Result<TResponse>>` from `ExecuteAsync`. Propagate the cancellation token and use `Result<T>` for expected failures. Define external service contracts in `Application/Abstractions` and implement them in `Infrastructure`.
- Register use cases explicitly in `AddApplication()` and infrastructure implementations in `AddInfrastructure(...)`.
- For authenticated Video Service endpoints, inherit from `AuthController` and use its `UserId` for ownership. Inject each use case into its action with `[FromServices]` and use `ToActionResult` to map the result to HTTP.
- When a write requests video processing, save the video and its Outbox message in one transaction. Delete the uploaded object only after a confirmed rejection.
- Mirror the use case folder in the Application test project. Cover success, expected failures and relevant side effects. Run the affected service's solution tests, including architecture tests.
