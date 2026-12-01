using Android.App;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using Cyber_Defense_Game.Helpers;

namespace Cyber_Defense_Game.Android;

[Activity(
    Label = "Cyber_Defense_Game.Android",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@drawable/icon",
    MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode, ScreenOrientation = ScreenOrientation.Landscape)]
public class MainActivity : AvaloniaMainActivity
{
    private const int CameraPermissionRequestCode = 1001;
    private System.Threading.Tasks.TaskCompletionSource<bool>? _cameraPermissionTcs;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Plugin.Scanner.Avalonia.Hosting.Scanner.Init(this);
        CameraHelper.AndroidPermissionRequester = RequestCameraPermissionAsync;
    }

    private System.Threading.Tasks.Task<bool> RequestCameraPermissionAsync()
    {
        if (CheckSelfPermission(global::Android.Manifest.Permission.Camera) == Permission.Granted)
            return System.Threading.Tasks.Task.FromResult(true);

        _cameraPermissionTcs = new System.Threading.Tasks.TaskCompletionSource<bool>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        RequestPermissions(new[] { global::Android.Manifest.Permission.Camera }, CameraPermissionRequestCode);
        return _cameraPermissionTcs.Task;
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);

        if (requestCode == CameraPermissionRequestCode)
        {
            bool granted = grantResults.Length > 0 && grantResults[0] == Permission.Granted;
            _cameraPermissionTcs?.TrySetResult(granted);
        }
    }
}
