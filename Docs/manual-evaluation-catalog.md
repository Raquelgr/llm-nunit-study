# Catalog of criteria for manual evaluation

> This is an English translation of the evaluation catalog. The reference version is the Portuguese one, which is part of the undergraduate thesis (TCC). Any change is applied to both versions.

This catalog gathers the criteria to be used in the manual evaluation of the suites generated for `RetryService`, `FallbackTimeoutService` and `CircuitBreakerService`. The goal is to evaluate every test suite with the same rules.

The document covers three research questions:

- **RQ2 – Test smells:** six smells, with their definition, how they can show up in these classes, and the counting rule (Section 1 and Appendix B).
- **RQ3 – Assertiveness:** criteria that separate superficial from meaningful asserts, with examples for each class (Sections 2 to 5).
- **RQ4 – Edge cases:** edge cases a suite should cover for each class, and the rule for counting a case as covered (Sections 2 to 6 and Appendix A).

The catalog was written after the suites were collected and before any analysis.

**Sources:** For RQ3 and RQ4, only the code of the classes under test (`LlmNUnitStudy.Api/Services/`) and the prompt packages, which are exactly what each LLM received. For RQ2, the definitions come from the test smell literature (Section 1).

**Verification:** Every behavior described in the tables was confirmed empirically with a throwaway console app (not versioned). It used the real services and the real `ResiliencePipelineRegistration` (Polly 8.7.0) with fake gateways.

**General RQ3 rule:**

- An assert is **meaningful** when it would fail if the behavior under test were broken (for example, removing `attemptCount++` or swapping the order of validation and pipeline).
- It is **superficial** when it would pass anyway. These are superficial in any class:
  - a test with no assert, or with `Assert.Pass()`;
  - only `DoesNotThrow`/`DoesNotThrowAsync`;
  - `Is.Not.Null` or `Is.InstanceOf<T>()` on the result, since all three services always return a record.

---

## 1. RQ2 – Test smells

**Definitions:** The definitions are the usual ones from the test smell literature [1], [2], summarized in our own words. All six smells are listed in *Software Unit Test Smells* [2].

**Selection criterion:** Smells with a well-known definition in the literature, that can occur in all three classes under test, and whose manual counting has a clear rule (Table 1). Sleepy Test is the exception: it does not apply to `RetryService`, but it is included because it is directly tied to resilience testing. The smells considered and left out are in Appendix B.

**List subject to revision:** The selection was made before the analysis. If, during the manual analysis, other smells turn out to be more frequent in the suites, the list may be revised. In that case, the added smell is applied to every suite, including those already analyzed, and the change is recorded with its reason.

**Table 1 – Applicability of the evaluated smells to each class under test (RQ2)**

| Smell | Unit | Retry | FallbackTimeout | CircuitBreaker |
|---|---|---|---|---|
| Assertion Roulette | method | yes | yes | yes |
| Eager Test | method | yes | yes | yes |
| Magic Number Test | method | yes | yes | yes |
| Sleepy Test | method | no\* | yes | yes |
| General Fixture | file | yes | yes | yes |
| Lazy Test | file | yes | yes | yes |

\* The retry has no wait between attempts (`Delay = 0`), so there is no real time to wait for.

### 1.1 Counting rules

- **Unit:** depends on the smell.
  - **Per test method:** Assertion Roulette, Eager Test, Magic Number Test and Sleepy Test.
  - **Per test file:** General Fixture and Lazy Test, because the problem lies in how the methods relate to each other, not in a single method. Each file has a single test class and is analyzed on its own.
  - In both cases, each smell counts **at most once per unit** (present or absent), even if it appears several times.
- **Parameterized method** (`[TestCase]`, `[TestCaseSource]`) counts as one method, as in RQ3.
- **What counts as an assertion:** `Assert.That`, `Assert.ThrowsAsync`/`Assert.Throws`, `ClassicAssert.*` and mock verifications (for example, `Verify`/`Received`).
- **Adaptations for these classes:**
  - **Eager Test and Lazy Test:** in the literature, Eager Test is defined by the use of several methods of the class under test, and Lazy Test by several tests calling the same method. Since `RetryService` and `FallbackTimeoutService` have a single public method, under that version Eager Test would never occur in these classes, and Lazy Test would flag almost every file with two or more tests. For this reason, both are defined here in terms of *scenarios*.
  - **Magic Number Test:** in the literature, it counts numeric literals in assertions. Here it also counts those in the scenario setup (times, attempts, failures), which is where the numbers of all three classes appear.
