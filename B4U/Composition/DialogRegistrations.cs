using B4U.Services;
using B4U.Services.Base;
using Splat;

namespace B4U.Composition;

public static class DialogRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<IDialogService, DialogService>();
    }
}
