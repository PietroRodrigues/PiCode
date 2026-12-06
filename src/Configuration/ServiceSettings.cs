// Configuração do serviço local NDJSON (loopback). Porta 0 usa porta efêmera;
// o endpoint em disco registra host, porta e token da instância viva.
using Contracts.Constants;

namespace Harness.Configuration;

public sealed class ServiceSettings
{
    public string Host { get; set; } = Constants.Defaults.ServiceHost;

    public int Port { get; set; } = Constants.Defaults.ServicePort;

    public string EndpointFile { get; set; } = Path.Combine(
        Constants.Paths.HarnessFolderName,
        Constants.Paths.RuntimeFolderName,
        Constants.Paths.ServiceEndpointFileName);

    /// <summary>Workspace resolvido do processo; registrado no endpoint.</summary>
    public string Workspace { get; private set; } = string.Empty;

    /// <summary>Caminho absoluto do endpoint, resolvido contra o workspace.</summary>
    public string EndpointPath { get; private set; } = string.Empty;

    public void ResolveEndpointPath(string workspace)
    {
        Workspace = workspace;
        var configured = string.IsNullOrWhiteSpace(EndpointFile)
            ? Path.Combine(
                Constants.Paths.HarnessFolderName,
                Constants.Paths.RuntimeFolderName,
                Constants.Paths.ServiceEndpointFileName)
            : EndpointFile;

        EndpointPath = Path.GetFullPath(
            Path.IsPathRooted(configured) ? configured : Path.Combine(workspace, configured));
    }
}