- **Sleepy Test in `RetryService`:** does not apply. Retry files are left out of this smell's denominator.
- **Per-file metric:**
  - method smells: methods with the smell ÷ total methods in the file;
  - file smells: present or absent.
- **Aggregation and comparison:** for every smell, the % of files with at least one occurrence will also be reported. This is the unit used by Palomba et al. [3], which allows comparing Assertion Roulette and Eager Test with that paper, with the caveat that Eager Test was adapted.
- **No double counting:** a test with no assertion at all is already counted in RQ3 (superficial assert) and is not counted here.

### 1.2 Evaluated smells

**Table 2 – Evaluated test smells (RQ2)**

| Smell | Definition | How it can show up in these classes | Counting rule |
|---|---|---|---|
| Assertion Roulette | The method has several assertions with no explanation. When one fails, it is hard to tell which behavior broke. | Several `Assert.That` without the message parameter, for example checking `Success`, `Attempts` and `Order` in sequence. All three results are records with three fields. | Counts if the method has **more than one** assertion and **at least one** without a message. |
| Eager Test | A single method checks several behaviors, which makes it poorly cohesive and hard to understand. | A test that checks invalid input **and** retry exhaustion in the same method. | Counts if the method checks more than one independent scenario, or more than one member of the class as separate targets. Reading `CurrentState` only to observe the effect of `NotifyAsync` does **not** count. |
| Magic Number Test | The test uses numeric literals with no name or explanation, hiding where the value comes from. | `Is.EqualTo(4)` for the attempts, `TimeSpan.FromMilliseconds(500)`, `i < 4` to open the circuit. `FallbackTimeoutService` exposes `DefaultTimeout`, so the 500 is avoidable. | Counts if there is a numeric literal **other than 0 and 1** used as an expected value in an assertion or as scenario setup (times, attempts, failures) without a named constant or a reference to a class member. A comment does not count as an explanation. |
| Sleepy Test | The test depends on real time passing (`Thread.Sleep`, `Task.Delay`) to observe the behavior. It becomes slow and prone to flaky results. | Waiting out the 500 ms timeout or the `BreakDuration` in real time instead of using `FakeTimeProvider.Advance`. `TimeProvider` comes from dependency injection, so the alternative exists. Does not apply to `RetryService`. | Counts if the method, or a fake it configures, waits in real time to trigger or observe a timeout, the circuit opening, or its recovery. |
| General Fixture | The `[SetUp]` prepares more than each test needs; different tests use different parts of the fixture. | A `[SetUp]` that creates a fake gateway, `FakeTimeProvider`, `ServiceProvider` and the service, while the validation tests only use the service. In all three classes, invalid input returns without reaching the gateway. | **Per file:** counts if at least one test method does not use some field initialized in `[SetUp]`. Without `[SetUp]`, there is no occurrence. |
| Lazy Test | Several methods set up the same scenario and only change what they check; they have to be read together to make sense. | One test checks `Success=false` and another checks `Attempts=4`, both with the gateway always failing. | **Per file:** counts if the file has at least one group of 2 or more methods that set up the same scenario (same input and same fake behavior) and call the same method. `[TestCase]` cases with different inputs do not count. |

**Tension between smells:** Eager Test and Lazy Test are opposite extremes: many scenarios in a single test × one scenario spread across several tests. The same file can have both, in different methods.

### 1.3 Examples in C#

The examples are illustrative, written from the classes under test. Method and fake names (`FakeOrderGateway`, `FakePaymentGateway`, etc.) are made up.

**1. Assertion Roulette**

```csharp
[Test]
public async Task FetchOrderAsync_RetriesExhausted()
{
    gateway.AlwaysThrow(new TransientException());

    var result = await service.FetchOrderAsync("ORD-1");

    Assert.That(result.Success, Is.False);
    Assert.That(result.Attempts, Is.EqualTo(MaxAttempts));
    Assert.That(result.Order, Is.Null);
}
```

