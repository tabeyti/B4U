using B4U.Models.Pending;
using System.Threading.Tasks;

namespace B4U.Services.Base;

public interface IPendingDataRefreshService
{
    Task<PendingRefreshWork> FetchPendingRefreshWorkAsync(string userToLoad, bool isViewingOtherUser, string selectedUser);
}
