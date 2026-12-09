using System;
using System.Collections.Generic;
using System.Text;
using Godot;

#nullable enable

namespace GoDo;

/// <summary>由 GoDoRuntime 在 Debug 构建中自动创建的紧凑只读框架状态面板。</summary>
/// <remarks>
/// 该节点不是业务 Service，也不提供运行时修改能力。业务代码不应自行实例化或依赖它；
/// GoDoRuntime 在 Release 构建中不会创建该节点，手动实例化的 Release 版本也会立即排队释放。
/// </remarks>
public sealed partial class DebuggerOverlay : CanvasLayer
{
#if DEBUG
    private const double RefreshIntervalSeconds = 0.25;
    private const int MaxStoredWarnings = 16;
    private const float DefaultExpandedWidth = 720f;
    private const float DefaultExpandedHeight = 440f;
    private const float MinimumExpandedWidth = 480f;
    private const float MinimumExpandedHeight = 300f;
    private const float ScreenMargin = 12f;
    private const float DragThresholdSquared = 64f;
    private const int MousePointerId = -1;

    private readonly Queue<DebuggerErrorEntry> _recentWarnings = new(MaxStoredWarnings);
    private readonly StringBuilder _textBuilder = new(1024);
    private readonly List<DebuggerPageGroup> _pageGroups = new();
    private readonly Dictionary<TreeItem, IDebugPanel> _pagesByTreeItem = new();
    private OverviewPanels? _overviewPanels;
    private SystemPerformancePanels? _systemPerformancePanels;
    private RuntimeServicePanels? _runtimeServicePanels;
    private RuntimeStatePanels? _runtimeStatePanels;
    private FrameworkPanels? _frameworkPanels;
    private ConsolePanel? _console;
    private PanelContainer? _panel;
    private Control? _header;
    private Button? _toggleButton;
    private Label? _titleLabel;
    private Button? _resetLayoutButton;
    private Control? _body;
    private Tree? _navigationTree;
    private RichTextLabel? _debuggerLabel;
    private Control? _resizeRow;
    private Control? _resizeGrip;
    private IDebugPanel? _selectedPage;
    private float _minimumFpsButtonWidth;
    private double _refreshElapsed;
    private Vector2 _expandedSize = new(DefaultExpandedWidth, DefaultExpandedHeight);
    private Vector2 _collapsedPosition = new(ScreenMargin, ScreenMargin);
    private Vector2 _expandedPosition = new(ScreenMargin, ScreenMargin);
    private Vector2 _pointerStart;
    private Vector2 _panelPositionStart;
    private Vector2 _panelSizeStart;
    private Vector2 _dragTravel;
    private Control? _dragSource;
    private int _dragPointerId;
    private bool _expanded;
    private bool _dragging;
    private bool _resizing;

    internal int ConsoleRenderCount => _console?.ConsoleRenderCount ?? 0;
    internal int ConsoleScrollToBottomCount => _console?.ConsoleScrollToBottomCount ?? 0;
    internal int ConsoleScrollEvaluationCount => _console?.ConsoleScrollEvaluationCount ?? 0;

