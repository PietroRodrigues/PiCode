// Política de aprovação por ação/caminho. A decisão `Ask` exige tool_decision da TUI.
using Contracts.Models;

namespace Core.Abstractions;

public interface IPermissionPolicy
{
    PermissionDecision Decide(IAgentTool tool, string input);
}




