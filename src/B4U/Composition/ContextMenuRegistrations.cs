using B4U.Services;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using Splat;

namespace B4U.Composition;

public static class ContextMenuRegistrations
{
    public static void Register()
    {
        SplatRegistrations.RegisterLazySingleton<IContextMenuRegistry, ContextMenuRegistry>();
        SplatRegistrations.RegisterLazySingleton<IContextMenuSettingsService, ContextMenuSettingsService>();
        SplatRegistrations.RegisterLazySingleton<IContextMenuComposer, ContextMenuComposer>();
        SplatRegistrations.RegisterLazySingleton<IFileContextMenuService, FileContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IChangelistContextMenuService, ChangelistContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IWorkspaceContextMenuService, WorkspaceContextMenuService>();
        SplatRegistrations.RegisterLazySingleton<IStreamContextMenuService, StreamContextMenuService>();
    }
}
