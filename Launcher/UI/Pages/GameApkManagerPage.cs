using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Text;
using Android.Views;
using Android.Widget;
using Launcher.GameApk;
using Launcher.Tool;
using System;
using System.Collections.Generic;

namespace Launcher.UI.Pages;

/// <summary>
/// Library of imported game APKs: add, describe, take notes, activate, delete, or use the store install.
/// Sub-page opened from the Launcher &amp; Game card (see LauncherActivity.ShowApkManager).
/// </summary>
internal sealed class GameApkManagerPage : LinearLayout
{
    readonly Context _context;
    readonly LinearLayout _body;

    /// <summary>One card in the list; the store install and library entries both map to this.</summary>
    sealed class RowModel
    {
        public string Title;
        public string Detail;
        public string SourceFile;
        public string Notes;
        public string Warning;
        public bool Active;
        public Action OnUse, OnEditDescription, OnEditNotes, OnDelete;
    }

    public GameApkManagerPage(Context context) : base(context)
    {
        _context = context;
        Orientation = Orientation.Vertical;
        SetBackgroundColor(LauncherTheme.Parse(LauncherTheme.BackgroundHex));
        LayoutParameters = new ViewGroup.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent);

        AddView(new PageHeader(context, "Game APKs", ExitToHome), new LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        var scroll = new ScrollView(context);
        _body = new LinearLayout(context) { Orientation = Orientation.Vertical };
        _body.SetPadding(UI.Dp(context, 16), UI.Dp(context, 16), UI.Dp(context, 16), UI.Dp(context, 24));
        scroll.AddView(_body, new ScrollView.LayoutParams(
            ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        AddView(scroll, new LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
    }

    void ExitToHome()
    {
        if (_context is LauncherActivity launcher)
            launcher.NavigateTo(LauncherActivity.HomeId);
    }

    public void Refresh()
    {
        _body.RemoveAllViews();
        var entries = GameApkLibrary.List();
        var activeId = GameApkLibrary.ActiveId;
        var store = GameApkTool.StorePackageInfo;

        _body.AddView(CreateTopBar(entries.Count), Widgets.FullWidth(_context, bottom: 14));

        var rows = new List<RowModel>();
        if (store != null)
            rows.Add(StoreRow(store, activeId));
        foreach (var entry in entries)
            rows.Add(EntryRow(entry, activeId == entry.Id));

        foreach (var row in rows)
            _body.AddView(CreateCard(row), Widgets.FullWidth(_context, bottom: 10));

        if (rows.Count == 0)
            _body.AddView(Widgets.Text(_context,
                "Stardew Valley isn't installed from a store. Tap Add APK and pick a Stardew Valley APK " +
                "(.apk, base + split .apks, or an .apks / .xapk / .apkm bundle). You can also open an APK " +
                "from a file manager and choose this launcher.", 14, LauncherTheme.TextSecondaryHex),
                Widgets.FullWidth(_context, top: 8));
    }

    View CreateTopBar(int entryCount)
    {
        var bar = new LinearLayout(_context) { Orientation = Orientation.Horizontal };
        bar.SetGravity(GravityFlags.CenterVertical);
        string summary = entryCount == 0
            ? "No APKs imported yet."
            : $"{entryCount} APK{(entryCount == 1 ? "" : "s")} · {ByteSize.Format(GameApkLibrary.TotalSizeBytes)}";
        bar.AddView(Widgets.Text(_context, summary, 14, LauncherTheme.TextSecondaryHex), Widgets.Fill());
        bar.AddView(Widgets.Button(_context, "Add APK", primary: true, () =>
        {
            if (_context is Activity activity)
                GameApkImporter.StartPicker(activity);
        }));
        return bar;
    }

    RowModel StoreRow(PackageInfo store, string activeId)
    {
        // the store install is used whenever no valid library entry is active
        bool active = GameApkLibrary.Get(activeId) == null;
        return new RowModel
        {
            Title = $"{GameApkTool.StoreName(store)} install",
            Detail = $"v{store.VersionName} · installed app",
            Active = active,
            OnUse = active ? null : () => Activate(GameApkLibrary.StoreId),
        };
    }

    RowModel EntryRow(GameApkEntry entry, bool active) => new()
    {
        Title = entry.DisplayName,
        Detail = $"v{entry.VersionName} · {ByteSize.Format(entry.SizeBytes)} · {entry.ImportedAtUtc.ToLocalTime():d MMM yyyy}",
        SourceFile = string.IsNullOrWhiteSpace(entry.Description) ? null : entry.SourceFileName,
        Notes = entry.Notes,
        Warning = !entry.IsStardewPackage ? $"Unknown package: {entry.PackageName}"
            : entry.Version < GameApkTool.SupportMinimumGameVersion ? $"Needs Stardew Valley {GameApkTool.SupportMinimumGameVersion}+"
            : null,
        Active = active,
        OnUse = active ? null : () => Activate(entry.Id),
        OnEditDescription = () => EditDescription(entry),
        OnEditNotes = () => EditNotes(entry),
        OnDelete = () => ConfirmDelete(entry),
    };

    View CreateCard(RowModel row)
    {
        var card = new LinearLayout(_context) { Orientation = Orientation.Vertical };
        card.SetPadding(UI.Dp(_context, 16), UI.Dp(_context, 14), UI.Dp(_context, 16), UI.Dp(_context, 12));
        card.Background = LauncherTheme.CreateSurfaceDrawable(_context,
            row.Active ? LauncherTheme.SelectedCardBackgroundHex : LauncherTheme.CardBackgroundHex,
            LauncherTheme.CardRadiusDp, row.Active ? LauncherTheme.AccentHex : null);

        var head = new LinearLayout(_context) { Orientation = Orientation.Horizontal };
        head.SetGravity(GravityFlags.CenterVertical);
        var title = Widgets.Text(_context, row.Title, 16, LauncherTheme.TextPrimaryHex, title: true);
        title.SetMaxLines(2);
        title.Ellipsize = TextUtils.TruncateAt.End;
        head.AddView(title, Widgets.Fill());
        if (row.Active)
            head.AddView(Widgets.Badge(_context, "Active", LauncherTheme.StatusOkTextHex, LauncherTheme.StatusOkBackgroundHex),
                Widgets.Inline(_context, left: 8));
        card.AddView(head);

        card.AddView(Widgets.Text(_context, row.Detail, 13, LauncherTheme.TextSecondaryHex), Widgets.FullWidth(_context, top: 4));

        if (row.SourceFile != null)
        {
            var source = Widgets.Text(_context, row.SourceFile, 12, LauncherTheme.TextSecondaryHex);
            source.SetSingleLine(true);
            source.Ellipsize = TextUtils.TruncateAt.Middle;
            card.AddView(source, Widgets.FullWidth(_context, top: 2));
        }

        if (!string.IsNullOrWhiteSpace(row.Notes))
            card.AddView(CreateNotesBlock(row.Notes), Widgets.FullWidth(_context, top: 8));

        if (row.Warning != null)
            card.AddView(Widgets.Text(_context, "⚠ " + row.Warning, 13, LauncherTheme.WarningTextHex), Widgets.FullWidth(_context, top: 6));

        var actions = CreateActions(row);
        if (actions != null)
            card.AddView(actions, Widgets.FullWidth(_context, top: 10));

        if (row.OnUse != null)
        {
            card.Clickable = true;
            card.Click += (s, e) => row.OnUse();
        }
        return card;
    }

    View CreateNotesBlock(string notes)
    {
        var block = Widgets.Text(_context, notes, 13, LauncherTheme.TextPrimaryHex);
        block.SetMaxLines(6);
        block.Ellipsize = TextUtils.TruncateAt.End;
        block.SetPadding(UI.Dp(_context, 12), UI.Dp(_context, 8), UI.Dp(_context, 12), UI.Dp(_context, 8));
        block.Background = LauncherTheme.CreateSurfaceDrawable(_context, LauncherTheme.SurfaceVariantHex, 10);
        return block;
    }

    View CreateActions(RowModel row)
    {
        var buttons = new List<(string Text, bool Primary, Action OnClick)>();
        if (row.OnEditDescription != null) buttons.Add(("Rename", false, row.OnEditDescription));
        if (row.OnEditNotes != null) buttons.Add(("Notes", false, row.OnEditNotes));
        if (row.OnDelete != null) buttons.Add(("Delete", false, row.OnDelete));
        if (row.OnUse != null) buttons.Add(("Use", true, row.OnUse));
        if (buttons.Count == 0)
            return null;

        var bar = new LinearLayout(_context) { Orientation = Orientation.Horizontal };
        bar.SetGravity(GravityFlags.End);
        foreach (var (text, primary, onClick) in buttons)
            bar.AddView(Widgets.Button(_context, text, primary, onClick), Widgets.Inline(_context, left: 8));
        return bar;
    }

    void Activate(string id)
    {
        GameApkLibrary.SetActive(id);
        GameApkTool.Reload();
        Refresh();
        Toast.MakeText(_context, "Active game changed. Game files are refreshed on the next Play.", ToastLength.Short)?.Show();
    }

    void EditDescription(GameApkEntry entry) =>
        DialogTool.ShowTextInput("Rename", "Short description shown in the list.", entry.Description, text =>
        {
            entry.Description = text?.Trim() ?? "";
            GameApkLibrary.Save(entry);
            Refresh();
        });

    void EditNotes(GameApkEntry entry) =>
        DialogTool.ShowTextInput("Notes", "Anything worth remembering about this APK.", entry.Notes, text =>
        {
            entry.Notes = text?.TrimEnd() ?? "";
            GameApkLibrary.Save(entry);
            Refresh();
        }, multiline: true);

    void ConfirmDelete(GameApkEntry entry)
    {
        bool isActive = GameApkLibrary.ActiveId == entry.Id;
        DialogTool.Show("Delete APK",
            $"Delete \"{entry.DisplayName}\" ({ByteSize.Format(entry.SizeBytes)}) from the launcher?" +
            (isActive ? "\n\nIt's the active APK; the store install will be used instead." : ""),
            buttonOKName: "Delete",
            onClickYes: () =>
            {
                try
                {
                    GameApkLibrary.Delete(entry.Id);
                }
                catch (Exception ex)
                {
                    ErrorDialogTool.Show(ex, "Failed to delete APK");
                }
                GameApkTool.Reload();
                Refresh();
            },
            onClickCancel: () => { });
    }
}