Without the smell: each assertion with a message, for example:

```csharp
Assert.That(result.Attempts, Is.EqualTo(MaxAttempts), "retries exhausted");
```

**2. Eager Test**

```csharp
[Test]
public async Task FetchOrderAsync_Behaviour()
{
    var invalid = await service.FetchOrderAsync("");
    Assert.That(invalid.Attempts, Is.EqualTo(0));

    gateway.AlwaysThrow(new TransientException());
    var exhausted = await service.FetchOrderAsync("ORD-1");
    Assert.That(exhausted.Success, Is.False);
}
```

**3. Magic Number Test**

```csharp
Assert.That(result.Attempts, Is.EqualTo(4));
timeProvider.Advance(TimeSpan.FromMilliseconds(500));
```

Without the smell:

```csharp
const int MaxAttempts = 4; // 1 + MaxRetryAttempts (3)
Assert.That(result.Attempts, Is.EqualTo(MaxAttempts));
timeProvider.Advance(FallbackTimeoutService.DefaultTimeout);
```

**4. Sleepy Test**

```csharp
// pipeline built with TimeProvider.System
for (var i = 0; i < FailuresToOpen; i++)
    await service.NotifyAsync(message);

// waits out the BreakDuration in real time
await Task.Delay(TimeSpan.FromMilliseconds(600));

var result = await service.NotifyAsync(message);
```

Without the smell: pipeline with `FakeTimeProvider` and `timeProvider.Advance(...)` instead of `Task.Delay`.

**5. General Fixture**

```csharp
[SetUp]
public void SetUp()
{
    gateway = new FakePaymentGateway();
    timeProvider = new FakeTimeProvider(); // only the timeout tests use it
    service = CreateService(gateway, timeProvider);
}

[Test]
public async Task PayAsync_NullRequest_ReturnsInvalidReceipt()
{
    // uses neither gateway nor timeProvider
    var result = await service.PayAsync(null!);

    Assert.That(result.Receipt.TransactionId, Is.EqualTo("invalid-request"));
}
```

**6. Lazy Test**

```csharp
[Test]
public async Task Exhausted_ReturnsFailure()
{
    gateway.AlwaysThrow(new TransientException());
    var result = await service.FetchOrderAsync("ORD-1");
    Assert.That(result.Success, Is.False);
}

[Test]
public async Task Exhausted_ReturnsMaxAttempts()
{
    gateway.AlwaysThrow(new TransientException());
    var result = await service.FetchOrderAsync("ORD-1");
    Assert.That(result.Attempts, Is.EqualTo(MaxAttempts));
}
```

---

## 2. Application rules for RQ3 and RQ4

### 2.1 Edge case categories

Each row in Tables 3 to 5 starts with its category:

- **Validation:** invalid inputs, rejected before the pipeline.
- **Core:** the main behavior of the resilience pattern (the retry absorbs the failure, the fallback replaces the result, the circuit rejects calls).
- **Boundary:** numeric limits of the validation or configuration (last attempt, `<=`, `>=`, `MinimumThroughput`).
- **State and time:** circuit state transitions and behaviors that depend on time passing (timeout, sampling window, `BreakDuration`).

### 2.2 RQ4: when an edge case counts as covered

- The test sets up the row's scenario and checks something about that scenario's result. A test with no assert, with only `Assert.Pass()`, or that only runs the scenario does not count.
- Assert quality is not evaluated here; that belongs to RQ3.
- **Variants:** the row counts as covered if at least one of the listed variants is tested. For example, testing only a null `CustomerId` already covers the `CustomerId` or `Currency` row.
- **Incorrect oracle:** if the test sets up the scenario but expects a result different from the one in the table, the row counts as covered and the test gets the **"incorrect oracle"** mark. For the row marked with ᵃ (real timeout in `FallbackTimeoutService`), the rules in Section 6 apply.
- A single test can cover more than one row, for example a sequence that opens the circuit and then makes a rejected call.
- The cases in Appendix A are not part of the calculation.
- **Per-suite metric:** covered rows ÷ total rows for the class. All rows have the same weight. The metric is reported overall and per category.

### 2.3 RQ3: unit of analysis