    /// <summary>展开面板的节点路径。</summary>
    [Export] public NodePath PanelPath { get; set; } = null!;
    /// <summary>处理窗口拖动的标题栏节点路径。</summary>
    [Export] public NodePath HeaderPath { get; set; } = null!;
    /// <summary>折叠状态按钮的节点路径。</summary>
    [Export] public NodePath ToggleButtonPath { get; set; } = null!;
    /// <summary>恢复默认窗口布局按钮的节点路径。</summary>
    [Export] public NodePath ResetLayoutButtonPath { get; set; } = null!;
    /// <summary>展开状态内容区域的节点路径。</summary>
    [Export] public NodePath BodyPath { get; set; } = null!;
    /// <summary>调试摘要标签的节点路径。</summary>
    [Export] public NodePath DebuggerLabelPath { get; set; } = null!;
    /// <summary>展开状态标题的节点路径。</summary>
    [Export] public NodePath TitleLabelPath { get; set; } = null!;
    /// <summary>树状页面导航的节点路径。</summary>
    [Export] public NodePath NavigationTreePath { get; set; } = null!;
    /// <summary>概览仪表盘根节点路径。</summary>
    [Export] public NodePath OverviewDashboardPath { get; set; } = null!;
    /// <summary>系统环境仪表盘根节点路径。</summary>
    [Export] public NodePath SystemDashboardPath { get; set; } = null!;
    /// <summary>性能仪表盘根节点路径。</summary>
    [Export] public NodePath PerformanceDashboardPath { get; set; } = null!;
    /// <summary>Input 仪表盘根节点路径。</summary>
    [Export] public NodePath InputDashboardPath { get; set; } = null!;
    /// <summary>Scheduler 仪表盘根节点路径。</summary>
    [Export] public NodePath SchedulerDashboardPath { get; set; } = null!;
    /// <summary>Audio 仪表盘根节点路径。</summary>
    [Export] public NodePath AudioDashboardPath { get; set; } = null!;
    /// <summary>Scene 仪表盘根节点路径。</summary>
    [Export] public NodePath SceneDashboardPath { get; set; } = null!;
    /// <summary>Resources 仪表盘根节点路径。</summary>
    [Export] public NodePath ResourcesDashboardPath { get; set; } = null!;
    /// <summary>DataTable 仪表盘根节点路径。</summary>
    [Export] public NodePath DataTableDashboardPath { get; set; } = null!;
    /// <summary>NodePool 仪表盘根节点路径。</summary>
    [Export] public NodePath PoolDashboardPath { get; set; } = null!;
    /// <summary>UI 仪表盘根节点路径。</summary>
    [Export] public NodePath UiDashboardPath { get; set; } = null!;
    /// <summary>Procedure 仪表盘根节点路径。</summary>
    [Export] public NodePath ProcedureDashboardPath { get; set; } = null!;
    /// <summary>Services 检查器根节点路径。</summary>
    [Export] public NodePath ServicesDashboardPath { get; set; } = null!;
    /// <summary>Events 检查器根节点路径。</summary>
    [Export] public NodePath EventsDashboardPath { get; set; } = null!;
    /// <summary>控制台工具栏节点路径。</summary>
    [Export] public NodePath ConsoleToolbarPath { get; set; } = null!;
    /// <summary>控制台等级筛选栏节点路径。</summary>
    [Export] public NodePath ConsoleFiltersPath { get; set; } = null!;
    /// <summary>控制台分页栏节点路径。</summary>
    [Export] public NodePath ConsolePaginationPath { get; set; } = null!;
    /// <summary>控制台搜索输入框节点路径。</summary>
    [Export] public NodePath ConsoleSearchPath { get; set; } = null!;
    /// <summary>控制台自动刷新暂停按钮节点路径。</summary>
    [Export] public NodePath PauseConsoleButtonPath { get; set; } = null!;
    /// <summary>复制当前页面文本按钮节点路径。</summary>
    [Export] public NodePath CopyConsoleButtonPath { get; set; } = null!;
    /// <summary>控制台查看更早日志按钮节点路径。</summary>
    [Export] public NodePath OlderConsolePageButtonPath { get; set; } = null!;
    /// <summary>控制台查看更新日志按钮节点路径。</summary>
    [Export] public NodePath NewerConsolePageButtonPath { get; set; } = null!;
    /// <summary>控制台返回最新日志按钮节点路径。</summary>
    [Export] public NodePath LatestConsolePageButtonPath { get; set; } = null!;
    /// <summary>控制台分页状态标签节点路径。</summary>
    [Export] public NodePath ConsolePageStatusPath { get; set; } = null!;
    /// <summary>控制台当前日志文件链接节点路径。</summary>
    [Export] public NodePath ConsoleFileLinkPath { get; set; } = null!;
    /// <summary>窗口缩放操作行节点路径。</summary>
    [Export] public NodePath ResizeRowPath { get; set; } = null!;
    /// <summary>窗口右下角缩放手柄节点路径。</summary>
    [Export] public NodePath ResizeGripPath { get; set; } = null!;

    /// <summary>订阅 ErrorHub 的错误摘要事件。</summary>
    public override void _EnterTree()
    {
        _console ??= new ConsolePanel(this);
        ErrorHub.OnError += _console.OnErrorReported;
    }

