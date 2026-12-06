// Opções de execução de ferramentas usadas pelo Host via DI.
using Contracts.Constants;

namespace Core.Engine;

public sealed record ToolExecutionOptions(
    int DecisionTimeoutSeconds,
    int ExecutionTimeoutSeconds)
{
    public static ToolExecutionOptions Default { get; } = new(
        Constants.Timeouts.DecisionSeconds,
        Constants.Timeouts.ExecutionSeconds);
}