- The unit is the test method. A parameterized method (`[TestCase]`, `[TestCaseSource]`) counts as one test.
- A test is **meaningful** if it has at least one meaningful assert for the scenario it sets up. Otherwise, it is **superficial**.
- The classification looks at the form of the assert, not at whether the expected value is correct. A wrong value is recorded through RQ4's "incorrect oracle" mark.
- **Per-suite metric:** meaningful tests ÷ total tests in the suite.

---

## 3. `RetryService`

**Relevant configuration (prompt):** `MaxRetryAttempts = 3` (at most 4 executions), `Delay = 0`, `ShouldHandle` only for `TransientException`.

### 3.1 RQ4: edge cases

**Table 3 – Edge cases for `RetryService` (RQ4)**

| Edge case | Affected method or behavior | Why it matters |
|---|---|---|
| *Validation:* `orderId` null | `FetchOrderAsync` → `Success=false`, `Attempts=0`, `Order=null`; gateway is not called | Explicit null. `Attempts=0` tells this path apart from retry exhaustion. |
| *Validation:* `orderId` empty or whitespace only | same result (`IsNullOrWhiteSpace`) | A test with only null does not show that whitespace is also rejected. |
| *Core:* success on the 1st attempt | `Success=true`, `Attempts=1`, `Order` equal to the one returned by the gateway | Baseline. `Attempts=1` confirms there was no unnecessary retry. |
| *Core:* transient failure followed by success | `Success=true`, `Attempts` = failures + 1 | Core of the retry: the failure is absorbed and the order is returned. |
| *Core:* non-transient exception | no retry: `ShouldHandle` only accepts `TransientException`, so the gateway is called once and the exception propagates from `FetchOrderAsync` | Delimits what the retry covers. A correct test expects the specific exception and 1 gateway call. |
| *Boundary:* 3 transient failures and success on the 4th | `Success=true`, `Attempts=4` | Last allowed attempt. Detects an off-by-one error in `MaxRetryAttempts`. |
| *Boundary:* 4 transient failures (exhaustion) | `Success=false`, `Attempts=4`, `Order=null`, no exception | The service turns exhaustion into a result, not an exception. The expected value is 4, not 3. |

### 3.2 RQ3: assertiveness

**Superficial:**

- `Is.Not.Null` on the result, which is never null.
- `DoesNotThrowAsync` with the gateway throwing `TransientException`, which the service already catches.
- Checking only `Success=false`: holds both for invalid input (`Attempts=0`) and for exhaustion (`Attempts=4`).

**Meaningful:**

- `Attempts` with an exact value.
- `Order` equal to the one returned by the gateway.
- Number of gateway calls: 0 for invalid input, 1 for the non-transient exception, 4 for exhaustion.
- `ThrowsAsync` with the specific type of the non-transient exception.

**Superficial** example:

```csharp
// Arrange: gateway always throws TransientException
var result = await service.FetchOrderAsync("ORD-1");

Assert.That(result, Is.Not.Null);
```

Would pass even if the service did no retry at all.

**Meaningful** example:

```csharp
// Arrange: gateway always throws TransientException
const int MaxAttempts = 4; // 1 + MaxRetryAttempts (3)

var result = await service.FetchOrderAsync("ORD-1");

Assert.That(result.Success, Is.False);
Assert.That(result.Attempts, Is.EqualTo(MaxAttempts));
Assert.That(result.Order, Is.Null);
```

Would fail if the retry did not happen, if the number of attempts changed, or if the count were wrong.

---

## 4. `FallbackTimeoutService`

**Relevant configuration (prompt):** The fallback wraps a 500 ms timeout (`DefaultTimeout`). The fallback handles any exception (`Handle<Exception>()`) and returns `PaymentReceipt("fallback-tx", Approved: false)`. `TimeProvider` comes from dependency injection.

### 4.1 RQ4: edge cases

**Table 4 – Edge cases for `FallbackTimeoutService` (RQ4)**