    /// <summary>验证场景引用、缓存控件并初始化只读页面与交互。</summary>
    /// <exception cref="InvalidOperationException">Debugger 场景缺少必要的导出节点引用。</exception>
    public override void _Ready()
    {
        _panel = GetNodeOrNull<PanelContainer>(PanelPath);
        _header = GetNodeOrNull<Control>(HeaderPath);
        _toggleButton = GetNodeOrNull<Button>(ToggleButtonPath);
        _resetLayoutButton = GetNodeOrNull<Button>(ResetLayoutButtonPath);
        _body = GetNodeOrNull<Control>(BodyPath);
        _titleLabel = GetNodeOrNull<Label>(TitleLabelPath);
        _navigationTree = GetNodeOrNull<Tree>(NavigationTreePath);
        _debuggerLabel = GetNodeOrNull<RichTextLabel>(DebuggerLabelPath);
        _resizeRow = GetNodeOrNull<Control>(ResizeRowPath);
        _resizeGrip = GetNodeOrNull<Control>(ResizeGripPath);

        if (!IsInstanceValid(_panel) ||
            !IsInstanceValid(_header) ||
            !IsInstanceValid(_toggleButton) ||
            !IsInstanceValid(_resetLayoutButton) ||
            !IsInstanceValid(_body) ||
            !IsInstanceValid(_titleLabel) ||
            !IsInstanceValid(_navigationTree) ||
            !IsInstanceValid(_debuggerLabel) ||
            !IsInstanceValid(_resizeRow) ||
            !IsInstanceValid(_resizeGrip))
        {
            throw new InvalidOperationException("DebuggerOverlay 场景缺少必要的导出节点引用。");
        }

        _minimumFpsButtonWidth = _toggleButton.GetCombinedMinimumSize().X;
        _toggleButton.CustomMinimumSize = new Vector2(
            _minimumFpsButtonWidth,
            _toggleButton.CustomMinimumSize.Y);
        _overviewPanels = new OverviewPanels(this);
        _systemPerformancePanels = new SystemPerformancePanels(this);
        _runtimeServicePanels = new RuntimeServicePanels(this);
        _runtimeStatePanels = new RuntimeStatePanels(this);
        _frameworkPanels = new FrameworkPanels(this);
        _console!.BindControls();
        RegisterPages();
        ConfigureNavigationTree();
        _debuggerLabel.FocusMode = Control.FocusModeEnum.None;
        _overviewPanels.ConnectSignals();
        _systemPerformancePanels.ConnectSignals();
        _runtimeServicePanels.ConnectSignals();
        _frameworkPanels.ConnectSignals();
        _toggleButton.GuiInput += OnToggleButtonGuiInput;
        _resetLayoutButton.Pressed += OnResetLayoutPressed;
        _navigationTree.ItemSelected += OnNavigationItemSelected;
        _console.ConnectSignals();
        _header.GuiInput += OnHeaderGuiInput;
        _resizeGrip.GuiInput += OnResizeGripGuiInput;
        ResetLayout();
        RefreshHealthStatus();
        ApplyExpandedState();
    }

    /// <summary>按固定低频间隔刷新健康状态和当前展开页面。</summary>
    /// <param name="delta">Godot 提供的当前普通帧间隔秒数。</param>
    public override void _Process(double delta)
    {
        _refreshElapsed += delta;
        if (_refreshElapsed < RefreshIntervalSeconds)
            return;

        _refreshElapsed = 0d;
        RefreshHealthStatus();
        ApplyPanelSize();
        if (_expanded)
            RefreshDebugger();
    }

    /// <summary>解除 ErrorHub、控件和输入事件订阅并停止诊断采样。</summary>
    public override void _ExitTree()
    {
        if (_console is not null)
            ErrorHub.OnError -= _console.OnErrorReported;
        if (IsInstanceValid(_toggleButton))
            _toggleButton.GuiInput -= OnToggleButtonGuiInput;
        if (IsInstanceValid(_resetLayoutButton))
            _resetLayoutButton.Pressed -= OnResetLayoutPressed;
        if (IsInstanceValid(_navigationTree))
            _navigationTree.ItemSelected -= OnNavigationItemSelected;
        _console?.Detach();
        if (IsInstanceValid(_header))
            _header.GuiInput -= OnHeaderGuiInput;
        if (IsInstanceValid(_resizeGrip))
            _resizeGrip.GuiInput -= OnResizeGripGuiInput;

        _overviewPanels?.DisconnectSignals();
        _systemPerformancePanels?.DisconnectSignals();
        _runtimeServicePanels?.DisconnectSignals();
        _frameworkPanels?.DisconnectSignals();
        _overviewPanels = null;
        _systemPerformancePanels = null;
        _runtimeServicePanels = null;
        _runtimeStatePanels = null;
        _frameworkPanels = null;

        _panel = null;
        _header = null;
        _toggleButton = null;
        _resetLayoutButton = null;
        _body = null;
        _titleLabel = null;
        _navigationTree = null;
        _debuggerLabel = null;
        _resizeRow = null;
        _resizeGrip = null;
        _selectedPage = null;
        _pageGroups.Clear();
        _pagesByTreeItem.Clear();
    }

