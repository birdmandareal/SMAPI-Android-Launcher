using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;
using System;

namespace Launcher.UI;

/// <summary>Small themed view factories for programmatic pages (keeps pages free of styling boilerplate).</summary>
internal static class Widgets
{
    public static TextView Text(Context context, string text, float sizeSp, string colorHex, bool title = false)
    {
        var view = new TextView(context) { Text = text };
        view.SetTextSize(ComplexUnitType.Sp, sizeSp);
        view.SetTextColor(LauncherTheme.Parse(colorHex));
        view.SetTypeface(title ? LauncherTheme.TitleTypeface : LauncherTheme.BodyTypeface, TypefaceStyle.Normal);
        view.SetLineSpacing(0, 1.2f);
        return view;
    }

    public static TextView Badge(Context context, string text, string textHex, string backgroundHex)
    {
        var badge = new TextView(context) { Text = text };
        badge.SetTextSize(ComplexUnitType.Sp, 11);
        badge.SetTextColor(LauncherTheme.Parse(textHex));
        badge.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        badge.SetIncludeFontPadding(false);
        badge.SetPadding(UI.Dp(context, 10), UI.Dp(context, 5), UI.Dp(context, 10), UI.Dp(context, 5));
        var background = new GradientDrawable();
        background.SetCornerRadius(UI.Dp(context, 100));
        background.SetColor(LauncherTheme.Parse(backgroundHex));
        badge.Background = background;
        return badge;
    }

    public static Button Button(Context context, string text, bool primary, Action onClick)
    {
        var button = new Button(context) { Text = text };
        button.SetAllCaps(false);
        button.SetTextSize(ComplexUnitType.Sp, 14);
        button.SetTypeface(LauncherTheme.TitleTypeface, TypefaceStyle.Normal);
        button.SetTextColor(LauncherTheme.Parse(primary ? LauncherTheme.TextOnPrimaryHex : LauncherTheme.TextPrimaryHex));
        button.SetMinWidth(UI.Dp(context, 64));
        button.SetMinimumWidth(UI.Dp(context, 64));
        button.SetMinHeight(UI.Dp(context, 40));
        button.SetMinimumHeight(UI.Dp(context, 40));
        button.StateListAnimator = null;
        button.SetPadding(UI.Dp(context, 14), 0, UI.Dp(context, 14), 0);
        button.Background = UI.CreateRippleDrawable(context,
            primary ? LauncherTheme.PrimaryHex : LauncherTheme.SurfaceVariantHex, LauncherTheme.ChipRadiusDp);
        button.Click += (s, e) => onClick();
        return button;
    }

    /// <summary>Full-width child of a vertical LinearLayout, with dp margins.</summary>
    public static LinearLayout.LayoutParams FullWidth(Context context, int top = 0, int bottom = 0) =>
        new(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)
        {
            TopMargin = UI.Dp(context, top),
            BottomMargin = UI.Dp(context, bottom),
        };

    /// <summary>Wrap-content child of a horizontal LinearLayout, with a dp left margin.</summary>
    public static LinearLayout.LayoutParams Inline(Context context, int left = 0) =>
        new(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent)
        {
            LeftMargin = UI.Dp(context, left),
        };

    /// <summary>Takes the remaining width in a horizontal LinearLayout.</summary>
    public static LinearLayout.LayoutParams Fill() =>
        new(0, ViewGroup.LayoutParams.WrapContent, 1f);
}