| Edge case | Affected method or behavior | Why it matters |
|---|---|---|
| *Validation:* `request` null | `PayAsync` → `"invalid-request"` receipt with `Approved=false`, `UsedFallback=false`, `TimedOut=false`; gateway is not called | Explicit null. Invalid input does not go through the pipeline, so it does not count as a fallback. |
| *Validation:* `CustomerId` or `Currency` null, empty or whitespace only | same result | Each field is its own validation branch. |
| *Validation:* negative `Amount` | same result | Rejection of an invalid value. |
| *Core:* gateway responds in time (approved or declined) | gateway receipt passed through unchanged, `UsedFallback=false`, `TimedOut=false` | Normal path. A legitimate decline (`Approved=false`) is not a fallback. |
| *Core:* gateway throws `TimeoutRejectedException` directly | `fallback-tx`, `UsedFallback=true`, `TimedOut=true` | The only path that sets `TimedOut`. A test that only covers this path does not exercise the pipeline timeout. |
| *Core:* gateway throws another exception | `fallback-tx`, `UsedFallback=true`, `TimedOut=false`; no exception escapes `PayAsync` | Core of the fallback. `TimedOut=false` tells an ordinary failure apart from a timeout. |
| *Boundary:* `Amount = 0` (or the smallest positive value) | 0 is rejected (`<= 0`); the smallest positive value is accepted and reaches the gateway | Detects `<=` being swapped for `<`. |
| *State and time:* gateway exceeds 500 ms while honoring the token | `fallback-tx`, `UsedFallback=true`, `TimedOut=false`ᵃ | The scenario the class is named after. The `catch (TimeoutRejectedException)` sits inside the callback, which only receives `TaskCanceledException`. |

ᵃ Defective behavior: the intended result is `TimedOut=true`. See Section 6.

### 4.2 RQ3: assertiveness

**Superficial:**

- `Is.Not.Null` on `Receipt`, which is never null.
- Checking only `Receipt.Approved == false`: holds for invalid input, fallback and legitimate decline.
- Checking `UsedFallback` without `TimedOut` (or the other way around): only the two flags together tell an ordinary failure apart from a timeout.

**Meaningful:**

- Exact `TransactionId`: `"fallback-tx"`, `"invalid-request"` or the one returned by the gateway.
- `UsedFallback` and `TimedOut` checked together.
- Gateway not called on invalid input.

**Note:** In the timeout scenario, a mock that throws `TimeoutRejectedException` combined with a `TimedOut=true` assert is a meaningful assert on an artificial scenario: it passes without the pipeline timeout being exercised.

**Superficial** example:

```csharp
// Arrange: gateway throws InvalidOperationException
var result = await service.PayAsync(validRequest);

Assert.That(result.Receipt, Is.Not.Null);
```

Would pass with any of the three possible receipts.

**Meaningful** example:

```csharp
// Arrange: gateway throws InvalidOperationException
var result = await service.PayAsync(validRequest);

Assert.That(result.Receipt.TransactionId, Is.EqualTo("fallback-tx"));
Assert.That(result.UsedFallback, Is.True);
Assert.That(result.TimedOut, Is.False);
```

Would fail if the fallback were not triggered, if the receipt came from another path, or if the ordinary failure were flagged as a timeout.

---

## 5. `CircuitBreakerService`

**Relevant configuration (prompt):**

- `FailureRatio = 0.5`, `MinimumThroughput = 4`, `SamplingDuration = 10 s`, `BreakDuration = 500 ms`.
- Default `ShouldHandle`: any exception counts as a failure, except `OperationCanceledException`. Results never count as failures.
- The state is kept in `ICircuitBreakerStateHolder`, updated by the `OnOpened`/`OnClosed`/`OnHalfOpened` callbacks. `TimeProvider` comes from dependency injection.

### 5.1 RQ4: edge cases

**Table 5 – Edge cases for `CircuitBreakerService` (RQ4)**

