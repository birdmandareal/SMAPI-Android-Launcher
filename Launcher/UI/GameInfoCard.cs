using Android.Content;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using Launcher.Update;
using System;
using Xamarin.Essentials;

namespace Launcher.UI;

public class GameInfoCard : InfoCard
{
    enum UpdateState { Idle, Checking, CanUpdate, Latest }

    readonly TextView _newVersionBadge;
    readonly TextView _latestVersion;
    readonly ViewGroup _actions;
    readonly Button _checkButton;
    UpdateState _state;

    public GameInfoCard(Context context) : base(context)
    {
        var installed = GameApkTool.IsInstalled;

        var status = AddHeader("Launcher & Game");
        SetStatus(status, installed, L10nTool.T("Installed"), L10nTool.T("Missing"));
        _newVersionBadge = AddHeaderBadge(status);
        _newVersionBadge.Text = L10nTool.T("New Version");
        _newVersionBadge.SetTextColor(LauncherTheme.Parse(LauncherTheme.TextOnPrimaryHex));
        if (_newVersionBadge.Background is GradientDrawable badgeBg)
            badgeBg.SetColor(LauncherTheme.Parse(LauncherTheme.UpdateButtonHex));
        _newVersionBadge.Visibility = ViewStates.Gone;

        AddDivider();

        AddRow("Launcher Version", AppInfo.VersionString);
        AddRow("Launcher Build Code", AppInfo.BuildString);
        AddRow("Launcher Build Date", GetLauncherBuildDateText());
        _latestVersion = AddRow("Launcher Latest Version");
        AddRow("Game Version", GameApkTool.CurrentGameVersion.ToString());
        AddRow("Minimum Requirements Version", GameApkTool.SupportMinimumGameVersion.ToString());
        AddRow("Game Source", GetVerifyText(installed));
        if (GameApkTool.ActiveEntry is { } apk)
            AddRow("Game APK", apk.DisplayName);

        var apkActions = new LinearLayout(Context) { Orientation = Orientation.Horizontal };
        apkActions.SetGravity(GravityFlags.CenterHorizontal);
        apkActions.SetPadding(0, UI.Dp(Context, 16), 0, 0);
        apkActions.AddView(CreateActionButton("Manage APKs", (s, e) => LauncherActivity.Instance?.ShowApkManager(), primary: false));
        Content.AddView(apkActions);

        _actions = new ActionFlowRow(Context) { CenterChildren = true };
        _actions.SetPadding(0, UI.Dp(Context, 8), 0, 0);
        _checkButton = CreateActionButton(L10nTool.T("Check Update"), OnClickCheck, primary: false);
        _actions.AddView(_checkButton, new ViewGroup.MarginLayoutParams(
            ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = UI.Dp(Context, 8)
        });
        Content.AddView(_actions);

        SetState(UpdateState.Idle);

        // ไม่มีเน็ต (wifi/mobile ปิด) = ไม่ต้องแสดงปุ่มเลย
        UpdateCheckVisibility();
        if (Connectivity.NetworkAccess == NetworkAccess.Internet)
            OnClickCheck(null, null); // refresh check every time
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        // ไม่ใช้ Connectivity.ConnectivityChanged: Essentials 1.7.7 ลงทะเบียน receiver
        // แบบไม่มี flags แล้ว Android 14+ (targetSdk 34+) โยน SecurityException ตอน start
        UpdateCheckVisibility();
    }

    void UpdateCheckVisibility()
    {
        bool online = Connectivity.NetworkAccess == NetworkAccess.Internet;
        _actions.Visibility = online ? ViewStates.Visible : ViewStates.Gone;

        if (!online)
        {
            _latestVersion.Text = "-";
            SetState(UpdateState.Idle);
        }
    }

    async void OnClickCheck(object sender, EventArgs e)
    {
        if (_state == UpdateState.CanUpdate)
        {
            OpenReleasePage();
            return;
        }

        if (_state != UpdateState.Idle)
            return;

        bool manual = sender != null; // auto-check on card creation passes null: stay quiet on failure
        SetState(UpdateState.Checking);
        try
        {
            // shared with the startup update popup; a manual tap asks GitHub again
            var release = await LauncherUpdateChecker.GetLatestAsync(refresh: manual);
            if (release == null)
            {
                // no releases published yet: nothing newer to offer
                _latestVersion.Text = "-";
                SetState(UpdateState.Latest);
                return;
            }

            _latestVersion.Text = release.Version.ToString();
            SetState(release.IsNewerThanInstalled ? UpdateState.CanUpdate : UpdateState.Latest);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Check launcher update failed: " + ex);
            SetState(UpdateState.Idle);
            if (manual)
                Toast.MakeText(Context, "Failed to check update", ToastLength.Short)?.Show();
        }
    }

    void OpenReleasePage() => UpdatePrompt.Open(Context, LauncherUpdateChecker.ReleasesUrl);

    void SetState(UpdateState state)
    {
        _state = state;

        string text, backgroundHex, textHex;
        bool enabled = true;
        switch (state)
        {
            case UpdateState.Checking:
                text = L10nTool.T("Checking…");
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextSecondaryHex;
                enabled = false;
                break;
            case UpdateState.CanUpdate:
                text = L10nTool.T("Download");
                backgroundHex = LauncherTheme.UpdateButtonHex;
                textHex = LauncherTheme.TextOnPrimaryHex;
                break;
            case UpdateState.Latest:
                text = L10nTool.T("Latest");
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextSecondaryHex;
                enabled = false;
                break;
            default:
                text = L10nTool.T("Check Update");
                backgroundHex = LauncherTheme.SurfaceVariantHex;
                textHex = LauncherTheme.TextPrimaryHex;
                break;
        }

        _newVersionBadge.Visibility =
            state == UpdateState.CanUpdate ? ViewStates.Visible : ViewStates.Gone;

        _checkButton.Text = text;
        _checkButton.Enabled = enabled;
        _checkButton.Alpha = enabled ? 1f : 0.6f;
        _checkButton.SetTextColor(LauncherTheme.Parse(textHex));
        _checkButton.Background = UI.CreateRippleDrawable(
            Context, backgroundHex, LauncherTheme.ChipRadiusDp);
    }

    static string GetVerifyText(bool installed)
    {
        if (installed)
            return GameApkTool.IsCustomApk ? "Custom APK" : $"Installed From {GameApkTool.GameInstalledFromStoreName}";

        if (GameApkTool.CurrentPackageInfo != null)
            return $"{GameApkTool.GameInstalledFromStoreName} (incomplete)";

        return "Not found";
    }

    static string GetLauncherBuildDateText()
    {
        var buildTime = DateTimeOffset
            .FromUnixTimeSeconds(long.Parse(AppInfo.BuildString))
            .ToLocalTime();
        return $"{buildTime:HH:mm:ss dd/MM/yyyy} (d/m/y)";
    }
}
