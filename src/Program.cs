// Composition Root do Harness. Um único PiRuntime atende supervisão da TUI,
// serviço local (--serve) e ponte stdio (--bridge stdio).
using Harness.Configuration;
using Harness.Process;

EnvFileLoader.Load();

var cli = CliArgumentsParser.Parse(args);
var runtime = new PiRuntime(cli);
return await runtime.RunAsync();