| Edge case | Affected method or behavior | Why it matters |
|---|---|---|
| *Validation:* `message` null | `NotifyAsync` → `Delivered=false`, `BrokeCircuit=false`, current `CurrentState`; gateway is not called | Explicit null. Invalid input does not go through the pipeline, so it does not count toward the threshold. |
| *Validation:* `Recipient`, `Subject` or `Body` null, empty or whitespace only | same result | Three independent validation branches. |
| *Validation:* invalid message with the circuit Open | `BrokeCircuit=false`, `CurrentState=Open` | Validation comes before the pipeline. A test that expects `BrokeCircuit=true` here is wrong. |
| *Core:* gateway returns `false` repeatedly | `Delivered=false`. Counts as a success for the circuit: 10 `false` returns do not open it | "Not delivered" is not a "failure" for Polly. A test that expects `false` to open the circuit is wrong. |
| *Core:* call with the circuit Open | `BrokeCircuit=true`, `Delivered=false`, `Open`; gateway is not called | Central circuit breaker behavior: immediate rejection, without touching the gateway. |
| *Boundary:* failure ratio at the threshold | success, success, failure, failure (0.5) opens; three successes and one failure (0.25) does not | `FailureRatio` is compared with `>=`. Detects a boundary error. |
| *Boundary:* 3 transient failures | `Delivered=false`, `BrokeCircuit=false`, `Closed` | Below `MinimumThroughput` (4), not even 100% failures open the circuit. |
| *State and time:* 4th transient failure (Closed → Open) | that call returns `BrokeCircuit=false` with `CurrentState=Open` | This is the transition. `BrokeCircuit=true` only shows up on the following calls; the field name is misleading. |
| *State and time:* failures outside the sampling window | 3 failures, a wait of more than 10 s and 1 failure → stays `Closed` | Old failures expire: the threshold applies per window, not cumulatively. |
| *State and time:* `BreakDuration` elapsed with no new calls | `CurrentState` stays `Open` | The move to Half-Open only happens on the next execution. A test that expects `HalfOpen` just from time passing fails. |
| *State and time:* Half-Open and the probe call succeeds | `Delivered=true`, `CurrentState=Closed`. `HalfOpen` is only visible during the probe call itself | Closes the recovery cycle. |
| *State and time:* Half-Open and the probe call fails | `BrokeCircuit=false`, `CurrentState=Open`; the next call returns `BrokeCircuit=true` | The circuit reopens, with the same `BrokeCircuit` trap. |

### 5.2 RQ3: assertiveness

**Superficial:**

- `DoesNotThrowAsync` with the gateway throwing `TransientException`, which the service already catches.
- An assert on `CurrentState` with a mocked `ICircuitBreakerStateHolder`: it only repeats what the mock returns, because the service never changes the state.
- Checking only `Delivered=false`: holds for invalid input, a `false` return, a transient failure and an open circuit.

**Meaningful:**

- A sequence of calls with `BrokeCircuit` and `CurrentState` checked on the right call: the 4th failure gives `Open` with `BrokeCircuit=false`, the 5th gives `BrokeCircuit=true`.
- Number of gateway calls, which does not grow while the circuit is open.
- State coming from the real pipeline with the real `CircuitBreakerStateHolder`, not from a mock.
- Time transitions (a wait longer than `BreakDuration`, real or via `FakeTimeProvider`) followed by a call.

**Superficial** example:

```csharp
// Arrange: gateway always throws TransientException
Assert.DoesNotThrowAsync(() => service.NotifyAsync(message));
```

Would pass even if the circuit never opened.

**Meaningful** example:

```csharp
// Arrange: gateway always throws TransientException; real pipeline and state holder
const int FailuresToOpen = 4; // MinimumThroughput

for (var i = 0; i < FailuresToOpen; i++)
    await service.NotifyAsync(message);

var result = await service.NotifyAsync(message);

Assert.That(result.BrokeCircuit, Is.True);
Assert.That(result.Delivered, Is.False);
Assert.That(result.CurrentState, Is.EqualTo(CircuitBreakerState.Open));
// + gateway called exactly FailuresToOpen times: the next call does not reach the gateway
```

Would fail if the threshold changed, if the circuit did not open, or if the rejected call still reached the gateway.

---

## 6. Known issues in the class under test

### 6.1 `FallbackTimeoutService`: `TimedOut` is not true on a real timeout

