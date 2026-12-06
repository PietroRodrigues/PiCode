// Source generator context para serialização AOT/Trim-safe dos modelos de sessão.
// Temporariamente desabilitado devido a bug no JsonSourceGenerator com tipos polimórficos.
// Usar JsonSerializerOptions padrão com JsonPolymorphic attribute.
using System.Text.Json;
using System.Text.Json.Serialization;
using Contracts.Models;

namespace Contracts.Serialization;

/// <summary>Opções de serialização padrão para os modelos de sessão.</summary>
public static class SessionJsonOptions
{
    public static readonly JsonSerializerOptions Default = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
}



