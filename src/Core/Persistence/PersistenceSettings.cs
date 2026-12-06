// Configurações de persistência para o Core.
namespace Core.Persistence;

/// <summary>Configurações do repositório de sessões.</summary>
public sealed class PersistenceSettings
{
    /// <summary>Diretório base para armazenamento (ex.: .picode/sessions).</summary>
    public string Directory { get; set; } = "";
}



