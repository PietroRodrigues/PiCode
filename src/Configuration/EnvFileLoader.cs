// Carrega o .env mais próximo sem sobrescrever variáveis já definidas no processo.
using Contracts.Constants;

namespace Harness.Configuration;

public static class EnvFileLoader
{
    public static void Load()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                var path = Path.Combine(directory.FullName, Constants.Paths.EnvFileName);
                if (File.Exists(path))
                {
                    Apply(path);
                    return;
                }

                directory = directory.Parent;
            }
        }
    }

    private static void Apply(string path)
    {
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(Constants.Env.CommentPrefix))
            {
                continue;
            }

            var separator = line.IndexOf(Constants.Env.AssignmentSeparator);
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim().Trim(Constants.Env.Quotes);

            // Variáveis já definidas pelo processo têm prioridade sobre o .env.
            if (Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}