    private void ToggleExpanded()
    {
        if (_expanded)
            _expandedPosition = _panel!.Position;
        else
            _collapsedPosition = _panel!.Position;

        _expanded = !_expanded;
        if (!_expanded)
        {
            _console?.ReleaseFocus();
            _frameworkPanels?.StopEventCapture();
        }
        ApplyExpandedState();
        if (_expanded)
            RefreshDebugger(force: true);
    }

    private void ApplyExpandedState()
    {
        if (!IsInstanceValid(_toggleButton) ||
            !IsInstanceValid(_titleLabel) ||
            !IsInstanceValid(_resetLayoutButton) ||
            !IsInstanceValid(_body) ||
            !IsInstanceValid(_resizeRow) ||
            !IsInstanceValid(_resizeGrip))
            return;

        _titleLabel.Visible = _expanded;
        _resetLayoutButton.Visible = _expanded;
        _body.Visible = _expanded;
        _console?.SetVisible(_expanded && IsConsole(_selectedPage));
        _resizeRow.Visible = _expanded;
        _resizeGrip.Visible = _expanded;
        _toggleButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        ApplyPanelSize();
    }

    private void ApplyPanelSize()
    {
        if (!IsInstanceValid(_panel))
            return;

        if (!_expanded)
        {
            _panel.Size = _panel.GetCombinedMinimumSize();
            _collapsedPosition = ClampPanelPosition(_collapsedPosition, _panel.Size);
            _panel.Position = _collapsedPosition;
            return;
        }

        _panel.Size = ClampExpandedSize(_expandedSize);
        _expandedPosition = ClampPanelPosition(_expandedPosition, _panel.Size);
        _panel.Position = _expandedPosition;
    }

    private Vector2 ClampExpandedSize(Vector2 requestedSize)
    {
        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        float availableWidth = Mathf.Max(0f, viewportSize.X - ScreenMargin * 2f);
        float availableHeight = Mathf.Max(0f, viewportSize.Y - ScreenMargin * 2f);
        return new Vector2(
            Mathf.Clamp(requestedSize.X, Mathf.Min(MinimumExpandedWidth, availableWidth), availableWidth),
            Mathf.Clamp(requestedSize.Y, Mathf.Min(MinimumExpandedHeight, availableHeight), availableHeight));
    }

    private Vector2 ClampPanelPosition(Vector2 requestedPosition, Vector2 panelSize)
    {
        Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
        return new Vector2(
            Mathf.Clamp(
                requestedPosition.X,
                ScreenMargin,
                Mathf.Max(ScreenMargin, viewportSize.X - panelSize.X - ScreenMargin)),
            Mathf.Clamp(
                requestedPosition.Y,
                ScreenMargin,
                Mathf.Max(ScreenMargin, viewportSize.Y - panelSize.Y - ScreenMargin)));
    }

    private void OnResetLayoutPressed()
    {
        ResetLayout();
        ApplyPanelSize();
        _console?.RestoreScrollAfterLayout();
    }

    private void ResetLayout()
    {
        if (!IsInstanceValid(_panel))
            return;

        _collapsedPosition = new Vector2(ScreenMargin, ScreenMargin);
        _expandedPosition = _collapsedPosition;
        _panel.Position = _expanded ? _expandedPosition : _collapsedPosition;
        _expandedSize = new Vector2(DefaultExpandedWidth, DefaultExpandedHeight);
    }

    private void OnToggleButtonGuiInput(InputEvent inputEvent)
    {
        if (!IsInstanceValid(_toggleButton))
            return;

        if (HandlePanelPointerInput(inputEvent, _toggleButton, !_expanded, toggleOnTap: true))
            _toggleButton.AcceptEvent();
    }

    private void OnHeaderGuiInput(InputEvent inputEvent)
    {
        if (!_expanded || !IsInstanceValid(_panel) || !IsInstanceValid(_header))
            return;

        if (HandlePanelPointerInput(inputEvent, _header, canMove: true, toggleOnTap: false))
            _header.AcceptEvent();
    }

