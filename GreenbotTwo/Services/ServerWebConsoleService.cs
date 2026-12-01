using GreenbotTwo.Services.Interfaces;
using Microsoft.Extensions.Logging;

namespace GreenbotTwo.Services;

public class ServerWebConsoleService(ILogger<IServerWebConsole> logger, HttpClient client) : IServerWebConsole
{
    public async Task<Result<string>> SendCommand(string command)
    {
        throw new NotImplementedException();
    }
}