using System.Drawing;
using System.Windows;
using System.Windows.Threading;
using RestWell.Core;
using RestWell.ViewModels;
using Forms = System.Windows.Forms;

namespace RestWell.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Icon _ownedIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _pause;
    private readonly Forms.ToolStripMenuItem _cancel;
    private readonly CountdownEngine _engine;
    private readonly MainViewModel _viewModel;
    private readonly Dispatcher _dispatcher;
    private bool _hintShown;

    public TrayService(CountdownEngine engine, MainViewModel viewModel, Dispatcher dispatcher, Action show, Action exit)
    {
        _engine = engine;
        _viewModel = viewModel;
        _dispatcher = dispatcher;
        _menu = new();
        _menu.Items.Add("打开 RestWell", null, (_, _) => dispatcher.Invoke(show));
        _pause = new("暂停计时", null, (_, _) => dispatcher.Invoke(() => viewModel.PauseCommand.Execute(null)));
        _cancel = new("结束本轮", null, (_, _) => dispatcher.Invoke(() => viewModel.CancelCommand.Execute(null)));
        _menu.Items.Add(_pause);
        _menu.Items.Add(_cancel);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("退出应用", null, (_, _) => dispatcher.Invoke(exit));
        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/RestWell.ico"))!.Stream;
        using var sourceIcon = new Icon(stream);
        _ownedIcon = (Icon)sourceIcon.Clone();
        _icon = new() { Icon = _ownedIcon, Text = "RestWell · 准备就绪", ContextMenuStrip = _menu, Visible = true };
        _icon.DoubleClick += (_, _) => dispatcher.Invoke(show);
        engine.Changed += OnChanged;
        OnChanged(this, EventArgs.Empty);
    }

    public void ShowBackgroundHint()
    {
        if (_hintShown) return;
        _hintShown = true;
        _icon.ShowBalloonTip(4000, "RestWell 继续在后台运行", "双击托盘图标可打开窗口；右键选择“退出应用”可彻底退出。", Forms.ToolTipIcon.Info);
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (!_dispatcher.CheckAccess()) { _dispatcher.BeginInvoke(() => OnChanged(sender, e)); return; }
        _icon.Text = _viewModel.TrayText.Length > 63 ? _viewModel.TrayText[..63] : _viewModel.TrayText;
        _pause.Enabled = _viewModel.IsWorking;
        _pause.Text = _viewModel.PauseLabel;
        _cancel.Enabled = !_viewModel.IsIdle;
    }

    public void Dispose()
    {
        _engine.Changed -= OnChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _ownedIcon.Dispose();
    }
}
