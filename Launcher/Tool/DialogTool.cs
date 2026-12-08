using Google.Android.Material.Dialog;
using System;
using Xamarin.Essentials;

namespace Launcher.Tool;

internal class DialogTool
{
    internal static void Show(string title, string msg,
        string buttonOKName = null,
        string buttonCancelName = null,
        Action onClickYes = null, Action onClickCancel = null)
    {
        buttonOKName ??= L10nTool.T("OK");
        buttonCancelName ??= L10nTool.T("Cancel");
        TaskTool.RunMainThread(() =>
        {
            // MaterialAlertDialogBuilder เพื่อให้ dialog ใช้สีพื้นตามธีม launcher
            var builder = new MaterialAlertDialogBuilder(ActivityTool.CurrentActivity);
            builder.SetPositiveButton(buttonOKName, (sender, e) =>
            {
                onClickYes?.Invoke();
            });

            if (onClickCancel != null)
            {
                builder.SetNegativeButton(buttonCancelName, (sender, e) =>
                {
                    onClickCancel();
                });
            }

            builder.SetMessage(msg);
            builder.SetTitle(title);

            var dialog = builder.Create();
            dialog.Show();
        });
    }

    /// <summary>Text prompt (e.g. describing an imported APK). Multiline for longer notes.</summary>
    internal static void ShowTextInput(string title, string msg, string initialText,
        Action<string> onSave, Action onCancel = null, string saveText = "Save", bool multiline = false)
    {
        TaskTool.RunMainThread(() =>
        {
            var activity = ActivityTool.CurrentActivity;
            var input = new Android.Widget.EditText(activity)
            {
                Text = initialText ?? "",
                InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextFlagCapSentences
                    | (multiline ? Android.Text.InputTypes.TextFlagMultiLine : 0),
            };
            if (multiline)
            {
                input.SetMinLines(3);
                input.SetMaxLines(8);
                input.Gravity = Android.Views.GravityFlags.Top | Android.Views.GravityFlags.Start;
            }
            else
            {
                input.SetSingleLine(true);
                input.SetSelectAllOnFocus(true);
            }
            input.SetTextColor(Launcher.UI.LauncherTheme.Parse(Launcher.UI.LauncherTheme.TextPrimaryHex));

            var container = new Android.Widget.FrameLayout(activity);
            int pad = Launcher.UI.UI.Dp(activity, 20);
            container.SetPadding(pad, Launcher.UI.UI.Dp(activity, 8), pad, 0);
            container.AddView(input);

            new MaterialAlertDialogBuilder(activity)
                .SetTitle(title)
                .SetMessage(msg)
                .SetView(container)
                .SetPositiveButton(saveText, (s, e) => onSave?.Invoke(input.Text))
                .SetNegativeButton("Cancel", (s, e) => onCancel?.Invoke())
                .SetOnCancelListener(new CancelListener(onCancel))
                .Show();

            input.RequestFocus();
        });
    }

    sealed class CancelListener : Java.Lang.Object, Android.Content.IDialogInterfaceOnCancelListener
    {
        readonly Action _onCancel;
        public CancelListener(Action onCancel) => _onCancel = onCancel;
        public void OnCancel(Android.Content.IDialogInterface dialog) => _onCancel?.Invoke();
    }
}
