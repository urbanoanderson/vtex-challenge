# .NET Console Application Guidelines

## Architecture
- Follow the project structure and import flow defined in
  `.github/architecture.md`.
- Prefer small, focused classes with single responsibilities.
- Keep business logic separate from console/UI interaction.
- Depend on abstractions when a component has external dependencies.
- Favor composition over inheritance.

## Async & Performance
- Use async/await for all I/O operations.
- Avoid blocking calls (.Result, .Wait(), Thread.Sleep()).
- Do not optimize prematurely; prioritize clarity first.

## Dependency Injection
- Use Microsoft.Extensions.DependencyInjection for service registration.
- Prefer constructor injection.
- Avoid service locators and static dependencies.
- Use interfaces for dependencies to facilitate mocking and testing.
- Never hardcode dependencies; always inject them.

## Logging & Errors
- Use Microsoft.Extensions.Logging instead of Console.WriteLine for diagnostics.
- Fail fast on unrecoverable startup errors.
- Catch exceptions only when they can be handled meaningfully.
- Never swallow exceptions.

## Configuration
- Store configuration in appsettings.json and environment variables.
- Avoid hardcoded paths, URLs, secrets, and magic values.
- Use strongly typed options where practical.
- Namespaces should reflect the folder structure.

## Code Quality
- Every class and public methods must have Summary documentation comments.
- Write self-explanatory code before adding comments.
- Keep methods short and focused.
- Prefer immutable objects and readonly fields when possible.
- Use meaningful names rather than abbreviations.

## Testing
- Design code to be unit-testable.
- Avoid business logic in Program.cs.
- Make sure any external dependencies are abstracted behind interfaces for mocking (e.g time, database, network, filesystem, etc).
- When creating unit tests for a new feature, follow
  `.github/skills/catalog-unit-testing/SKILL.md`.

## Modern C#
- Enable nullable reference types.
- Use file-scoped namespaces.
- Prefer using the field keyword on properties that would require separate backing fields.
- Prefer collection expressions, pattern matching, and other modern C# features when they improve readability.
- Avoid using `var` and prefer explicit types.
- Avoid omitting brackets for single-line blocks, even in if/else statements.