namespace LlmNUnitStudy.Api.Services.CircuitBreaker;

public interface ICircuitBreakerStateHolder
{
    CircuitBreakerState CurrentState { get; }

    void SetState(CircuitBreakerState state);
}

public class CircuitBreakerStateHolder : ICircuitBreakerStateHolder
{
    private int currentStateBacking = (int)CircuitBreakerState.Closed;

    public CircuitBreakerState CurrentState => (CircuitBreakerState)Volatile.Read(ref currentStateBacking);

    public void SetState(CircuitBreakerState state) => Interlocked.Exchange(ref currentStateBacking, (int)state);
}
