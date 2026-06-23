# LlmNUnitStudy

Study project supporting an undergraduate thesis (**Monografia em Sistemas de Informação**) at **UFMG** (Universidade Federal de Minas Gerais), advised by **Dr. João Guilherme Maia de Menezes**.

## Research question

Can free-tier Large Language Models generate high-quality NUnit unit tests for C# classes that use resilience patterns? And does the behavioral complexity of the target class influence the quality of the generated tests?

## Purpose

The project is the **object of study** of a comparative research effort that evaluates how well different Large Language Models — **ChatGPT (OpenAI)**, **Gemini (Google)** and **Claude (Anthropic)** — generate **NUnit** unit tests for C# classes.

LLMs are given the service classes in this solution as prompts and must produce NUnit test suites for them. The classes are intentionally designed to be:

- **Deterministic and testable**: behavior is fully controlled by injected dependencies.
- **Free of business noise**: they exist only to exercise resilience policies.
- **Progressive in complexity**: to differentiate LLM performance across simple, intermediate and advanced scenarios.

## Scope

Three service classes built with **Polly v8** (`Polly.Core` 8.x), each targeting a different resilience pattern, in increasing order of complexity:

| # | Service                    | Polly strategy                       | Complexity |
|---|----------------------------|--------------------------------------|------------|
| 1 | `RetryService`             | Retry                                | Low        |
| 2 | `FallbackTimeoutService`   | Fallback + Timeout (composed)        | Medium     |
| 3 | `CircuitBreakerService`    | Circuit Breaker (Closed/Open/HalfOpen)| High       |

Each service depends on a domain-specific gateway interface (`IOrderGateway`, `IPaymentGateway`, `INotificationGateway`) that is trivially mockable with any mocking framework (e.g. NSubstitute, Moq).

## Tech stack

- **.NET 10** (ASP.NET Core Web API, attribute-based controllers)
- **Polly v8** — `Polly.Core`, `Polly.Extensions` (DI integration via `AddResiliencePipeline`)
- **NUnit 4** + **NSubstitute** (test project)
- **OpenAPI / Swagger** for endpoint inspection

## Solution layout

```
LlmNUnitStudy.slnx
├── LlmNUnitStudy.Api/        ASP.NET Core Web API (services under study)
│   ├── Controllers/          Thin REST endpoints
│   ├── Services/             Polly-backed service classes (study target).
│   │                         Each service file groups its result record,
│   │                         interface and implementation.
│   ├── Gateways/             Gateway interfaces, DTO records and default
│   │                         (production-stub) implementations — one type
│   │                         per file, grouped by domain
│   ├── Exceptions/           Shared domain exceptions (e.g. TransientException)
│   └── Resilience/           Pipeline registration extension
└── LlmNUnitStudy.Tests/      NUnit project — left empty on purpose;
                              LLMs populate it from prompts
```

## File organization and the experiment prompt

The codebase follows conventional Clean Code / SOLID structure, grouped by responsibility. 
Each **service** file bundles the three tightly-coupled types of its slice (the result record, the service interface and the implementation) because they are cohesive and always travel together. Gateways, DTO records, exceptions and auxiliary types (state holder, enum) each live in their own `.cs` file under the appropriate folder/namespace. Shared concerns, most notably `TransientException`, live in a single canonical location (`Exceptions/`) and are reused across services.

### What goes into each LLM prompt

For every service under study, the experiment prompt bundles the **service file together with its direct dependencies**:

- the service file (e.g. `RetryService.cs`), which already contains the implementation, its interface and its result record,
- the gateway interface and DTO records the service consumes (`IOrderGateway.cs`, `Order.cs`),
- any auxiliary type the service depends on (`ICircuitBreakerStateHolder.cs`, `CircuitBreakerState.cs`, etc.),
- the shared exception (`TransientException.cs`) when referenced,
- the **Polly pipeline configuration** for that service - the relevant block of `Resilience/ResiliencePipelineRegistration.cs`. Each service is a thin wrapper around `pipeline.ExecuteAsync`; without the pipeline configuration (retry count, timeout, circuit-breaker thresholds and state callbacks) the LLM cannot know the expected behavior.

This guarantees the LLM has the full type and behavioral context required to produce compilable, meaningful NUnit tests (relevant to **RQ1 - taxa de compilação e execução**), without forcing an artificially monolithic file structure that would compromise the readability, SOLID adherence and reusability that real-world C# codebases follow. The project under study is therefore **representative of production code**, not contorted to fit the prompt.

Files explicitly **excluded** from the prompt -`Program.cs`, the `Default*Gateway` production stubs and the controllers - are infrastructure wiring; they are not the object of the test-generation task. Pure input-validation tests, which short-circuit before the pipeline runs, are the one case that does not need the pipeline configuration.

## Naming convention

The project follows idiomatic C# naming:

- **Classes / interfaces / records / enums / methods** → `PascalCase` (e.g. `RetryService`, `IOrderGateway`, `FetchOrderAsync`).
- **Fields, parameters and local variables** → `camelCase` (e.g. `orderGateway`, `attemptCount`).

## Running

```bash
dotnet restore
dotnet build LlmNUnitStudy.slnx
dotnet run --project LlmNUnitStudy.Api
```

OpenAPI metadata is available at `/openapi/v1.json` in `Development`.

### Sample request

```http
GET /api/retry/orders/abc
```

The default `IOrderGateway` always throws `TransientException`, so the retry policy will exhaust its 3 retries and return:

```json
{ "success": false, "attempts": 4, "order": null }
```

## Tests

```bash
dotnet test LlmNUnitStudy.Tests
```

The test project is intentionally empty — it is populated by each LLM under evaluation during the experiment.

## Academic context

This repository is part of an undergraduate research project at **UFMG / Sistemas de Informação**. It is not a production-ready application and intentionally avoids real persistence, authentication or business logic so that the LLMs can focus entirely on the resilience behavior of each service.
