using B4U.Perforce.Records;
using System.Threading;
using System.Threading.Tasks;

namespace B4U.Services.Base;

public interface IStreamWorkspaceService
{
    Task<bool> WorkInStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default);
    Task<bool> CreateWorkspaceForStreamAsync(StreamRecord stream, CancellationToken cancellationToken = default);
}