    private bool HandlePanelPointerInput(
        InputEvent inputEvent,
        Control source,
        bool canMove,
        bool toggleOnTap)
    {
        if (inputEvent.Device == InputEvent.DeviceIdEmulation)
            return false;

        switch (inputEvent)
        {
            case InputEventMouseButton mouseButton
                when mouseButton.ButtonIndex == MouseButton.Left:
                if (mouseButton.Pressed)
                    BeginPanelDrag(source, MousePointerId);
                else
                    EndPanelDrag(source, MousePointerId, canceled: false, toggleOnTap);
                return true;
            case InputEventMouseMotion mouseMotion:
                return UpdatePanelDrag(source, MousePointerId, mouseMotion.Relative, canMove);
            case InputEventScreenTouch screenTouch:
                if (screenTouch.Pressed)
                    BeginPanelDrag(source, screenTouch.Index);
                else
                    EndPanelDrag(source, screenTouch.Index, screenTouch.Canceled, toggleOnTap);
                return true;
            case InputEventScreenDrag screenDrag:
                return UpdatePanelDrag(source, screenDrag.Index, screenDrag.Relative, canMove);
            default:
                return false;
        }
    }

    private void BeginPanelDrag(Control source, int pointerId)
    {
        if (IsInstanceValid(_dragSource))
            return;

        _dragSource = source;
        _dragPointerId = pointerId;
        _dragTravel = Vector2.Zero;
        _panelPositionStart = _panel!.Position;
        _dragging = false;
    }

    private bool UpdatePanelDrag(Control source, int pointerId, Vector2 relative, bool canMove)
    {
        if (!ReferenceEquals(_dragSource, source) || _dragPointerId != pointerId)
            return false;

        _dragTravel += relative;
        if (!_dragging && _dragTravel.LengthSquared() < DragThresholdSquared)
            return true;

        _dragging = true;
        if (!canMove)
            return true;

        Vector2 requestedPosition = _panelPositionStart + _dragTravel;
        if (_expanded)
        {
            _expandedPosition = ClampPanelPosition(requestedPosition, _panel!.Size);
            _panel.Position = _expandedPosition;
        }
        else
        {
            _collapsedPosition = ClampPanelPosition(requestedPosition, _panel!.Size);
            _panel.Position = _collapsedPosition;
            _expandedPosition = ClampPanelPosition(
                _collapsedPosition,
                ClampExpandedSize(_expandedSize));
        }
        return true;
    }

    private void EndPanelDrag(
        Control source,
        int pointerId,
        bool canceled,
        bool toggleOnTap)
    {
        if (!ReferenceEquals(_dragSource, source) || _dragPointerId != pointerId)
            return;

        bool wasDragging = _dragging;
        _dragSource = null;
        _dragging = false;
        _dragTravel = Vector2.Zero;
        if (toggleOnTap && !wasDragging && !canceled)
            ToggleExpanded();
    }

    private void OnResizeGripGuiInput(InputEvent inputEvent)
    {
        if (!_expanded || !IsInstanceValid(_panel) || !IsInstanceValid(_resizeGrip))
            return;

        if (inputEvent is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Left)
        {
            bool finishedResizing = _resizing && !mouseButton.Pressed;
            _resizing = mouseButton.Pressed;
            if (_resizing)
            {
                _pointerStart = GetViewport().GetMousePosition();
                _panelSizeStart = _panel.Size;
            }
            else if (finishedResizing)
            {
                _console?.RestoreScrollAfterLayout();
            }
            _resizeGrip.AcceptEvent();
            return;
        }

        if (_resizing && inputEvent is InputEventMouseMotion)
        {
            _expandedSize = ClampExpandedSize(
                _panelSizeStart + GetViewport().GetMousePosition() - _pointerStart);
            _panel.Size = _expandedSize;
            _expandedPosition = ClampPanelPosition(_expandedPosition, _panel.Size);
            _panel.Position = _expandedPosition;
            _resizeGrip.AcceptEvent();
        }
    }

    private void RefreshHealthStatus()
    {
        if (!IsInstanceValid(_toggleButton))
            return;

        int warningCount = 0;
        int errorCount = 0;
        foreach (DebuggerErrorEntry entry in _recentWarnings)
        {
            if (entry.Level >= ErrorLevel.Error)
                errorCount++;
            else
                warningCount++;
        }

        _toggleButton.Text = $"FPS: {Mathf.RoundToInt(Engine.GetFramesPerSecond())}";

        Color statusColor = errorCount > 0
            ? new Color(1f, 0.42f, 0.38f)
            : warningCount > 0 ? new Color(1f, 0.76f, 0.28f) : new Color(0.88f, 0.94f, 1f);
        _toggleButton.AddThemeColorOverride("font_color", statusColor);
        _toggleButton.AddThemeColorOverride("font_outline_color", statusColor);
    }

