---
name: catalog-unit-testing
description: Create and maintain strict MSTest unit tests for the CatalogConsolidation project, with Moq for isolated dependencies.
---

# Catalog Consolidation Unit Testing

Use this skill whenever implementing or changing a feature that requires unit tests for `CatalogConsolidation`.

## Project rules

- Place tests in `CatalogConsolidation.Tests`.
- Use MSTest attributes and assertions.
- Add `Moq` as a test dependency only when mocking is needed.
- Test project or product code may be refactored only when necessary to make a hard dependency testable; do not weaken tests to accommodate it.
- Keep tests deterministic and independent of time, network access, file-system state, SQLite files, and external services.
- Test project folder structure should mirror the product code folder structure.

## Naming and structure

- Name each test class after the class under test with a `Tests` suffix.
- Example: `ProductEntryTests` tests `ProductEntry`; `ProductEntryTests` must not test another class.
- Name test methods `MethodName_StateUnderTest_ExpectedBehavior`.
- Example: `CalculateTotalPrice_ValidInputs_ReturnsCorrectTotal`.
- Give every test a short `Description` or test name context when MSTest supports it, explaining what is tested and the expected outcome.
- Organize constants and reusable fixture values at the beginning of the test class.

## Test values

- Do not use magic strings or unexplained literal values in test bodies.
- Define scenario values as constants or private fields near the top of the test class.
- Use the smallest meaningful boundary values, such as `0`, `1`, `2`, or an empty collection, when testing minimum or boundary behavior.
- Cover real scenarios and edge cases for every public method:
  - valid input
  - null
  - empty
  - malformed
  - negative
  - minimum
  - boundary
  - maximum
  - exceptions
- Include data-driven MSTest cases with `[DataRow]` when the behavior is the same across multiple values.
- Keep one assertion objective per test. Assertions unrelated to the scenario should not be added.

## Mocking

- Mock interfaces and stub external dependencies with Moq.
- Create reusable helper methods in the test class for repeated mock setup.
- Verify interactions only when the interaction is the behavior under test.
- Do not expose or mock internal implementation details unless the code is already designed for testability.

## Assertions and strictness

- Assert the exact expected result or exact exception type.
- Assert no unexpected exception for valid paths.
- Verify relevant mock calls only for the scenario.
- Never change an assertion or implementation expectation merely to make a failing test pass.
- If requirements change and an existing test no longer makes sense, stop and report that to the developer; ask how the behavior should change before editing the test.
- If a class has an unavoidable hard dependency that prevents deterministic isolation, stop and ask for a refactor rather than testing through external resources.

## Test planning workflow

1. Identify the class and every public method to test.
2. Document the happy path, real-world scenario, and edge cases for each method.
3. For each scenario, identify the minimal setup and the single behavior to assert.
4. Create constants or variables for all repeated and scenario-specific values.
5. Mock only interfaces or dependencies used by the class under test.
6. Add strict MSTest tests for success, failure, and boundary cases.
7. Run the smallest relevant test command before the broader solution suite.