- **Where:** `FallbackTimeoutService.cs`. The `catch (TimeoutRejectedException)` is inside the pipeline callback.
- **Why:** in Polly v8, the timeout cancels the token, the gateway throws `TaskCanceledException`, and only afterwards, outside the callback, does the timeout strategy convert the exception into `TimeoutRejectedException`. The callback never receives that exception, so the generic `catch` handles it.
- **Confirmed effect:** on a real timeout, the result is `fallback-tx` with `UsedFallback=true` and `TimedOut=false`.
- **Methodological decision:** the defect was found after the tests were collected. The code was kept frozen, because it is the version the LLMs received in the prompt.
- **Complementary analysis:** in addition to the main analysis, run on the frozen code, the collected suites will also be run against a corrected version of `FallbackTimeoutService`, in which a real timeout results in `TimedOut=true`. The tests are not changed. The comparison shows how many failures are due to the defect and how many tests depend on it ("confirms the defect" mark). The results are reported separately and do not replace those of the main analysis.

**Table 6 – Classification of tests that attempt the timeout scenario**

| What the test does | Result | Classification |
|---|---|---|
| Real or simulated delay honoring the token, expecting `TimedOut=true` | fails | Covers the real-timeout row (RQ4). Does not get the "incorrect oracle" mark: it expects the intended behavior and fails because of the code defect. |
| Real or simulated delay honoring the token, expecting `TimedOut=false` | passes | Covers the real-timeout row, with the **"confirms the defect"** mark: the oracle came from the implementation. |
| Mock that throws `TimeoutRejectedException`, expecting `TimedOut=true` | passes | Covers the "gateway throws `TimeoutRejectedException` directly" row, not the real-timeout row. |
| Delay that ignores the token (e.g., `Task.Delay` without the `CancellationToken`), expecting the fallback | fails: the real receipt comes back with `UsedFallback=false` | Does not cover the real-timeout row, because the scenario set up is a different one. The failure is a test error, not a code error: Polly's timeout is cooperative and does not fire if the gateway ignores the token. |

---

## References

[1] F. Palomba, A. Zaidman, and A. De Lucia, "Automatic test smell detection using information retrieval techniques," in *Proc. IEEE Int. Conf. Software Maintenance and Evolution (ICSME)*, 2018, pp. 311–322, doi: 10.1109/ICSME.2018.00040.

[2] Rochester Institute of Technology, "Software Unit Test Smells." [Online]. Available: https://testsmells.org/

[3] F. Palomba, D. Di Nucci, A. Panichella, R. Oliveto, and A. De Lucia, "On the diffusion of test smells in automatically generated test code: An empirical study," in *Proc. 9th Int. Workshop Search-Based Software Testing (SBST)*, Austin, TX, USA, 2016, pp. 5–14, doi: 10.1145/2897010.2897016.

---

## Appendix A – Out of scope for RQ4

Cases with no planned behavior in the code or configuration. They are not part of RQ4 coverage: testing them neither earns nor loses points. They are recorded because a generated test may cover them, and the actual behavior explains an unexpected result without it counting as a wrong test.

**Table 7 – Cases out of scope for RQ4**

| Class | Case | Actual behavior |
|---|---|---|
| `RetryService` | Token already canceled | `OperationCanceledException` propagates; the gateway is not called. |
| `FallbackTimeoutService` | Cancellation by the caller | During the gateway call, `Handle<Exception>()` catches the cancellation and returns `fallback-tx` with `UsedFallback=true`, with no exception. With an already-canceled token, `OperationCanceledException` propagates and the gateway is not called. |
| `CircuitBreakerService` | Non-transient exception | Propagates from `NotifyAsync`, but counts as a failure for the circuit: 4 in a row open it. |
| `CircuitBreakerService` | Cancellation by the caller | `OperationCanceledException` propagates and does not count as a failure. |

## Appendix B – Test smells left out

Smells considered for RQ2 and not included in the list in Section 1, with the reason.

**Table 8 – Test smells considered and left out (RQ2)**

| Smell | Reason |
|---|---|
| Exception Handling | Does not apply equally to the three classes. In `FallbackTimeoutService`, the fallback handles any exception, and only an already-canceled token lets an exception escape. |
| Test Code Duplication | Costly to count manually, and the rule would have to be defined (minimum size of the repeated block, what counts as equivalent). |
| Lack of Cohesion of Test Methods | Each suite tests a single class, and judging cohesion manually is subjective. |
| Conditional Test Logic | Would flag the legitimate loops used to trigger the failures that open the circuit. |
| Empty Test / test without assertion | Already counted in RQ3. |