    private void RefreshDebugger(bool force = false)
    {
        if (!IsInstanceValid(_debuggerLabel))
            return;

        bool isConsole = IsConsole(_selectedPage);
        if (!force && isConsole && _console!.SkipAutomaticRefresh)
            return;

        bool pageReadSucceeded = false;
        _textBuilder.Clear();
        try
        {
            _selectedPage?.Refresh();
            if (_selectedPage is not null)
                ApplyPageContentVisibility(_selectedPage, showReadFailure: false);
            pageReadSucceeded = true;
        }
        catch (Exception exception)
        {
            ShowPageReadFailure(exception);
        }
        string text = _textBuilder.ToString().ReplaceLineEndings("\n");
        string displayedText = isConsole ? _console!.BuildConsoleMarkup(text) : text;
        _debuggerLabel.BbcodeEnabled = isConsole;
        if (!string.Equals(_debuggerLabel.Text, displayedText, StringComparison.Ordinal))
            _debuggerLabel.Text = displayedText;

        if (isConsole && pageReadSucceeded)
            _console!.CompleteRefresh();
    }

    private void ShowPageReadFailure(Exception exception)
    {
        if (_selectedPage is null)
            return;

        ApplyPageContentVisibility(_selectedPage, showReadFailure: true);
        _textBuilder.Clear();
        _textBuilder.Append("页面读取失败：")
            .AppendLine(_selectedPage.Title)
            .Append(exception.GetType().Name)
            .Append(": ")
            .Append(exception.Message);
    }

    private Control GetRequiredDashboard(NodePath path)
    {
        Control? dashboard = GetNodeOrNull<Control>(path);
        return IsInstanceValid(dashboard)
            ? dashboard
            : throw new InvalidOperationException($"DebuggerOverlay 场景缺少节点：{path}");
    }

    private void RegisterPages()
    {
        _overviewPanels!.Register(RegisterPage);
        _systemPerformancePanels!.Register(RegisterPage);
        RegisterPage(_console!);
        _runtimeServicePanels!.Register(RegisterPage);
        _runtimeStatePanels!.Register(RegisterPage);
        _frameworkPanels!.Register(RegisterPage);
    }

    private void RegisterPage(IDebugPanel panel)
    {
        int separatorIndex = panel.Path.IndexOf('/');
        string groupPath = separatorIndex < 0 ? panel.Path : panel.Path[..separatorIndex];
        DebuggerPageGroup? group = null;
        for (int index = 0; index < _pageGroups.Count; index++)
        {
            if (string.Equals(_pageGroups[index].Path, groupPath, StringComparison.Ordinal))
            {
                group = _pageGroups[index];
                break;
            }
        }

        if (group is null)
        {
            group = new DebuggerPageGroup(groupPath, panel.GroupTitle);
            _pageGroups.Add(group);
        }

        group.Pages.Add(panel);
    }

    private void ConfigureNavigationTree()
    {
        if (!IsInstanceValid(_navigationTree))
            return;

        _navigationTree.Clear();
        _pagesByTreeItem.Clear();
        TreeItem root = _navigationTree.CreateItem();
        TreeItem? firstPageItem = null;

        for (int groupIndex = 0; groupIndex < _pageGroups.Count; groupIndex++)
        {
            DebuggerPageGroup group = _pageGroups[groupIndex];
            if (group.Pages.Count == 1)
            {
                TreeItem pageItem = _navigationTree.CreateItem(root);
                pageItem.SetText(0, group.Title);
                _pagesByTreeItem.Add(pageItem, group.Pages[0]);
                firstPageItem ??= pageItem;
                continue;
            }

            TreeItem groupItem = _navigationTree.CreateItem(root);
            groupItem.SetText(0, group.Title);
            groupItem.SetSelectable(0, false);
            groupItem.Collapsed = false;
            for (int pageIndex = 0; pageIndex < group.Pages.Count; pageIndex++)
            {
                IDebugPanel page = group.Pages[pageIndex];
                TreeItem pageItem = _navigationTree.CreateItem(groupItem);
                pageItem.SetText(0, page.Title);
                _pagesByTreeItem.Add(pageItem, page);
                firstPageItem ??= pageItem;
            }
        }

        if (firstPageItem is null)
            return;

        firstPageItem.Select(0);
        SelectPage(_pagesByTreeItem[firstPageItem], forceRefresh: false);
    }

