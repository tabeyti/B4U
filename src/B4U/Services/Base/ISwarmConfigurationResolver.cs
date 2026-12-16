using System.Threading.Tasks;
using B4U.Services.Tools;

namespace B4U.Services.Base;

public interface ISwarmConfigurationResolver
{
    Task<SwarmResolvedConfiguration> RefreshAsync(bool force);
    Task ResetAsync();
}
