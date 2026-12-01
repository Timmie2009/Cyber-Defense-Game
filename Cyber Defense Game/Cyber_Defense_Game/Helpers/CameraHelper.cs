using System;
using System.Threading.Tasks;

namespace Cyber_Defense_Game.Helpers;

public static class CameraHelper
{
    public static Func<Task<bool>>? AndroidPermissionRequester { get; set; }

    public static Task<bool> RequestCameraPermissionAsync()
    {
        if (OperatingSystem.IsAndroid())
            return AndroidPermissionRequester?.Invoke() ?? Task.FromResult(true);

        return Task.FromResult(true);
    }
}