    private void OnNavigationItemSelected()
    {
        if (!IsInstanceValid(_navigationTree))
            return;

        TreeItem? selectedItem = _navigationTree.GetSelected();
        if (selectedItem is null || !_pagesByTreeItem.TryGetValue(selectedItem, out IDebugPanel? page))
            return;

        SelectPage(page, forceRefresh: true);
    }

    private void SelectPage(IDebugPanel page, bool forceRefresh)
    {
        _selectedPage = page;
        if (IsInstanceValid(_titleLabel))
            _titleLabel.Text = page.Title;
        ApplyPageContentVisibility(page, showReadFailure: false);
        _runtimeServicePanels?.ReleaseInactiveFocus(page);
        _frameworkPanels?.ReleaseInactiveFocus(page);
        if (!IsConsole(page))
            _console?.ReleaseFocus();
        RefreshDebugger(forceRefresh);
    }

    private void SelectPageByPath(string path, bool forceRefresh)
    {
        foreach ((TreeItem item, IDebugPanel page) in _pagesByTreeItem)
        {
            if (!string.Equals(page.Path, path, StringComparison.Ordinal))
                continue;

            bool wasSelected = ReferenceEquals(_selectedPage, page);
            item.Select(0);
            if (!ReferenceEquals(_selectedPage, page))
                SelectPage(page, forceRefresh);
            else if (wasSelected && forceRefresh)
                RefreshDebugger(force: true);
            return;
        }

        throw new InvalidOperationException($"Debugger 缺少页面：{path}");
    }

    private void ApplyPageContentVisibility(IDebugPanel page, bool showReadFailure)
    {
        _console?.SetVisible(_expanded && IsConsole(page) && !showReadFailure);
        foreach (DebuggerPageGroup group in _pageGroups)
        {
            foreach (IDebugPanel candidate in group.Pages)
            {
                if (IsInstanceValid(candidate.Content))
                    candidate.Content.Visible = ReferenceEquals(candidate.Content, page.Content) && !showReadFailure;
            }
        }
        if (IsInstanceValid(_debuggerLabel))
            _debuggerLabel.Visible = showReadFailure || !IsInstanceValid(page.Content);
    }

    private sealed class DebuggerPageGroup
    {
        public string Path { get; }
        public string Title { get; }
        public List<IDebugPanel> Pages { get; } = new();

        public DebuggerPageGroup(string path, string title)
        {
            Path = path;
            Title = title;
        }
    }

    private static bool IsInput(IDebugPanel page) =>
        string.Equals(page.Path, "Runtime/Input", StringComparison.Ordinal);

    private static bool IsServices(IDebugPanel page) =>
        string.Equals(page.Path, "Framework/Services", StringComparison.Ordinal);

    private static bool IsEvents(IDebugPanel page) =>
        string.Equals(page.Path, "Framework/Events", StringComparison.Ordinal);

    private static bool IsConsole(IDebugPanel? page) =>
        string.Equals(page?.Path, "Console", StringComparison.Ordinal);

    [Flags]
    private enum ConsoleLevelFilter
    {
        None = 0,
        Debug = 1 << 0,
        Info = 1 << 1,
        Warning = 1 << 2,
        Error = 1 << 3,
        All = Debug | Info | Warning | Error,
    }

    private readonly struct DebuggerErrorEntry
    {
        public DateTime TimestampUtc { get; }
        public ErrorLevel Level { get; }
        public string Module { get; }
        public string Message { get; }
        public string? Context { get; }
        public string? Cause { get; }

        public DebuggerErrorEntry(
            DateTime timestampUtc,
            ErrorLevel level,
            string module,
            string message,
            string? context,
            string? cause)
        {
            TimestampUtc = timestampUtc;
            Level = level;
            Module = module;
            Message = message;
            Context = context;
            Cause = cause;
        }
    }
#else
    /// <summary>Release 构建不提供运行时 Debugger，因此节点就绪后立即排队释放。</summary>
    public override void _Ready()
    {
        QueueFree();
    }
#endif
}
